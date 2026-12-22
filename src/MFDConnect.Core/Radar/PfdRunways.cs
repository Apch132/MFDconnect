using System.Collections.Immutable;
using System.Numerics;
using System.Runtime.CompilerServices;
using MFDConnect.Shared.Models.Map;
using static System.MathF;

namespace MFDConnect.Core.Radar;

// The surveyed pavement is a material on the synthetic height field. Work in
// the same local metres as the DEM strips, then sample the pavement plane with
// the very same camera rays. Color/thermal palettes do not affect geometry.
internal sealed class PfdRunways
{
    private const float Curvature = .269f / (1852 * 1852);
    private const float Near = 2;
    private const float BlendMargin = 160;
    private const int Capacity = 48;
    private static readonly ConditionalWeakTable<CivilRunway, Course> Courses = new();
    private static float Clamp(float value,float min,float max) => Math.Clamp(value,min,max);
    private readonly Patch[] _patches = new Patch[Capacity];
    private ImmutableArray<CivilAirport> _inventory;
    private readonly List<Course> _courses = [];
    private int _count;
    private float _sh, _ch, _sp, _cp, _focal, _altitude;
    private float _limit;
    private int _radius;
    private bool _thermal;
    private PfdTerrain.Camera _terrain;
    private SpanBox _bounds;

    // Shared across views, independent of observer and palette.
    private sealed class Course(CivilRunway runway)
    {
        internal readonly CivilRunway Runway = runway;
        internal readonly (float Sin, float Cos) Axis = SinCos((float)(runway.HeadingDegreesTrue * TerrainView.Rad));
        internal readonly float Grade = runway.SlopeDegrees is >= -20 and <= 20
            ? Tan((float)(runway.SlopeDegrees.Value * TerrainView.Rad)) : 0;
        internal readonly double LatitudeScale = Math.Cos(runway.Latitude * TerrainView.Rad);
        internal readonly bool Valid = Math.Abs(runway.Latitude) < 85.05112878 &&
            Math.Abs(runway.Longitude) <= 180 && runway.HeadingDegreesTrue is >= 0 and <= 360 &&
            runway.ElevationMeters is >= -11000 and <= 9000 && runway.LengthMeters is >= 30 and <= 12000 &&
            runway.WidthMeters is >= 3 and <= 500 &&
            runway.Surface is not (2 or >= 26 and <= 31); // water isn't a graded land surface
    }

    private struct Patch
    {
        internal Course Course;
        internal float East, North, HalfLength, HalfWidth, Scale;
        internal float GradeEast, GradeNorth, EastRadius, NorthRadius, SideMargin, EndMargin, EndApron, SurfaceZ;
        internal float MinForward, MaxForward, MinRight, MaxRight;
        internal SpanBox Bounds;
    }

    internal readonly record struct SpanBox(int Left, int Top, int Right, int Bottom)
    {
        internal bool Empty => Left >= Right || Top >= Bottom;
        internal SpanBox Union(SpanBox b) => Empty ? b : b.Empty ? this :
            new(Math.Min(Left,b.Left), Math.Min(Top,b.Top), Math.Max(Right,b.Right), Math.Max(Bottom,b.Bottom));
    }

    internal SpanBox Bounds => _bounds;
    internal bool HasPatches => _count != 0;
    internal readonly record struct GradeSlice(ulong Mask, float Left, float Right);

