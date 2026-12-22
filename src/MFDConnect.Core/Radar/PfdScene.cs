using System.Collections.Immutable;
using System.Numerics;
using MFDConnect.Shared.Models.Map;
using MFDConnect.Shared.Presentation.Hud;

namespace MFDConnect.Core.Radar;

// Camera space, depth ordered strips. Each projected column retains the nearest
// visible surface. Inverse rotation resolves bank without holes or double writes.
public sealed class PfdScene
{
    public const float Focal = 572.958f;
    private const int R = 624, Side = R*2;
    private readonly int[] _level = new int[Side*Side];
    private readonly int[] _floor = new int[Side];
    private readonly float[] _coverage = new float[Side];
    private readonly Vector3[] _previous = new Vector3[Side];
    private readonly PfdRunways _runways = new();
    private float[]? _depth;
    private readonly float[] _previousDepth = new float[Side];
    private static readonly Vector3 Haze = new(167,193,205);
    public readonly int[] Pixels = new int[768*768];

    private static int Color(Vector3 c)
    {
        c = Vector3.Clamp(c, Vector3.Zero, new Vector3(255));
        return (255<<24) | ((int)c.X<<16) | ((int)c.Y<<8) | (int)c.Z;
    }

    internal static int Mix(int a, int b, int t)
    {
        int rb = (a & 0xff00ff)*(256-t) + (b & 0xff00ff)*t;
        int g = (a & 0xff00)*(256-t) + (b & 0xff00)*t;
        return (255<<24) | ((rb>>>8) & 0xff00ff) | ((g>>8) & 0xff00);
    }

    public void Render(double pitch, double bank, TerrainView? view, double? mslFeet,
        PfdTerrain? wide, PfdTerrain? near, double? radioFeet = null, ImmutableArray<CivilAirport> airports = default) =>
        RenderCore(pitch,bank,view,mslFeet,wide,near,radioFeet,false,false,768,768,default,airports);

    // Keep the MIL boresight centered. HUD pitch is linear in logical pixels,
    // unlike the civil perspective ladder. Only the shaded layer changes polarity.
    public void RenderFlir(double rawPitch, double rawBank, TerrainView view, double mslFeet,
        PfdTerrain wide, PfdTerrain? near, double? radioFeet, bool blackHot,
        double width, double height, CancellationToken token, ImmutableArray<CivilAirport> airports = default) =>
        RenderCore(-rawPitch,-rawBank,view,mslFeet,wide,near,radioFeet,true,blackHot,width,height,token,airports);

