using MFDConnect.Shared.Models.Map;
using MFDConnect.Core.Radar;
using static System.Math;

namespace MFDConnect.Core.Map;

/// <summary>Presentation over the same immutable route used by MAP. Never joins discontinuities.</summary>
public sealed class CivilFlightPlan
{
    public record Row(MapFlightPlanPoint Point, double? Track, double? LegNm, double? PlannedNm,
        double? RemainingNm);
    public record MapLeg(double X,double Y,double U,double V,bool Active);
    public record MapFix(double X,double Y,string Label,bool Active);

    public IReadOnlyList<Row> Rows { get; }
    public int Active { get; }
    public double? RemainingNm { get; }
    public double? TotalNm { get; }
    public double? CruiseFeet { get; }
    public string Status { get; }
    public string? Departure => Rows.FirstOrDefault(r=>r.Point.Role=="DEP")?.Point.Ident;
    public string? Arrival => Rows.LastOrDefault(r=>r.Point.Role=="ARR")?.Point.Ident;
    public static bool Position(double lat,double lon) => Abs(lat)<=90 && Abs(lon)<=180;
    public static (double Nm,double Track) Inverse(double lat,double lon,double toLat,double toLon)
    {
        const double d=PI/180;
        double a=lat*d,b=toLat*d,dl=IEEERemainder(toLon-lon,360)*d;
        double h=Pow(Sin((b-a)/2),2)+Cos(a)*Cos(b)*Pow(Sin(dl/2),2);
        return (3440.065*2*Asin(Sqrt(Clamp(h,0,1))),
            (Atan2(Sin(dl)*Cos(b),Cos(a)*Sin(b)-Sin(a)*Cos(b)*Cos(dl))/d+360)%360);
    }

    public CivilFlightPlan(MapFlightPlanState? plan,string? nextFix,double? distanceToFixNm, double? nextLatitude=null, double? nextLongitude=null)
    {
        Status=plan?.StatusLabel??"NO SOURCE";
        CruiseFeet=plan?.CruiseAltitudeFeet;
        var segments=plan==null || plan.Segments.IsDefault ? [] : plan.Segments;
        var points=plan==null || plan.OrderedPoints.IsDefaultOrEmpty ?
            segments.SelectMany(s=>s.Points).ToArray() : plan.OrderedPoints.ToArray();
        // One exact, unambiguous avionics fix match. Do not select by proximity/first point.
        var candidates=string.IsNullOrWhiteSpace(nextFix) ? [] :
            points.Select((p,i)=>(p,i)).Where(x=>string.Equals(x.p.Ident?.Trim(),nextFix.Trim(),StringComparison.OrdinalIgnoreCase)).Select(x=>x.i).ToArray();
        // User waypoints can have a different name in the avionics (e.g. ATC.).
        // Match actual GPS next-fix coordinates, not aircraft proximity. Refuse ambiguous matches.
        if(nextLatitude is double lat && nextLongitude is double lon && Position(lat,lon) && (lat!=0 || lon!=0))
        {
            var geographic=points.Select((p,i)=>(p,i)).Where(x=>Position(x.p.LatitudeDegrees,x.p.LongitudeDegrees) &&
                Inverse(lat,lon,x.p.LatitudeDegrees,x.p.LongitudeDegrees).Nm<=.1).Select(x=>x.i).ToArray();
            var common=geographic.Intersect(candidates).ToArray();
            candidates=common.Length==1?common:geographic;
        }
        Active=candidates.Length==1 ? candidates[0] : -1;
        var connected=new HashSet<(string,string)>();
        foreach(var segment in segments)
            for(int i=1;i<segment.Points.Length;i++)
                connected.Add((segment.Points[i-1].PointId,segment.Points[i].PointId));
        double? cumulative=0,remaining=null;
        var rows=new List<Row>();
        for(int i=0;i<points.Length;i++)
        {
            var p=points[i];
            double? track=null,nm=null;
            if(i>0)
            {
                var prev=points[i-1];
                if(connected.Contains((prev.PointId,p.PointId)) &&
                    Position(prev.LatitudeDegrees,prev.LongitudeDegrees) && Position(p.LatitudeDegrees,p.LongitudeDegrees))
                {
                    var inv=Inverse(prev.LatitudeDegrees,prev.LongitudeDegrees,p.LatitudeDegrees,p.LongitudeDegrees);
                    track=inv.Track; nm=inv.Nm;
                }
                cumulative+=nm;
            }
            if(i==Active) remaining=distanceToFixNm is >=0 and <100000 ? distanceToFixNm : null;
            else if(i>Active && Active>=0) remaining+=nm;
            rows.Add(new(p,track,nm,cumulative,i>=Active && Active>=0?remaining:null));
        }
        Rows=rows;
        TotalNm=points.Length>1?cumulative:null;
        RemainingNm=Active>=0?remaining:null;
    }

    // Same continuous Web Mercator geography and true-heading rotation as HsiBasemap.Draw.
    public static (double X,double Y) Project(TerrainView view,double range,double lat,double lon)
    {
        const double d=PI/180;
        static double Merc(double v)=>Asinh(Tan(Clamp(v,-85.05112878,85.05112878)*PI/180))*180/PI;
        double k=60*Cos(view.Lat*d)*132/range;
        double e=IEEERemainder(lon-view.Lon,360)*k,n=(Merc(lat)-Merc(view.Lat))*k;
        var (s,c)=SinCos(view.Heading*d);
        return (e*c-n*s,-e*s-n*c);
    }

    public (MapLeg[] Legs,MapFix[] Fixes) Map(TerrainView view,double range)
    {
        var lines=new List<MapLeg>(); var fixes=new List<MapFix>();
        for(int i=0;i<Rows.Count;i++)
        {
            var row=Rows[i]; var p=row.Point;
            if(!Position(p.LatitudeDegrees,p.LongitudeDegrees)) continue;
            var (x,y)=Project(view,range,p.LatitudeDegrees,p.LongitudeDegrees);
            if(i>0 && row.LegNm.HasValue)
            {
                var prev=Rows[i-1].Point;
                if(Abs(IEEERemainder(prev.LongitudeDegrees-view.Lon,360)-
                       IEEERemainder(p.LongitudeDegrees-view.Lon,360))<=180)
                {
                    var (u,v)=Project(view,range,prev.LatitudeDegrees,prev.LongitudeDegrees);
                    if(HsiGuidance.Clip(u,v,x,y) is { } seg)
                        lines.Add(new(seg.X,seg.Y,seg.U,seg.V,i==Active));
                }
            }
            if(x*x+y*y<125*125) fixes.Add(new(x,y,p.Ident??"FIX",i==Active));
        }
        return (lines.ToArray(),fixes.ToArray());
    }
}
