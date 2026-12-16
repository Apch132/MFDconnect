using System.Text;
using MFDConnect.Shared.Models.Map;

namespace MFDConnect.SimConnect.Acquisition;

// Probe-only observations. No titles, tail numbers, native object IDs or free-form strings.
internal sealed record GeoPoint(double LatitudeDeg,double LongitudeDeg,double AltitudeFt);
internal sealed record ProbeObject(string Alias,GeoPoint? Position,bool Valid,string Decision,
    double? DistanceM,double? HeadingDeg,double? SpeedKt,bool Published,bool Retained,
    double? AgeMs,bool SameLatLon,bool ZeroPair,string Motion,double? StepM,double? DeltaSeconds,
    string AiState,bool TitlePresent,bool AtcIdPresent);
internal sealed record ObjectChange(DateTimeOffset Utc,string Alias,bool Added,uint? Type,bool Related);
internal sealed record TrafficSurvey(DateTimeOffset Utc,long MonotonicTick,long Frequency,int Generation,long Sequence,
    uint RadiusM,uint Type,int BudgetMs,double ElapsedMs,int Requests,int[] Raw,uint[] Expected,uint PositionTotal,
    int Bytes,int MaxPacketBytes,int LateTotal,double FirstMs,double LastMs,bool InventoryComplete,
    bool RangeEligible,bool Saturated,string Status,string RuntimeStatus,int? Published,int? ExternalUnique,
    GeoPoint? Own,double? OwnAgeMs,double? SlotOffsetM,double? SlotSkewMs,
    ProbeObject[] Objects,ObjectChange[] Events,int DroppedEvents,bool AddedFailed,bool RemovedFailed,
    Dictionary<string,int> Reasons,string Detail);

internal sealed partial class TrafficScan
{
    internal const uint Added=81121;
    private readonly ProbeState? _probe = survey==null ? null : new();

    private sealed record Point(GeoPoint? Position,Reception At,double Self,string? Error)
    {
        internal static Point Read(ReadOnlySpan<byte> b,Reception now)
        {
            double lat=D(b,48),lon=D(b,56),alt=D(b,64);
            bool valid=lat is >=-90 and <=90 && lon is >=-180 and <=180 && alt is >=-2000 and <=500000;
            return new(valid ? new(lat,lon,alt) : null,now,D(b,40),valid ? null : "coordinates");
        }
    }

    private sealed class ProbeState
    {
        internal Point? Own;
        internal readonly Dictionary<uint,Point> Points=[];
        internal readonly Dictionary<uint,Point> Previous=[];
        internal readonly HashSet<uint> Outside=[];
        internal readonly List<(uint Id,bool Added,uint? Type,bool Related,DateTimeOffset Utc)> Events=[];
        internal int Dropped,Volume,MaxBytes;
        internal uint Advertised;
        internal bool AddedFailed,RemovedFailed;
        internal void Begin()
        {
            Points.Clear(); Outside.Clear(); Own=null; Volume=MaxBytes=0; Advertised=0;
        }
        internal void Reset()
        {
            Begin(); Previous.Clear(); Events.Clear(); Dropped=0;
        }
        internal void Event(uint id,bool added,uint? type,bool related,DateTimeOffset utc)
        {
            Previous.Remove(id);
            if (Events.Count<Limit) Events.Add((id,added,type,related,utc));
            else Dropped++;
        }
        internal void Bytes(int size)
        {
            Volume+=size;
            MaxBytes=Math.Max(MaxBytes,size);
        }
        internal void Position(uint id,ReadOnlySpan<byte> b,Reception now,string? error,uint total)
        {
            Advertised=Math.Max(Advertised,total);
            if (Points.TryGetValue(id,out var prior)) Points[id]=prior with { Error="duplicate" };
            else if (Points.Count<Limit)
                Points[id]=error==null ? Point.Read(b,now) : new(null,now,double.NaN,error);
        }
        internal static string ReadState(ReadOnlySpan<byte> bytes)
        {
            int end=bytes.IndexOf((byte)0);
            if (end==0) return "empty";
            if (end is <0 or >64) return "invalid";
            var state=Encoding.ASCII.GetString(bytes[..end]).Trim().ToLowerInvariant();
            return state switch
            {
                "init" or "sleep" or "flt plan" or "startup" or "preflight support" or "clearance"
                or "push back 1" or "push back 2" or "pre taxi out" or "taxi out" or "takeoff 1"
                or "takeoff 2" or "t&g depart" or "enroute" or "pattern" or "landing" or "rollout"
                or "go around" or "taxi in" or "shutdown" or "postflight support" or "waypoint"
                or "takeoff" or "taxi" => state,
                _ => "other"
            };
        }
    }

    private static double Metres(GeoPoint a,GeoPoint b) =>
        Distance(a.LatitudeDeg,a.LongitudeDeg,b.LatitudeDeg,b.LongitudeDeg);