    internal void Prepare(ImmutableArray<CivilAirport> airports, PfdTerrain.Camera terrain, TerrainView view,
        float sh, float ch)
    {
        _count=0;
        _bounds=default;
        if (airports.IsDefaultOrEmpty)
        {
            _inventory=default;
            _courses.Clear();
            return;
        }
        if (_inventory != airports)
        {
            _inventory=airports;
            _courses.Clear();
            foreach (var airport in airports)
            {
                if (airport.Runways.IsDefaultOrEmpty) continue;
                foreach (var runway in airport.Runways)
                {
                    var course=Courses.GetValue(runway, static runway => new Course(runway));
                    if (course.Valid) _courses.Add(course);
                }
            }
        }
        _terrain=terrain;
        _sh=sh;
        _ch=ch;
        _limit = Min(24, (float)terrain.Field.TileNm*1.15f)*1852;
        var (worldX, worldY) = PfdTerrain.World(view.Lat,view.Lon,terrain.Field.Zoom);
        double originScale = Math.Cos(terrain.Field.Origin.Lat*TerrainView.Rad);
        foreach (var course in _courses)
        {
            if (_count==_patches.Length) break;
            var runway=course.Runway;
            var (x,y)=PfdTerrain.World(runway.Latitude,runway.Longitude,terrain.Field.Zoom);
            float east=(float)(Math.IEEERemainder(x-worldX,1<<terrain.Field.Zoom)*terrain.Field.TileNm*1852);
            float north=(float)((worldY-y)*terrain.Field.TileNm*1852);
            float scale=(float)(originScale/course.LatitudeScale);
            float halfLength=(float)runway.LengthMeters*.5f*scale, halfWidth=(float)runway.WidthMeters*.5f*scale;
            float forward=east*sh+north*ch;
            if (forward < -halfLength-740 || forward > _limit+halfLength+740)
                continue;
            var (s,c)=course.Axis;
            float dem=terrain.Sample(east/1852,north/1852).W;
            if (!float.IsFinite(dem) ||
                !Covered(east,north,s,c,halfLength,halfWidth) || !Covered(east,north,s,c,-halfLength,halfWidth))
                continue;
            float delta=Abs(dem-(float)runway.ElevationMeters);
            // A uniformly high DEM must not leave a lip across a low final.
            // The approach verge is longer but remains narrow; the runway
            // itself keeps its supplied elevation and slope.
            float margin=Clamp(BlendMargin+delta*2.7f,BlendMargin,360);
            float endMargin=Clamp(BlendMargin+delta*8,BlendMargin,600);
            float apron=Clamp((delta-8)*3,0,140);
            float lengthExtent=halfLength+apron+endMargin, widthExtent=halfWidth+margin;
            float alongForward=Abs(s*sh+c*ch), acrossForward=Abs(c*sh-s*ch);
            float fRadius=alongForward*lengthExtent+acrossForward*widthExtent;
            float rRadius=acrossForward*lengthExtent+alongForward*widthExtent;
            float right=east*ch-north*sh;
            _patches[_count++]=new Patch
            {
                Course=course, East=east, North=north, HalfLength=halfLength, HalfWidth=halfWidth, Scale=scale,
                GradeEast=s*course.Grade/scale, GradeNorth=c*course.Grade/scale,
                EastRadius=Abs(s)*lengthExtent+Abs(c)*widthExtent,
                NorthRadius=Abs(c)*lengthExtent+Abs(s)*widthExtent,
                MinForward=forward-fRadius, MaxForward=forward+fRadius,
                MinRight=right-rRadius, MaxRight=right+rRadius,
                SideMargin=margin, EndMargin=endMargin, EndApron=apron, SurfaceZ=(float)runway.ElevationMeters
            };
        }
    }

    private bool Covered(float e,float n,float sin,float cos,float along,float across) =>
        float.IsFinite(_terrain.Sample((e+sin*along+cos*across)/1852,(n+cos*along-sin*across)/1852).W) &&
        float.IsFinite(_terrain.Sample((e+sin*along-cos*across)/1852,(n+cos*along+sin*across)/1852).W);

    internal GradeSlice Slice(float forward)
    {
        ulong mask=0;
        float left=float.MaxValue, right=float.MinValue;
        for (int i=0;i<_count;i++)
        {
            ref readonly var p=ref _patches[i];
            if (forward<p.MinForward || forward>p.MaxForward) continue;
            mask|=1UL<<i;
            left=Min(left,p.MinRight);
            right=Max(right,p.MaxRight);
        }
        return new(mask,left,right);
    }