    private void RenderCore(double pitch, double bank, TerrainView? view, double? mslFeet,
        PfdTerrain? wide, PfdTerrain? near, double? radioFeet, bool thermal, bool invert,
        double width, double height, CancellationToken token, ImmutableArray<CivilAirport> airports)
    {
        var (sp,cp) = MathF.SinCos((float)(pitch*TerrainView.Rad));
        bool sv = wide != null && view.HasValue && mslFeet.HasValue && Math.Abs(pitch)<80;
        float focal=thermal ? (float)(HudSymbologyMetrics.PitchPixelsPerDegree/TerrainView.Rad) : Focal;
        float center=thermal ? 384 : 288;
        for (int j=-R; j<R; j++)
        {
            float elevation = Focal*sp - j*cp;
            if (thermal)
            {
                float vertical=j/(float)HudSymbologyMetrics.PitchPixelsPerDegree-(float)pitch;
                int sky=(int)(18+15*MathF.Exp(-MathF.Abs(vertical)*.062f));
                Array.Fill(_level,unchecked((int)0xff000000) | sky*0x010101,(j+R)*Side,Side);
                continue;
            }
            var color = elevation>0
                ? Vector3.Lerp(new(182,219,246), new(13,69,149), MathF.Sqrt(Math.Clamp(elevation/465,0,1)))
                : sv ? Haze : Vector3.Lerp(new(178,150,108),new(73,48,30),Math.Clamp(-elevation/440,0,1));
            Array.Fill(_level, Color(color), (j+R)*Side, Side);
        }
        if (sv)
        {
            var v = view.GetValueOrDefault();
            var camera = wide!.At(v);
            var detail = near?.At(v);
            var (sh,ch) = MathF.SinCos((float)(v.Heading*TerrainView.Rad));
            _runways.Prepare(airports,camera,v,sh,ch);
            float ground = (detail ?? camera).Sample(0,0).W;
            if (float.IsFinite(ground) && _runways.HasPatches)
                ground = _runways.Elevation(0,0,ground,_runways.Slice(0).Mask);
            float altitude = (float)(mslFeet.GetValueOrDefault()*.3048);
            // Account for flattened runways only on the synthetic camera. ALT
            // and the independent TERR clearance calculation retain their data.
            if (float.IsFinite(ground))
            {
                if (radioFeet is >= -10 and < 500)
                {
                    float agl = (float)radioFeet.Value;
                    altitude += (ground + agl*.3048f - altitude)*Math.Clamp((500-agl)/400,0,1);
                }
                altitude = MathF.Max(altitude,ground+3);
            }
            _runways.Project(altitude,sp,cp,focal,R,thermal);
            var bounds = _runways.Bounds;
            float[]? depth = null;
            if (!bounds.Empty)
            {
                int cells=(bounds.Right-bounds.Left)*(bounds.Bottom-bounds.Top);
                if (_depth==null || _depth.Length<cells)
                    _depth=new float[Math.Min(Side*Side,(int)BitOperations.RoundUpToPowerOf2((uint)cells))];
                depth=_depth;
                Array.Clear(depth,0,cells);
            }
            Mesh(camera,detail,altitude,sp,cp,sh,ch,focal,thermal,token,depth,bounds);
            if (depth != null) _runways.Draw(_level,depth,Side,token);
        }
        var (s,c) = MathF.SinCos((float)(bank*TerrainView.Rad));
        for (int y=0,dst=0; y<768; y++)
        {
            if(thermal && (y&31)==0) token.ThrowIfCancellationRequested();
            float x0 = R-384*c-(y-center)*s, y0 = R-384*s+(y-center)*c;
            float dx=c, dy=s;
            if(thermal && (width!=768 || height!=768))
            {
                // Keep the symbology's DIP scale if Windows applies display scaling.
                float w=(float)width,h=(float)height;
                x0=R-w*.5f*c-(y-center)*h/768*s;
                y0=R-w*.5f*s+(y-center)*h/768*c;
                dx=c*w/768; dy=s*w/768;
            }
            for (int x=0; x<768; x++,dst++)
            {
                float u = x0+x*dx, v = y0+x*dy;
                if(thermal && !(u>=0 && v>=0 && u<Side-1 && v<Side-1))
                {
                    Pixels[dst]=unchecked((int)0xff000000);
                    continue;
                }
                int a=(int)u, b=(int)v, i=b*Side+a;
                int tx=(int)((u-a)*256), ty=(int)((v-b)*256);
                Pixels[dst] = Mix(Mix(_level[i],_level[i+1],tx),
                    Mix(_level[i+Side],_level[i+Side+1],tx),ty);
                if(invert) Pixels[dst]^=0x00ffffff;
            }
        }
    }

