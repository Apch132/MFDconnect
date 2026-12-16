using System.Text.Json;

namespace MFDConnect.SimConnect.Acquisition;

internal sealed record DistanceStats(int N,double? MinM,double? MedianM,double? P95M,double? MaxM,int[] Bins)
{
    internal static DistanceStats From(IEnumerable<double?> input)
    {
        var sorted=input.OfType<double>().Where(d=>double.IsFinite(d) && d>=0).Order().ToArray();
        int n=sorted.Length;
        var bins=new int[7];
        foreach (double value in sorted)
            bins[value switch { <1000=>0, <5000=>1, <10000=>2, <20000=>3, <50000=>4, <=100000=>5, _=>6 }]++;
        return n==0 ? new(0,null,null,null,null,bins) :
            new(n,sorted[0],(sorted[(n-1)/2]+sorted[n/2])/2,sorted[(int)Math.Ceiling(.95*n)-1],sorted[^1],bins);
    }
}

internal sealed class TrafficSurveyReport
{
    internal int Cycles,Complete,WithContacts,Empty,Filtered,Degraded,Indeterminate,Eligible;
    internal int ExitCode(bool lost,int dropped) => lost || dropped>0 || WithContacts+Empty==0 ? 1 : 0;
    internal string Summary(bool lost,int dropped) =>
        $"cycles={Cycles} inventoriesComplete={Complete} withContacts={WithContacts} confirmedEmpty={Empty} " +
        $"filteredCycles={Filtered} degraded={Degraded} indeterminate={Indeterminate} rangeEligible={Eligible} " +
        $"disconnected={lost} droppedCycles={dropped}";

    internal static string Json(TrafficSurvey s,bool includePositions)
    {
        bool NullIsland(ProbeObject x) => x.ZeroPair && x.DistanceM>s.RadiusM+1000;
        var current=s.Objects.Where(x=>!x.Retained).ToArray();
        var received=DistanceStats.From(current.Where(x=>x.Valid && !NullIsland(x)).Select(x=>x.DistanceM));
        var rejected=current.Where(x=>!x.Published).ToArray();
        var published=DistanceStats.From(s.Objects.Where(x=>x.Published).Select(x=>x.DistanceM));
        return JsonSerializer.Serialize(new
        {
            Schema=2,s.Utc,s.MonotonicTick,s.Frequency,s.Generation,s.Sequence,s.RadiusM,s.Type,s.BudgetMs,s.ElapsedMs,
            s.Requests,s.Raw,s.Expected,s.PositionTotal,s.Bytes,s.MaxPacketBytes,s.LateTotal,s.FirstMs,s.LastMs,
            s.InventoryComplete,s.RangeEligible,s.Saturated,s.Status,s.RuntimeStatus,s.Published,s.ExternalUnique,
            s.OwnAgeMs,s.SlotOffsetM,s.SlotSkewMs,s.DroppedEvents,s.AddedFailed,s.RemovedFailed,s.Reasons,
            Received=received,PublishedDistances=published,
            UsableDistances=DistanceStats.From(current.Where(x=>x.Published && x.Valid && !NullIsland(x)).Select(x=>x.DistanceM)),
            RejectedDistances=DistanceStats.From(rejected.Where(x=>x.Valid && !NullIsland(x)).Select(x=>x.DistanceM)),
            InvalidPositions=rejected.Count(x=>x.Decision=="coordinates"),
            IdentityIssues=rejected.Count(x=>x.Decision=="identity"),
            RemoteZeroPairs=current.Count(NullIsland),
            RejectedWithoutUsableDistance=rejected.Count(x=>!x.Valid || x.DistanceM==null || NullIsland(x)),
            OutsideNonZero=rejected.Count(x=>x.Decision=="outside" && !NullIsland(x)),
            Retained=s.Objects.Count(x=>x.Retained),
            Optional=new
            {
                MissingTitle=s.Objects.Count(x=>!x.Retained && !x.TitlePresent),
                MissingAtcId=s.Objects.Count(x=>!x.Retained && !x.AtcIdPresent),
                PublishedMissingTitle=s.Objects.Count(x=>x.Published && !x.Retained && !x.TitlePresent),
                PublishedMissingAtcId=s.Objects.Count(x=>x.Published && !x.Retained && !x.AtcIdPresent),
                PublishedMissingHeading=s.Objects.Count(x=>x.Published && !x.HeadingDeg.HasValue),
                PublishedMissingSpeed=s.Objects.Count(x=>x.Published && !x.SpeedKt.HasValue)
            },
            Decisions=s.Objects.GroupBy(x=>x.Decision).ToDictionary(g=>g.Key,g=>g.Count()),
            Motion=s.Objects.GroupBy(x=>x.Motion).ToDictionary(g=>g.Key,g=>g.Count()),
            Same=s.Objects.Count(x=>x.SameLatLon),Zeros=s.Objects.Count(x=>x.ZeroPair),
            AiStates=s.Objects.GroupBy(x=>x.AiState).ToDictionary(g=>g.Key,g=>g.Count()),
            Events=s.Events.GroupBy(e=>(e.Added?"add":"remove")+"-"+(e.Type?.ToString()??"na")+
                (e.Related?"-related":"-other")).ToDictionary(g=>g.Key,g=>g.Count()),
            Private=includePositions ? new {s.Own,s.Objects,s.Events} : null
        });
    }

    internal void Record(TrafficSurvey s)
    {
        Cycles++;
        if (s.InventoryComplete) Complete++;
        if (s.RangeEligible) Eligible++;
        if (s.Published>0) WithContacts++;
        if (s.Status=="EMPTY") Empty++;
        if (s.Published==null) Indeterminate++;
        if (s.RuntimeStatus=="DEGRADED") Degraded++;
        if (s.Status is "FILTERED" or "OUTSIDE_ONLY") Filtered++;
    }
}