    internal float Elevation(float east,float north,float dem,ulong mask)
    {
        float covered=0, influence=0, delta=0, pavement=float.NegativeInfinity;
        while (mask!=0)
        {
            int i=BitOperations.TrailingZeroCount(mask);
            mask&=mask-1;
            ref readonly var patch=ref _patches[i];
            float dx=east-patch.East, dy=north-patch.North;
            if (Abs(dx)>=patch.EastRadius || Abs(dy)>=patch.NorthRadius) continue;
            var (s,c)=patch.Course.Axis;
            float along=Abs(dx*s+dy*c)-patch.HalfLength, across=Abs(dx*c-dy*s)-patch.HalfWidth;
            float height=patch.SurfaceZ+dx*patch.GradeEast+dy*patch.GradeNorth;
            if (along<=0 && across<=0)
            {
                pavement=Max(pavement,height); // top surface at a true intersection
                continue;
            }
            along=Max(0,along-patch.EndApron)/patch.EndMargin;
            across=Max(0,across)/patch.SideMargin;
            float t=1-(along==0 ? across : across==0 ? along : Sqrt(along*along+across*across));
            if (t<=0) continue;
            float w=t*t*(3-2*t);
            // Merge verges continuously rather than leaving a synthetic ridge
            // or a discontinuity in the apron between nearby parallel runways.
            covered+=(1-covered)*w;
            influence+=w;
            delta+=(height-dem)*w;
        }
        if (float.IsFinite(pavement)) return pavement;
        return influence>0 ? dem+delta*covered/influence : dem;
    }

    internal void Project(float altitude,float sp,float cp,float focal,int radius,bool thermal)
    {
        _altitude=altitude;
        _sp=sp; _cp=cp; _focal=focal; _radius=radius; _thermal=thermal;
        Span<Vector2> polygon=stackalloc Vector2[6];
        for (int i=0;i<_count;i++)
        {
            ref var patch=ref _patches[i];
            int count=Silhouette(patch,polygon);
            if (count<3) { patch.Bounds=default; continue; }
            var min=polygon[0];
            var max=min;
            for (int j=1;j<count;j++)
            {
                min=Vector2.Min(min,polygon[j]);
                max=Vector2.Max(max,polygon[j]);
            }
            int side=2*radius;
            patch.Bounds=new(
                (int)Clamp(Floor(radius+focal*min.X),0,side), (int)Clamp(Floor(ScreenY(min.Y)),0,side),
                (int)Clamp(Ceiling(radius+focal*max.X)+1,0,side), (int)Clamp(Ceiling(ScreenY(max.Y))+1,0,side));
            _bounds=_bounds.Union(patch.Bounds);
        }
    }

    private float ScreenY(float normalized) => _radius+_focal*(_thermal ? Atan(normalized) : normalized);
    private float RayY(float y)
    {
        float v=(y-_radius)/_focal;
        return _thermal ? Tan(Clamp(v,-1.5707f,1.5707f)) : v;
    }

    // Use the tangent to the DEM's curvature correction at the runway centre.
    // The sub-metre difference at ordinary runway lengths is below DEM resolution.
    private Vector3 Corner(in Patch p,float along,float across)
    {
        var (s,c)=p.Course.Axis;
        float e=p.East+along*s+across*c, n=p.North+along*c-across*s;
        float height=p.SurfaceZ+along*p.Course.Grade/p.Scale-_altitude -
            Curvature*(p.East*(2*e-p.East)+p.North*(2*n-p.North));
        float forward=e*_sh+n*_ch;
        return new(e*_ch-n*_sh,_sp*forward-_cp*height,_cp*forward+_sp*height);
    }

    private int Silhouette(in Patch p, Span<Vector2> result)
    {
        Span<Vector3> corners=stackalloc Vector3[4]
        {
            Corner(p,-p.HalfLength,-p.HalfWidth),Corner(p,p.HalfLength,-p.HalfWidth),
            Corner(p,p.HalfLength,p.HalfWidth),Corner(p,-p.HalfLength,p.HalfWidth)
        };
        int count=0;
        var a=corners[3];
        foreach(var b in corners)
        {
            if ((a.Z>=Near)!=(b.Z>=Near))
            {
                var cut=Vector3.Lerp(a,b,(Near-a.Z)/(b.Z-a.Z));
                result[count++]=new(cut.X/Near,cut.Y/Near);
            }
            if (b.Z>=Near) result[count++]=new(b.X/b.Z,b.Y/b.Z);
            a=b;
        }
        return count;
    }

