using MFDConnect.SimConnect.Efb;
using MFDConnect.Core.Map;

namespace MFDConnect.SimConnect.Tests;

public sealed class EfbTests
{
    private sealed class Clock : TimeProvider
    {
        public int Seconds;
        public override long GetTimestamp() => Seconds*TimestampFrequency;
    }

    [Fact]
    public void Frames_are_bounded_ordered_and_terminated()
    {
        var f = new BusFrames();
        Assert.Null(f.Push(1,2,"bad"u8));
        Assert.Null(f.Push(0,2,"test\0"u8));
        Assert.Equal("test2",f.Push(1,2,"2\0"u8));
        Assert.Null(f.Push(0,17,"oversize"u8));
        Assert.Null(f.Push(0,1,new byte[1025]));
        Assert.Throws<ArgumentException>(()=>RouteInbox.Encode(new string('x',32)));
    }

    [Fact]
    public void One_nonce_one_atomic_snapshot_with_renewable_freshness()
    {
        var map=new MapFlightPlanSource();
        int events=0;
        map.Changed+=(_,_)=>{events++; Assert.Equal(map.FlightPlan.Revision,map.Waypoints.Revision);};
        var clock=new Clock();
        var inbox=new RouteInbox(map,clock);
        void Read()
        {
            var id=inbox.Begin();
            Assert.Equal(id,inbox.Begin());
            var bytes=RouteInbox.Encode(id);
            Assert.Equal(33,bytes.Length);
            Assert.Equal(0,bytes[32]);
            inbox.Accept($"1|{id}|3|4|GAP,ARR");
            inbox.Accept($"1|{id}|2|4|LL,1,2");
            inbox.Accept($"1|{id}|2|4|LL,1,2");
            inbox.Accept($"1|{id}|1|4|LL,0,0");
            inbox.Accept($"1|{id}|0|4|GAP,DEP");
        }
        Read();
        clock.Seconds=9; Read();
        clock.Seconds=11; inbox.Tick();
        Assert.Equal(1,events);
        Assert.Equal(2,map.FlightPlan.PointCount);
        clock.Seconds=20; inbox.Tick();
        Assert.Equal("STALE",inbox.Status);
        Assert.False(map.Waypoints.IsAvailable);
        var old=inbox.Begin();
        inbox.Clear("DISCONNECTED");
        var current=inbox.Begin();
        inbox.Accept($"1|{old}|0|1|EMPTY");
        Assert.Equal(current,inbox.Pending);
        inbox.Accept($"4|{current}|0|1|EMPTY");
        Assert.Equal("UPDATE REQUIRED",inbox.Status);
        var id=inbox.Begin();
        inbox.Accept($"1|{id}|0|2|LL,1,1");
        inbox.Accept($"1|{id}|0|2|LL,1,2");
        Assert.Equal("INVALID",inbox.Status);
        id=inbox.Begin();
        inbox.Accept($"1|{id}|1|2|LL,0,0");
        clock.Seconds+=3; inbox.Tick();
        Assert.Null(inbox.Pending);
        Assert.Equal("INVALID",inbox.Status);
    }

