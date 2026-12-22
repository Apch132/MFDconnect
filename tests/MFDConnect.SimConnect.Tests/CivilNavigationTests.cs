using MFDConnect.Core.Map;
using MFDConnect.Core.Radar;
using MFDConnect.Shared.Models.Map;
using MFDConnect.SimConnect.Acquisition;
using MFDConnect.SimConnect.Efb;

namespace MFDConnect.SimConnect.Tests;

public sealed class CivilNavigationTests
{
    private sealed class Clock : TimeProvider
    {
        public int Ms=0;
        public override long GetTimestamp() => Ms*TimestampFrequency/1000;
        public override DateTimeOffset GetUtcNow()=>DateTimeOffset.UnixEpoch.AddMilliseconds(Ms);
        public Reception Now=>new(1,GetTimestamp(),GetUtcNow());
    }

    [Fact]
    public void V3_altitudes_are_atomic_and_legacy_routes_remain_readable()
    {
        var clock=new Clock(); var source=new MapFlightPlanSource(); var inbox=new RouteInbox(source,clock);
        string nonce=inbox.Begin();
        Assert.Equal(34,RouteInbox.Encode(nonce,true).Length);
        string[] legs=[
            "FIX,A,4C465457,,,,,DEP,,,0;0:0;1:6500",
            "LL,43.676666,4.627777,41524C4553,;1:3000;1:6500",
            "LL,43.500000,4.960000,4245525245,;2:65;1:6500",
            "FIX,A,4C464D4C,,,,,ARR,,,0;0:0;1:6500"];
        for(int i=legs.Length-1;i>=0;i--) inbox.Accept($"3|{nonce}|{i}|4|{legs[i]}");
        Assert.Equal(6500,source.FlightPlan.CruiseAltitudeFeet);
        Assert.Equal(4,source.FlightPlan.OrderedPoints.Length);
        Assert.Equal(3000,source.FlightPlan.OrderedPoints[1].PlannedAltitudeFeet);
        Assert.Equal(6500,source.FlightPlan.OrderedPoints[2].PlannedAltitudeFeet);
        Assert.Null(source.FlightPlan.OrderedPoints[0].PlannedAltitudeFeet);
        for(int i=0;i<2;i++)
        {
            int request=0; Fix fix=default;
            inbox.Resolver.Dispatch(100+i*100,(id,f)=>{request=id;fix=f;});
            inbox.Resolver.Item(request,fix.Ident=="LFTW"?new(43.76,4.42,310):new(43.44,5.21,70));
            Assert.True(inbox.Resolver.Complete(request));
            inbox.Refresh();
        }
        var route=new CivilFlightPlan(source.FlightPlan,"ARLES",10.7);
        Assert.Equal("LFTW",route.Departure); Assert.Equal("LFML",route.Arrival);
        Assert.Equal(1,route.Active); Assert.True(route.RemainingNm>30);
        Assert.Equal(310,route.Rows[0].Point.FieldElevationFeet);
        // Same immutable geometry, visible near LFTW with both endpoints outside a smaller range.
        foreach(int hdg in new[]{0,90,175,270})
        {
            var view=new TerrainView(1,null,43.76814,4.41556,hdg,10);
            Assert.Contains(route.Map(view,10).Legs,l=>l.Active);
            Assert.NotEmpty(route.Map(view,2.5).Legs);
        }
        Assert.Equal(-1,new CivilFlightPlan(source.FlightPlan,"ATC.",10.7).Active);
        Assert.Equal(1,new CivilFlightPlan(source.FlightPlan,"ATC.",10.7,43.676666,4.627777).Active);
        Assert.Equal(-1,new CivilFlightPlan(source.FlightPlan,"ARLES",10.7,45,5).Active);
        nonce=inbox.Begin();
        for(int i=0;i<legs.Length;i++) inbox.Accept($"2|{nonce}|{i}|4|{legs[i].Split(';')[0]}");
        Assert.Null(source.FlightPlan.CruiseAltitudeFeet);
        Assert.All(source.FlightPlan.OrderedPoints,p=>Assert.Null(p.PlannedAltitudeFeet));
        nonce=inbox.Begin(); inbox.Accept($"3|{nonce}|0|1|EMPTY");
        Assert.Empty(source.FlightPlan.OrderedPoints); Assert.Empty(source.FlightPlan.Segments);
        Assert.Equal(source.FlightPlan.Revision,source.Waypoints.Revision);
    }

    [Fact]
    public void Map_clips_crossing_legs_and_never_joins_discontinuities()
    {
        var source=new MapFlightPlanSource();
        MapFlightPlanPoint a=new("a",0,-1,"X"),b=new("b",0,1,"Y"),c=new("c",1,1,"Y");
        source.ReplaceRoute([new(1,[a,b])],[],"PARTIAL",[a,b,c],null);
        var route=new CivilFlightPlan(source.FlightPlan,"Y",3);
        Assert.Equal(-1,route.Active); Assert.Null(route.TotalNm);
        foreach(int heading in new[]{0,90,180,270})
        {
            var view=new TerrainView(1,null,0,0,heading,10);
            var map=route.Map(view,10); var leg=Assert.Single(map.Legs);
            Assert.Empty(map.Fixes);
            Assert.InRange(Math.Sqrt(leg.X*leg.X+leg.Y*leg.Y),110,132);
            Assert.InRange(Math.Sqrt(leg.U*leg.U+leg.V*leg.V),110,132);
        }
        source.Clear();
        Assert.Empty(new CivilFlightPlan(source.FlightPlan,null,null).Rows);
    }

}