    internal void Draw(int[] colors,float[] depth,int side,CancellationToken token)
    {
        Span<Vector2> polygon=stackalloc Vector2[6];
        int depthWidth=_bounds.Right-_bounds.Left;
        for (int i=0;i<_count;i++)
        {
            ref readonly var p=ref _patches[i];
            if (p.Bounds.Empty) continue;
            int edges=Silhouette(p,polygon);
            if (edges<3) continue;
            float firstY=float.MaxValue, lastY=float.MinValue;
            foreach(var v in polygon[..edges]) { firstY=Min(firstY,v.Y); lastY=Max(lastY,v.Y); }
            firstY=ScreenY(firstY);
            lastY=ScreenY(lastY);

            var (s,c)=p.Course.Axis;
            var runway=p.Course.Runway;
            var (surface,mark,paved)=Palette(runway.Surface,_thermal);
            float gradeE=p.GradeEast-2*Curvature*p.East, gradeN=p.GradeNorth-2*Curvature*p.North;
            float plane=p.SurfaceZ-_altitude-p.GradeEast*p.East-p.GradeNorth*p.North+
                Curvature*(p.East*p.East+p.North*p.North);
            if (plane>=0) continue; // the top of a runway is not visible from below its local plane
            float xGrade=gradeE*_ch-gradeN*_sh, zGrade=gradeE*_sh+gradeN*_ch;
            float alongX=_ch*s-_sh*c, alongZ=_sh*s+_ch*c;
            float centerAlong=p.East*s+p.North*c, centerAcross=p.East*c-p.North*s;
            float offsetA=Offset(runway.PrimaryThresholdMeters,(float)runway.LengthMeters);
            float offsetB=Offset(runway.SecondaryThresholdMeters,(float)runway.LengthMeters);
            for (int y=p.Bounds.Top;y<p.Bounds.Bottom;y++)
            {
                if ((y&63)==0) token.ThrowIfCancellationRequested();
                float ya=Max(y-.5f,firstY), yb=Min(y+.5f,lastY), opacityY=yb-ya;
                if (opacityY<=0) continue;
                float row=RayY((ya+yb)*.5f);
                float left=float.MaxValue,right=float.MinValue;
                var a=polygon[edges-1];
                foreach(var b in polygon[..edges])
                {
                    if ((a.Y>row)!=(b.Y>row))
                    {
                        float x=a.X+(b.X-a.X)*((row-a.Y)/(b.Y-a.Y));
                        left=Min(left,x); right=Max(right,x);
                    }
                    a=b;
                }
                if (left>=right) continue;
                left=_radius+left*_focal;
                right=_radius+right*_focal;
                float zRay=_cp+_sp*row, hRay=_sp-_cp*row;
                if (zRay<=0) continue;
                float divisor=hRay-zGrade*zRay;
                float fade=0,lastZ=-100;
                int shade=0, paint=0;
                int start=(int)Clamp(Ceiling(left-.5f),0,side), end=(int)Clamp(Floor(right+.5f)+1,0,side);
                for(int x=start;x<end;x++)
                {
                    float col=(Clamp(x,left,right)-_radius)/_focal;
                    float cameraZ=plane/(divisor-xGrade*col);
                    float z=cameraZ*zRay;
                    if (!(cameraZ>=Near && z>0 && z<=_limit)) continue;
                    int at=y*side+x;
                    int index=(y-_bounds.Top)*depthWidth+x-_bounds.Left;
                    float terrainZ=depth[index];
                    if (terrainZ==0 || terrainZ<0 && z>=-terrainZ) continue;
                    float rayX=cameraZ*col;
                    float alongRay=rayX*alongX+z*alongZ, acrossRay=rayX*alongZ-z*alongX;
                    if (terrainZ>0 && z>terrainZ+DepthTolerance(z))
                    {
                        // At grazing angles a coarse DEM strip can report an earlier
                        // hit on the very pavement whose surface it approximates.
                        // Replace that sample, but still occlude behind real foreground.
                        float scale=terrainZ/z;
                        if (Abs(alongRay*scale-centerAlong)>p.HalfLength ||
                            Abs(acrossRay*scale-centerAcross)>p.HalfWidth) continue;
                    }
                    float along=(alongRay-centerAlong)/p.Scale+(float)runway.LengthMeters*.5f;
                    float across=(acrossRay-centerAcross)/p.Scale;
                    if (_terrain.Field.Partial &&
                        !float.IsFinite(_terrain.Sample((rayX*_ch+z*_sh)/1852,(z*_ch-rayX*_sh)/1852).W)) continue;
                    if (Abs(z-lastZ)>24)
                    {
                        (shade,paint)=Shade(surface,mark,z/1852,_thermal);
                        fade=Clamp((_focal*(float)runway.WidthMeters/cameraZ-.65f)*.85f,0,1);
                        lastZ=z;
                    }
                    float footprint=cameraZ/(_focal*p.Scale);
                    float marking=Markings(runway,along,across,offsetA,offsetB,footprint,paved);
                    int color=PfdScene.Mix(shade,paint,(int)(marking*256));
                    float coverage=Clamp(Min(x+.5f,right)-Max(x-.5f,left),0,1)*opacityY*fade;
                    if (coverage<=0) continue;
                    colors[at]=PfdScene.Mix(colors[at],color,(int)(coverage*256));
                    if (coverage>=.5f) depth[index]=-z;
                }
            }
        }
    }