    private TrafficSurvey Snapshot(Reception now,double elapsed)
    {
        var p=_probe!;
        var last=_last!;
        bool identity=_user.HasValue && !_self.Any(id=>id!=_user) && !_positions.ContainsKey(_user.GetValueOrDefault());
        var own=identity ? p.Own?.Position : null;
        bool saturated=p.Advertised>=Limit || p.Points.Count>=Limit;
        bool complete=!_invalid && identity && elapsed<=1500 && _received>0 && _received==_totals[1];
        var self=_user.HasValue ? p.Points.GetValueOrDefault(_user.Value) : null;
        double? offset=own!=null && self?.Position is {} here ? Metres(own,here) : null;
        var objects=new List<ProbeObject>();
        var next=new Dictionary<uint,Point>();
        object? Field(int slot,uint id) => _disabled.Contains(slot) || _rejected.Contains(slot)
            ? null : _extras.GetValueOrDefault((slot,id));
        foreach (var id in p.Points.Keys.Union(_history.Keys))
        {
            if (id==_user) continue;
            var raw=p.Points.GetValueOrDefault(id);
            var held=_history.GetValueOrDefault(id);
            bool retained=held!=null && !_positions.ContainsKey(id);
            GeoPoint? point=raw?.Position;
            if (retained && held?.AltitudeFeet is double altitude)
                point=new(held.LatitudeDegrees,held.LongitudeDegrees,altitude);
            bool valid=retained || (raw is {Error:null,Self:0} && !_excluded.Contains(id) && identity && _positions.ContainsKey(id));
            double? distance=valid && own!=null && point!=null ? Metres(own,point) : null;
            var reason=retained ? "retained" : raw?.Error ?? (!identity || raw?.Self!=0 ? "identity" :
                _removed.Contains(id) ? "removed" : _excluded.Contains(id) ? "invalid" :
                distance>radius+1000 ? "outside" : held!=null ? "published" : "notPublished");
            double? step=null,seconds=null;
            string motion=retained ? "retained" : "unknown";
            if (valid && !retained && raw!=null && point!=null && !_removed.Contains(id))
            {
                if (p.Previous.TryGetValue(id,out var prev) && prev.Position!=null)
                {
                    step=Metres(prev.Position,point);
                    seconds=clock.GetElapsedTime(prev.At.Tick,raw.At.Tick).TotalSeconds;
                    motion=step<1 ? "stationary" : seconds>0 && step/seconds>1500 ? "jump" : "moving";
                }
                next[id]=raw;
            }
            string state=!aiState ? "off" : _disabled.Contains(6) || _rejected.Contains(6)
                ? "error" : Field(6,id) as string ?? "absent";
            objects.Add(new(Alias(id),point,valid,reason,distance,retained ? held?.HeadingTrueDegrees : Field(2,id) as double?,
                retained ? held?.GroundSpeedKnots : Field(3,id) as double?,held!=null,retained,
                (now.Utc-(retained ? held?.ObservedAtUtc : raw?.At.Utc))?.TotalMilliseconds,
                distance==0,point is {LatitudeDeg:0,LongitudeDeg:0},motion,step,seconds,state,
                Field(4,id)!=null,Field(5,id)!=null));
        }
        p.Previous.Clear();
        foreach (var pair in next) p.Previous.Add(pair.Key,pair.Value);
        var events=p.Events.Select(e=>new ObjectChange(e.Utc,Alias(e.Id),e.Added,e.Type,
            e.Related || p.Points.ContainsKey(e.Id) || _history.ContainsKey(e.Id))).ToArray();
        int dropped=p.Dropped;
        p.Events.Clear(); p.Dropped=0;
        int? count=last.Contacts?.Length;
        string status=!complete ? last.Status=="INVALID" ? "INVALID" : "INCOMPLETE" :
            objects.Any(o=>!o.Valid || o.Decision=="removed") ? "REJECTED" :
            p.Outside.Count>0 ? count>0 ? "FILTERED" : "OUTSIDE_ONLY" :
            count==0 ? "EMPTY" : "OK";
        bool eligible=complete && own!=null && !saturated && objects.All(o=>o.Valid && !o.Retained &&
            !o.ZeroPair && !o.SameLatLon && o.Motion!="jump" && o.Decision!="removed") &&
            offset is not >1000 && own is not {LatitudeDeg:0,LongitudeDeg:0};
        return new(now.Utc,now.Tick,clock.TimestampFrequency,_generation,_sequence,radius,objectType,
            budgetMs,elapsed,_demand,[.._raw],[.._totals],p.Advertised,p.Volume,p.MaxBytes,_late,_firstMs,
            _lastMs,complete,eligible,saturated,status,last.Status,count,
            identity && !saturated ? p.Points.Keys.Count(id=>id!=_user) : null,own,
            (now.Utc-p.Own?.At.Utc)?.TotalMilliseconds,offset,(self?.At.Utc-p.Own?.At.Utc)?.TotalMilliseconds,
            objects.ToArray(),events,dropped,p.AddedFailed,p.RemovedFailed,new(_reasons),last.Detail);
    }
}