    private void Mesh(PfdTerrain.Camera wide, PfdTerrain.Camera? near, float altitude,
        float sp, float cp, float sh, float ch, float focal, bool thermal, CancellationToken token,
        float[]? depth, PfdRunways.SpanBox bounds)
    {
        Array.Fill(_floor,Side);
        float limit = MathF.Min(24,(float)wide.Field.TileNm*1.15f);
        float fineLimit = (float)(near?.Field.TileNm ?? 0)*.68f;
        var runwayGrade = _runways.HasPatches ? _runways : null;
        int depthWidth=bounds.Right-bounds.Left;
        for (float z=.002f; z<=limit; z+=MathF.Min(.062f,MathF.Min(.002f+z*.13f,.013f+z*.006f)))
        {
            if(thermal) token.ThrowIfCancellationRequested();
            float haze = 1-MathF.Exp(-z*(thermal ? .048f : .095f));
            // The first few metres below the nose should have a depth cue
            // even on a level runway, without adding fictitious terrain.
            float ambient = thermal ? .89f+.11f*z/(z+.024f) : .63f+.37f*z/(z+.015f);
            float blend = fineLimit>0 ? Math.Clamp((fineLimit-z)/(fineLimit*.32f),0,1) : 0;
            float metres = 1852*z;
            var slice=runwayGrade?.Slice(metres) ?? default;
            Vector4 Vertex(float right)
            {
                float e=right*ch+z*sh, n=z*ch-right*sh;
                var sample=wide.Sample(e,n);
                if (blend>0 && near is { } high)
                {
                    var detail=high.Sample(e,n);
                    if (float.IsFinite(detail.W))
                        sample=float.IsFinite(sample.W) ? Vector4.Lerp(sample,detail,blend) : detail;
                }
                if (slice.Mask != 0 && right*1852>=slice.Left && right*1852<=slice.Right && float.IsFinite(sample.W))
                    sample.W = runwayGrade!.Elevation(e*1852,n*1852,sample.W,slice.Mask);
                sample.W -= altitude + .269f*(z*z+right*right);
                return sample;
            }
            float lastY=0;
            Vector3 last=default;
            bool valid=false;
            int stride=thermal ? 3 : 4;
            for (int column=0; column<=Side; column+=stride)
            {
                float ray=(column-R)/focal;
                var sample=Vertex(ray*z*cp);
                if (MathF.Abs(sample.W*sp)>4) sample=Vertex(ray*(z*cp+sp*sample.W/1852));
                float forward=cp*metres+sp*sample.W;
                if (!(forward>2)) { valid=false; continue; }
                float top=thermal
                    ? Math.Clamp(R+focal*MathF.Atan2(sp*metres-cp*sample.W,forward),0,Side)
                    : Math.Clamp(R+Focal*(sp*metres-cp*sample.W)/forward,0,Side);
                var color=Vector3.Lerp(new Vector3(sample.X,sample.Y,sample.Z)*ambient,
                    thermal ? new Vector3(166) : Haze,haze);
                if (valid)
                {
                    for (int u=0; u<stride; u++)
                    {
                        int x=column-stride+u;
                        float t=(float)u/stride;
                        float projected=lastY+t*(top-lastY);
                        int y=(int)projected, bottom=_floor[x];
                        if (y>bottom || y>=Side) continue;
                        float fraction=projected-y;
                        if (y==bottom && fraction>=_coverage[x]) continue;
                        var rgb=Vector3.Lerp(last,color,t);
                        if (y<bottom)
                        {
                            if (bottom<Side)
                                _level[bottom*Side+x]=Mix(Color(_previous[x]),Color(rgb),(int)(_coverage[x]*256));
                            var delta=bottom==Side ? Vector3.Zero : (_previous[x]-rgb)/(bottom-y);
                            var shade=rgb;
                            for (int j=y+1; j<bottom; j++) { shade+=delta; _level[j*Side+x]=Color(shade); }
                        }
                        if (depth != null && x>=bounds.Left && x<bounds.Right)
                        {
                            int first=Math.Max(y,bounds.Top), end=Math.Min(bottom,bounds.Bottom);
                            // Perspective interpolation of the terrain strip's first hit.
                            float previous=bottom==Side ? metres : _previousDepth[x];
                            float inv=1/metres, previousInv=1/previous;
                            float step=y==bottom ? 0 : (previousInv-inv)/(bottom-projected);
                            int localX=x-bounds.Left;
                            for (int j=first;j<end;j++)
                                depth[(j-bounds.Top)*depthWidth+localX]=1/(inv+step*MathF.Max(0,j-projected));
                            if (y==bottom && y>=bounds.Top && y<bounds.Bottom)
                                depth[(y-bounds.Top)*depthWidth+localX]=metres;
                            _previousDepth[x]=metres;
                        }
                        _coverage[x]=fraction;
                        _previous[x]=rgb;
                        _floor[x]=y;
                    }
                }
                valid=true;
                last=color;
                lastY=top;
            }
        }
        for (int x=0; x<Side; x++)
        {
            if (_floor[x]>=Side) continue;
            int i=_floor[x]*Side+x;
            _level[i]=Mix(Color(_previous[x]),_level[i],(int)(_coverage[x]*256));
        }
    }

    public void Rose(TerrainView? pos, double? altitude, TerrainView? center, short[]? grid, double range, int pip)
    {
        var (sh,ch)=Math.SinCos((pos?.Heading??0)*TerrainView.Rad);
        var origin=center.GetValueOrDefault();
        double east=60*Math.IEEERemainder((pos?.Lon??0)-origin.Lon,360)*Math.Cos(origin.Lat*TerrainView.Rad);
        double north=60*((pos?.Lat??0)-origin.Lat);
        for (int y=-132; y<=132; y++)
        for (int x=-132; x<=132; x++)
        {
            if (x*x+y*y>132*132) continue;
            int i=(570+y)*768+384+x;
            Pixels[i]=Mix(Pixels[i],unchecked((int)0xff041528),pip==0 ? 38 : 244);
            if (pip!=2 || grid==null || altitude==null) continue;
            double right=x*range/132, forward=-y*range/132;
            int u=(int)Math.Round(96+9.6*(east+right*ch+forward*sh));
            int v=(int)Math.Round(96-9.6*(north-right*sh+forward*ch));
            if ((uint)u>=193 || (uint)v>=193) continue;
            double clearance=altitude.Value-grid[u+193*v]/.3048;
            Pixels[i]=(255<<24) | (clearance<100 ? 0xac2816 : clearance<1100 ? 0xa56c17 : 0x125536);
        }
    }
}