    // Allow just the height-field strip spacing around the coincident pavement.
    // Do not disable the terrain depth test, even when DEM and MSFS datums differ.
    private static float DepthTolerance(float metres) =>
        3+Min(1852*.062f,Min(3.704f+metres*.13f,24.076f+metres*.006f))*.75f;

    private static float Offset(double? threshold,float length) =>
        threshold is >= 0 && threshold < length ? (float)threshold.Value : 0;

    private static (int Surface,int Mark,bool Paved) Palette(int code,bool thermal)
    {
        var (color,value,paved)=code switch
        {
            0 => (0x8c9295,159,true),                                  // concrete
            4 or 17 or 23 => (0x4e565d,102,true),                      // asphalt / bitumen / tarmac
            10 or 15 or 16 or 18 or 19 or 20 => (0x756f69,132,true),
            1 or 3 or 5 or 6 or 7 or 11 => (0x526b3e,142,false),        // grass/turf
            12 or 13 or 14 or 21 or 22 or 24 => (0x8e795b,158,false),   // dirt or aggregate
            8 or 9 => (0xb4c3c6,190,false),
            _ => (0x777e76,147,false)                                  // unknown: no painted markings
        };
        return thermal ? (value*0x010101,0xeeeeee,paved) :
            (color,paved ? 0xf2eee1 : 0xd8d1b3,paved);
    }

    private static (int,int) Shade(int surface,int mark,float z,bool thermal)
    {
        int haze=thermal ? 0xa6a6a6 : 0xa7c1cd;
        int amount=(int)((1-Exp(-z*(thermal ? .048f : .095f)))*256);
        float ambient=thermal ? .89f+.11f*z/(z+.024f) : .74f+.26f*z/(z+.015f);
        int dim=(int)(ambient*256);
        surface=PfdScene.Mix(0,surface,dim);
        mark=PfdScene.Mix(0,mark,dim);
        return (PfdScene.Mix(surface,haze,amount),PfdScene.Mix(mark,haze,amount));
    }

