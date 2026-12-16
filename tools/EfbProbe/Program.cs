using MFDConnect.SimConnect.Efb;

using MFDConnect.Core.Map;

var source = new MapFlightPlanSource();
if (args is ["--live"])
{
    using var stop = new CancellationTokenSource();
    Console.CancelKeyPress += (_, e) => { e.Cancel = true; stop.Cancel(); };
    new EfbSession(source, Console.WriteLine).Run(stop.Token);
    return;
}
if (args is not ["--self-test"]) throw new ArgumentException("Choose --self-test or --live");
// Synthetic protocol fixtures only.
var clock = new TestClock();
var inbox = new RouteInbox(source,clock);
var token = inbox.Begin();
void Send(string payload, int index=0, int count=1) => inbox.Accept($"1|{token}|{index}|{count}|{payload}");
void Check(bool valid) { if (!valid) throw new Exception(inbox.Status); }
Send("LL,44,2",1,4);
Send("LL,0,0",0,4);
Send("GAP,FIX",2,4);
Check(!source.FlightPlan.IsAvailable);
Send("LL,45,3",3,4);
Check(source.FlightPlan.PointCount==2 && source.Waypoints.Waypoints.Length==3 && inbox.Status=="PARTIAL");
var rev = source.Revision;
token=inbox.Begin();
Send("LL,0,0",0,4); Send("LL,44,2",1,4); Send("GAP,FIX",2,4); Send("LL,45,3",3,4);
Check(source.Revision==rev);
clock.Now=11;
inbox.Tick();
Check(!source.FlightPlan.IsAvailable && !source.Waypoints.IsAvailable && inbox.Status=="STALE");
token=inbox.Begin(); Send("LL,NaN,0"); Check(inbox.Status=="INVALID");
token=inbox.Begin(); Send("EMPTY"); Check(inbox.Status=="EMPTY");
token=inbox.Begin(); Send("UNKNOWN"); Check(inbox.Status=="UNKNOWN");
token=inbox.Begin(); Send("LL,45,3",0,2); Send("LL,44,2",1,2);
Check(source.FlightPlan.IsAvailable);
inbox.Clear("DISCONNECTED"); Send("LL,0,0"); Check(!source.Waypoints.IsAvailable);
Console.WriteLine("PASS synthetic EFB snapshots, gaps, revisions, invalidation and expiry");
sealed class TestClock : TimeProvider
{
    internal long Now;
    public override long TimestampFrequency => 1;
    public override long GetTimestamp() => Now;
}
