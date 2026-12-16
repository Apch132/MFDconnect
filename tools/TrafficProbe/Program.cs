using MFDConnect.SimConnect.Acquisition;
using System.Runtime.InteropServices;
using System.Threading.Channels;
using System.Diagnostics;

if (!OperatingSystem.IsWindows() || RuntimeInformation.ProcessArchitecture != Architecture.X64)
{
    Console.Error.WriteLine("Windows x64 and the official SimConnect.dll are required.");
    return 2;
}

int Usage()
{
    Console.Error.WriteLine("TrafficProbe [radius_m 1..200000] [duration_s 5..600] [budget_ms 300..950] " +
        "[type 2=aircraft 3=helicopter] [--summary new.jsonl] [--private new.jsonl] [--ai-state]");
    return 2;
}

uint radius=20000, type=2;
int seconds=90, budget=600;
bool candidate=false;
string? summaryPath=null, privatePath=null;
int pos=Array.FindIndex(args,x=>x.StartsWith("--",StringComparison.Ordinal));
if (pos<0) pos=args.Length;
if (pos>4 || (pos>0 && !uint.TryParse(args[0],out radius)) ||
    (pos>1 && !int.TryParse(args[1],out seconds)) || (pos>2 && !int.TryParse(args[2],out budget)) ||
    (pos>3 && !uint.TryParse(args[3],out type)) || type is not (2 or 3) || budget is <300 or >950 ||
    radius is 0 or >200000 || seconds is <5 or >600) return Usage();
while (pos<args.Length)
{
    var option=args[pos++];
    if (option=="--ai-state") { candidate=true; continue; }
    if (pos>=args.Length || !args[pos].EndsWith(".jsonl",StringComparison.OrdinalIgnoreCase)) return Usage();
    if (option=="--summary" && summaryPath==null) summaryPath=args[pos++];
    else if (option=="--private" && privatePath==null) privatePath=args[pos++];
    else return Usage();
}
static StreamWriter? NewFile(string? path) => path==null ? null :
    new StreamWriter(new FileStream(path,FileMode.CreateNew,FileAccess.Write,FileShare.Read)) {AutoFlush=true};
StreamWriter? summary=null, local=null;
try
{
    local=NewFile(privatePath);
    summary=NewFile(summaryPath);
}
catch (Exception e) when (e is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
{
    local?.Dispose();
    Console.Error.WriteLine("Cannot create output. Supply distinct NEW files in an existing writable directory.");
    return 2;
}
using var sharedFile=summary;
using var privateFile=local;
if (local!=null) Console.Error.WriteLine("PRIVATE file contains precise coordinates. Keep it local.");
var clock=TimeProvider.System;
using var stop=new CancellationTokenSource(TimeSpan.FromSeconds(seconds));
Console.CancelKeyPress+=(_,e)=>{e.Cancel=true; stop.Cancel();};
var queue=Channel.CreateBounded<TrafficSurvey>(new BoundedChannelOptions(8){SingleReader=true,SingleWriter=true});
int dropped=0,batches=0;
Exception? lost=null;
bool definitionFailed=false;
var scan=new TrafficScan(clock,()=>true,r=>{ if (r.Status=="DEFINITION") definitionFailed=true; },
    radius,budget,type,diagnostics:true,
    survey:s=>{if (!queue.Writer.TryWrite(s)) Interlocked.Increment(ref dropped);},aiState:candidate);
var pump=new DispatchPump(new NativeTransport(),new NoTelemetry(),clock,"MFDConnect TFC probe",1,
    e=>{lost=e;stop.Cancel();},log:(_,_,kind,_)=>{if(kind=="batch_limit") Interlocked.Increment(ref batches);},traffic:scan);
var report=new TrafficSurveyReport();
using var process=Process.GetCurrentProcess();
var cpu=process.TotalProcessorTime;
var watch=Stopwatch.StartNew();
bool ioFailed=false;
void Write(TrafficSurvey s)
{
    if (ioFailed) return;
    try
    {
        report.Record(s);
        summary?.WriteLine(TrafficSurveyReport.Json(s,false));
        local?.WriteLine(TrafficSurveyReport.Json(s,true));
        var before=DistanceStats.From(s.Objects.Where(o=>!o.Retained).Select(o=>o.DistanceM));
        var after=DistanceStats.From(s.Objects.Where(o=>o.Published).Select(o=>o.DistanceM));
        Console.WriteLine($"{s.Utc:HH:mm:ss.fff}Z g={s.Generation} seq={s.Sequence} {s.Status} runtime={s.RuntimeStatus} " +
            $"inventory={s.InventoryComplete} eligible={s.RangeEligible} contacts={s.Published?.ToString()??"N/A"} " +
            $"maxRawM={before.MaxM?.ToString("F0")??"N/A"} maxPublishedM={after.MaxM?.ToString("F0")??"N/A"} " +
            $"elapsedMs={s.ElapsedMs:F0} {s.Detail}");
    }
    catch(IOException) { ioFailed=true; stop.Cancel(); }
}
try
{
    await pump.StartAsync(stop.Token);
    Console.WriteLine($"radius={radius}m budget={budget}ms type={type} source=UNKNOWN aiState={candidate}");
    while (await queue.Reader.WaitToReadAsync(stop.Token))
        while (queue.Reader.TryRead(out var entry)) Write(entry);
}
catch (OperationCanceledException) when (stop.IsCancellationRequested) { }
catch (Exception e) { lost=e; }
finally { await pump.StopAsync(); }
while (queue.Reader.TryRead(out var remaining)) Write(remaining);
if (lost!=null) Console.Error.WriteLine($"Disconnected: {lost.GetType().Name} 0x{lost.HResult:X8}");
if (definitionFailed) Console.Error.WriteLine("Essential position definition unavailable.");
if (ioFailed) Console.Error.WriteLine("Output write failed.");
Console.WriteLine(report.Summary(lost!=null,dropped)+
    $" batchLimit={batches} elapsedS={watch.Elapsed.TotalSeconds:F1} cpuMs={(process.TotalProcessorTime-cpu).TotalMilliseconds:F0} peakBytes={process.PeakWorkingSet64}");
return ioFailed ? 1 : report.ExitCode(lost!=null,dropped);

sealed class NoTelemetry : IAcquisitionPlan
{
    public void Reset(ISimConnectTransport api,Reception now) { }
    public void Tick(ISimConnectTransport api,Reception now) { }
    public void Pause(bool paused,Reception now) { }
    public void Receive(ReadOnlySpan<byte> packet,Reception now) { }
    public void Fault(uint code,uint send,uint index,Reception now) { }
}