    private static float Markings(CivilRunway runway,float along,float across,float a,float b,float px,bool paved)
    {
        float halfWidth=(float)runway.WidthMeters*.5f, length=(float)runway.LengthMeters;
        float edge=halfWidth-Abs(across);
        float pxAA=Max(.32f,px);
        float edgeInk=Clamp((1.45f-Abs(edge-.85f))/pxAA,0,1);
        if (!paved) return 0; // Material and real footprint only, no fictitious paint.
        if (px>10) return edgeInk;
        float fromA=along-a, fromB=length-b-along;
        bool primary=fromA<=fromB;
        float t=primary ? fromA : fromB;
        float u=primary ? across : -across;
        string ident=primary ? runway.PrimaryIdent : runway.SecondaryIdent;
        bool knownThreshold=(primary ? runway.PrimaryThresholdMeters : runway.SecondaryThresholdMeters).HasValue;
        float thresholdInk=0;
        if (length>=130 && knownThreshold && t is >= 0 and < 27 && Abs(u)<halfWidth*.81f)
        {
            int bars=halfWidth>=29.5f ? 8 : halfWidth>=22 ? 6 : halfWidth>=14.9f ? 4 : halfWidth>=11.3f ? 3 : 2;
            float interval=halfWidth*.78f/bars;
            float distance=Abs(Abs(u)%interval-interval*.54f);
            if (t>3) thresholdInk=Clamp((interval*.30f-distance+pxAA*.3f)/pxAA,0,1)*Clamp(interval/pxAA,0,1);
            if ((primary ? a : b)>1 && t<2.1f) thresholdInk=Max(thresholdInk,Clamp(2.1f/pxAA,0,1));
        }
        if (t<0 && px<6)
        {
            float step=(-t)%34;
            float d=step<7 ? Abs(Abs(u)-step*.32f) : step<21 ? Abs(u) : float.PositiveInfinity;
            thresholdInk=Max(thresholdInk,Clamp((.65f-d+pxAA*.23f)/pxAA,0,1));
        }
        if (length>=175 && t is >= 35 and <= 78 && px<3.8f &&
            Numerals(ident,u,t,halfWidth))
            return Max(edgeInk,Clamp((3.8f-px)/1.8f,0,1));
        float centre=0;
        if (t>Min(84,length*.24f) && (along%54)<27)
            centre=Clamp((.65f-Abs(across)+pxAA*.32f)/pxAA,0,1)*Clamp(1.4f/pxAA,0,1);
        // Aiming-point blocks are procedural and only drawn on long paved strips.
        float aim=length>=1000 && halfWidth>=11 && t is >= 270 and <= 310 &&
            Abs(Abs(u)-halfWidth*.51f)<halfWidth*.105f ? Clamp(1.8f/pxAA,0,1) : 0;
        return Max(Max(edgeInk,centre),Max(thresholdInk,aim));
    }

    private static bool Numerals(string ident,float x,float dist,float halfWidth)
    {
        if (ident.Length<2 || ident[0] is < '0' or > '9' || ident[1] is < '0' or > '9') return false;
        float unit=Min(1.7f,halfWidth*.125f);
        float row=unit*1.6f;
        float numberTop=36+7*row;
        float v=(numberTop-dist)/row;
        if (v>=0 && v<7)
        {
            float u=x/unit+5.5f;
            return u is >=0 and <11 && (u<5 ? Glyph(ident[0],(int)u,(int)v) :
                u>=6 && Glyph(ident[1],(int)u-6,(int)v));
        }
        if (ident.Length!=3 || ident[2] is not ('L' or 'R' or 'C')) return false;
        float letterRow=row*.89f;
        v=(numberTop+3+7*letterRow-dist)/letterRow;
        float column=x/unit+2.5f;
        return column is >=0 and <5 && v is >=0 and <7 && Glyph(ident[2],(int)column,(int)v);
    }

    private static bool Glyph(char letter,int x,int y)
    {
        // Seven rows, five bits per row (most significant bit at the left).
        ulong bits=letter switch
        {
            '0'=>0b01110_11011_10001_10001_10001_11011_01110,
            '1'=>0b00100_01100_00100_00100_00100_00100_01110,
            '2'=>0b01110_11011_00011_00110_01100_11000_11111,
            '3'=>0b11110_00011_00011_01110_00011_00011_11110,
            '4'=>0b00011_00111_01111_11011_11111_00011_00011,
            '5'=>0b11111_11000_11000_11110_00011_00011_11110,
            '6'=>0b01110_11000_11000_11110_11011_11011_01110,
            '7'=>0b11111_00011_00110_00110_01100_01100_01100,
            '8'=>0b01110_11011_11011_01110_11011_11011_01110,
            '9'=>0b01110_11011_11011_01111_00011_00011_01110,
            'L'=>0b11000_11000_11000_11000_11000_11000_11111,
            'R'=>0b11110_11011_11011_11110_11100_11010_11011,
            'C'=>0b01111_11000_11000_11000_11000_11000_01111,
            _=>0
        };
        return (bits & (1UL << ((6-y)*5+4-x)))!=0;
    }
}