    [Fact]
    public void Synthetic_airports_and_named_fix_never_cross_a_gap()
    {
        var map=new MapFlightPlanSource();
        var inbox=new RouteInbox(map,new Clock());
        void Plan(params string[] legs)
        {
            var id=inbox.Begin();
            for(int i=legs.Length-1;i>=0;i--) inbox.Accept($"2|{id}|{i}|{legs.Length}|{legs[i]}");
        }
        const string dep="FIX,A,41414141,,,,,DEP,,,0", arr="FIX,A,42424242,,,,,ARR,,,0";
        Plan(dep,"LL,1,2,,","LL,3,4,,",arr);
        Assert.Equal(2,map.FlightPlan.PointCount);
        void Answer(long time,string ident,bool duplicate=false)
        {
            var request=0;
            inbox.Resolver.Dispatch(time,(id,f)=>{request=id;Assert.Equal(ident,f.Ident);});
            Assert.NotEqual(0,request);
            inbox.Resolver.Item(request,new(5,6));
            if (duplicate) inbox.Resolver.Item(request,new(7,8));
            inbox.Resolver.Complete(request);
            inbox.Refresh();
        }
        Answer(100,"AAAA"); Answer(200,"BBBB");
        Assert.Equal(4,map.FlightPlan.PointCount);
        Assert.Equal("AAAA",map.Waypoints.Waypoints[0].Name);
        Assert.Equal("READY",inbox.Status);
        Plan(dep,"FIX,W,5859,4652,,,,LEG,,,0",arr);
        Answer(300,"XY");
        Assert.Equal(3,map.FlightPlan.PointCount);
        Plan(dep,"FIX,V,564F52,4652,,,,LEG,,,0",arr);
        Answer(400,"VOR",true);
        Assert.False(map.FlightPlan.IsAvailable);
        Assert.Equal(2,map.Waypoints.Waypoints.Length);
        Plan(dep,"LL,2,3,,4142",arr);
        Assert.Equal(2,map.FlightPlan.PointCount);
        Assert.Equal("PARTIAL",inbox.Status);
        Plan(dep,"GAP,FIX",arr);
        Assert.False(map.FlightPlan.IsAvailable);
        Plan("EMPTY");
        Assert.False(map.Waypoints.IsAvailable);
        Assert.Equal("EMPTY",map.FlightPlan.StatusLabel);
    }

    [Theory]
    [InlineData("RWY:36:0:0","APP:0:0:0:::31:2:0","","","",4)]
    [InlineData("RWY:36:0:0","0","","","",4)]
    [InlineData("0","APP:0:0:0:::31:2:0","","","",4)]
    [InlineData("RWY:36:0:0","APP:0:0:0:::31:2:0","534944","","",3)]
    [InlineData("RWY:36:0:0","APP:0:0:0:::31:2:0","","53544152","",3)]
    [InlineData("RWY:36:0:0","APP:0:0:0:::31:2:0","","","5452414E53",3)]
    [InlineData("RWY:36:0:0","APP:4:31:2:::31:2:0","","","",3)]
    [InlineData("RWY:36:0:0","APP:0:0:0::5452414E53:31:2:0","","","",3)]
    [InlineData("RWY:36:0:1","APP:0:0:0:::31:2:1","","","",2)]
    [InlineData("RWY:36:0","APP:0:0:0:::31:2","","","",2)]
    public void Runway_selection_preserves_direct_route_but_procedures_keep_gaps(
        string departureDetail,string arrivalDetail,string sid,string star,string arrivalTransition,int expectedPoints)
    {
        var map=new MapFlightPlanSource();
        var inbox=new RouteInbox(map,new Clock());
        var nonce=inbox.Begin();
        string[] legs=[
            $"FIX,A,4C465457,,,,,DEP,{sid},,{departureDetail}",
            "LL,43.6766666666,4.6277777778,41524C4553,",
            "LL,43.5000000000,4.9600000000,4245525245,",
            $"FIX,A,4C464D4C,,,,,ARR,{star},{arrivalTransition},{arrivalDetail}"
        ];
        for (int i=0;i<legs.Length;i++) inbox.Accept($"2|{nonce}|{i}|{legs.Length}|{legs[i]}");
        for (int i=0;i<2;i++)
        {
            int request=0;
            Fix fix=default;
            inbox.Resolver.Dispatch(100+100*i,(id,f)=>{request=id;fix=f;});
            Assert.NotEqual(0,request);
            inbox.Resolver.Item(request,fix.Ident=="LFTW"?new(43.76,4.42):new(43.44,5.21));
            Assert.True(inbox.Resolver.Complete(request));
            inbox.Refresh();
        }
        Assert.Equal(new[]{"LFTW","ARLES","BERRE","LFML"},map.Waypoints.Waypoints.Select(p=>p.Name));
        Assert.Equal(expectedPoints,map.FlightPlan.PointCount);
        var segment=Assert.Single(map.FlightPlan.Segments);
        Assert.Equal(expectedPoints,segment.Points.Length);
        Assert.Equal(expectedPoints==4?"READY":"PARTIAL",inbox.Status);
        Assert.Equal(expectedPoints==4?"":"PROCEDURE",inbox.Gaps);
        if (expectedPoints==4)
            Assert.Equal(new[]{"LFTW","ARLES","BERRE","LFML"},segment.Points.Select(p=>p.Ident));
    }
}
