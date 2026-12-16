using MFDConnect.Shared.Models.SimConnectCatalog;
using System.Diagnostics;
using System.Globalization;
using MFDConnect.SimConnect;
using MFDConnect.Core.Telemetry;
using MFDConnect.Core.Aircraft;
using MFDConnect.SimConnect.Acquisition;
using MFDConnect.Shared.Models.Telemetry;

CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
if (args is ["validate", ..]) return await ValidationRun.Execute(args);
if (args is ["compare", ..]) return await Comparison.Execute(args);
if (args is ["selftest"])
{
    Bench.Block.Verify();
    ProbeRun.Verify();
    await ProbeRun.VerifyTraceAsync();
    Comparison.Verify();
    return RunMetrics.SelfTest();
}
if (args is ["probe", ..]) return await ProbeRun.Execute(args);
if (args is ["profile", var engines, var payload])
{
    if (!int.TryParse(engines, out int n) || n < 0 || n > SimVarIndexLimits.Default.MaxEngines ||
        !int.TryParse(payload, out int stations) || stations < 0 || stations > SimVarIndexLimits.Default.MaxPayloadStations) return 2;
    var c = SimVarCatalog.Default;
    foreach (var f in BlockPlan.Initial(c).Concat(BlockPlan.Indexed(c, false, n))
                 .Concat(BlockPlan.Indexed(c, true, stations)).SelectMany(b => b.Fields).OrderBy(f => f.Key))
        Console.WriteLine(f.Key);
    return 0;
}
if (args is ["catalog"])
{
    Console.WriteLine("group,id,variable,unit,type,cadence,target_ms,indexed,description");
    static string Csv(string s) => "\"" + s.Replace("\"", "\"\"") + "\"";
    foreach (var d in SimVarCatalog.Default.All.OrderBy(d => d.Group).ThenBy(d => d.Id))
        Console.WriteLine($"{d.Group},{Csv(d.Id)},{Csv(d.SimVarName)},{Csv(d.Unit)},{d.ValueKind},{d.Cadence},{SimVarCadenceSchedule.PeriodOf(d.Cadence)?.TotalMilliseconds},{d.IsIndexed},{Csv(d.DiagnosticDescription)}");
    return 0;
}
if (args is ["native", var duration] && int.TryParse(duration, out var length) && length >= 5)
    return NativeReference.Run(length);
if (args.Length != 3 || args[0] is not ("live" or "silence" or "slow")
    || !int.TryParse(args[1], out var seconds) || seconds < 5
    || !int.TryParse(args[2], out var count) || count is < 1 or > 16)
{
    Console.Error.WriteLine("TelemetryBench live|silence|slow seconds consumers");
    return 2;
}
var scenario = args[0];
if (scenario == "live" && !OperatingSystem.IsWindows())
{
    Console.Error.WriteLine("Live mode requires Windows and SimConnect.dll");
    return 2;
}
var options = new SimConnectTelemetryOptions();
var watch = Stopwatch.StartNew();
using var process = Process.GetCurrentProcess();
var live = scenario == "live" ? new SimConnectNetSession(options, tracker: new MFDConnect.Core.SimConnectCatalog.SimVarAvailabilityTracker()) : null;
var prefix = $"live-{Guid.NewGuid():N}";
var fields = live == null ? null : new FieldMetrics();
bool smokeTrace = Environment.GetEnvironmentVariable("MFD_SMOKE_TRACE") == "1";
await using var trace = live is null && !smokeTrace ? null :
    new TraceWriter(prefix + (seconds >= 1800 || smokeTrace ? ".jsonl.gz" : ".jsonl"));
var metrics = live is null ? null : new RunMetrics(trace!);
if (live is not null)
{
    live.Diagnostics = metrics!.Observe;
    live.ObserveField = fields!.Record;
}
ISimConnectSession session = live is null
    ? new ScriptedSimConnectSession(read: _ => Task.FromResult<SimConnectAircraftSample?>(
        scenario == "silence" && watch.Elapsed.TotalSeconds is >= 1 and < 3
        ? null : ScriptedSimConnectSession.CreateDefaultSample() with { CapturedAtUtc = DateTimeOffset.UtcNow }))
    : live;
await using var provider = new SimConnectTelemetryProvider(options, session);
using var coordinator = new AircraftStateCoordinator(provider, isolate: true);
using var domain = new AircraftStateService(coordinator, isolateConsumers: true);
var delivered = new long[count];
var consumers = Enumerable.Range(0, count).Select(i =>
    domain.Subscribe(s =>
    {
        if (scenario == "slow" && i == 0) Thread.Sleep(180);
        Interlocked.Increment(ref delivered[i]);
        trace?.Write(s.Metadata.AcquisitionGeneration, $"consumer-{i}", "delivered",
            $"publication={s.Metadata.Sequence} source={s.Metadata.MotionSequence}");
    })).ToArray();
long published = 0, distinct = 0, last = 0;
var samples = new Queue<double>();
var allAges = new List<double>();
var window = new List<double>(220);
using var windows = trace == null ? null : new StreamWriter(prefix + "-windows.csv") { AutoFlush = true };
windows?.WriteLine("end_s,window_s,published,distinct,rt,age_p50_ms,age_p95_ms,age_p99_ms,max_ms,gen2_collections");
TimeSpan boundary = TimeSpan.Zero;
long previousPublications = 0, previousDistinct = 0, previousRt = 0;
int previousGc = GC.CollectionCount(2);
provider.SnapshotUpdated += (_, snapshot) =>
{
    Interlocked.Increment(ref published);
    if (provider.Health.LastDataReceivedUtc is { } received)
    {
        var sequence = snapshot.Metadata.MotionSequence;
        if (sequence > 0 && Interlocked.Exchange(ref last, sequence) != sequence)
            Interlocked.Increment(ref distinct);
        lock (samples)
        {
            var age = provider.Health.LatestSnapshotAge?.TotalMilliseconds ?? double.NaN;
            samples.Enqueue(age);
            if (trace is not null) { allAges.Add(age); window.Add(age); }
            trace?.Write(snapshot.Metadata.AcquisitionGeneration, "publish", "motion", $"publication={snapshot.Metadata.Sequence} source={sequence} utcTicks={received.UtcTicks} ageMs={age:F3}");
            while (samples.Count > 1200) samples.Dequeue();
        }
    }

};
Console.WriteLine("scenario,elapsed_s,state,health,dispatch_total,rt_generation,fast_generation,env_generation,published_total,distinct_total,age_p50_ms,age_p95_ms,age_p99_ms,max_ms,cpu_one_core_pct,working_mb,managed_mb,threads,handles,reconnects,delivered_min,delivered_max,drops,faults,rt_total,fast_total,env_total,errors,starts,trace_lost");
await provider.StartAsync();
if (live != null)
{
    foreach (ProcessModule module in process.Modules)
        if (string.Equals(module.ModuleName, "SimConnect.dll", StringComparison.OrdinalIgnoreCase))
            Console.Error.WriteLine($"SimConnect.dll version={module.FileVersionInfo.FileVersion} sha256={Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(File.ReadAllBytes(module.FileName)))}");
}
var cpu = process.TotalProcessorTime;
var start = watch.Elapsed;
bool stale = false, restored = false;
for (var i = 0; i < seconds; i++)
{
    await Task.Delay(1000);
    process.Refresh();
    var now = watch.Elapsed;
    var current = process.TotalProcessorTime;
    var pct = (current - cpu).TotalMilliseconds * 100 / (now - start).TotalMilliseconds;
    start = now;
    cpu = current;
    var h = provider.Health;
    var blocks = live?.HudThroughput;
    if (h.GlobalStatus == TelemetryGlobalStatus.Degraded) stale = true;
    if (stale && h.GlobalStatus == TelemetryGlobalStatus.Ok) restored = true;
    if (windows != null && (now - boundary >= TimeSpan.FromSeconds(10) || i == seconds - 1))
    {
        double[] ages;
        lock (samples) { ages = window.ToArray(); window.Clear(); }
        Array.Sort(ages);
        double Q(double p) => ages.Length == 0 ? double.NaN : ages[(int)Math.Ceiling(ages.Length*p)-1];
        long pub = Interlocked.Read(ref published), fresh = Interlocked.Read(ref distinct), rt = metrics?.Count("Realtime") ?? 0;
        int gc = GC.CollectionCount(2);
        windows.WriteLine($"{now.TotalSeconds:F3},{(now-boundary).TotalSeconds:F3},{pub-previousPublications},{fresh-previousDistinct},{rt-previousRt},{Q(.5):F3},{Q(.95):F3},{Q(.99):F3},{Q(1):F3},{gc-previousGc}");
        previousPublications = pub;
        previousDistinct = fresh;
        previousRt = rt;
        previousGc = gc;
        boundary = now;
    }
    double[] data;
    lock (samples) data = samples.Order().ToArray();
    double P(double p) => data.Length == 0 ? double.NaN : data[(int)((data.Length - 1) * p)];
    Console.WriteLine($"{scenario},{now.TotalSeconds:F2},{provider.ConnectionState},{h.GlobalStatus},{live?.DispatchCount},{blocks?.Realtime.RxCount},{blocks?.Fast.RxCount},{blocks?.Environment.RxCount},{published},{distinct},{P(.5):F1},{P(.95):F1},{P(.99):F1},{P(1):F1},{pct:F1},{process.WorkingSet64 >> 20},{GC.GetTotalMemory(false) >> 20},{process.Threads.Count},{process.HandleCount},{h.ReconnectCount},{delivered.Min()},{delivered.Max()},{domain.Store.FanoutDroppedCount + coordinator.SnapshotFanoutDroppedCount},{domain.Store.FanoutFaultCount},{metrics?.Count("Realtime")},{metrics?.Count("Fast")},{metrics?.Count("Environment")},{metrics?.Count("errors")},{metrics?.Count("starts")},{trace?.Lost}");
}
var reconnects = provider.Health.ReconnectCount;
var endTick = Stopwatch.GetTimestamp();
var elapsed = watch.Elapsed.TotalSeconds;
if (Environment.GetEnvironmentVariable("MFD_VALIDATION_CHILD") == "1")
    File.WriteAllText("distribution.json", System.Text.Json.JsonSerializer.Serialize(delivered.Select(n => n / elapsed)));
var continuous = metrics?.CheckContinuity() ?? true;
foreach (var subscription in consumers) subscription.Dispose();
await provider.StopAsync();
if (metrics is not null)
{
    allAges.Sort();
    double Age(double p) => allAges.Count == 0 ? double.NaN : allAges[(int)Math.Ceiling(allAges.Count * p)-1];
    var result = new LiveResult(elapsed, published, distinct, Age(.95), Age(.99), metrics.Count("Realtime"),
        metrics.Count("Fast"), metrics.Count("Environment"), metrics.Count("errors"), metrics.Count("starts"), trace!.Lost);
    var failures = result.Failures().ToList();
    var observed = new Dictionary<string,Observation>();
    live!.Inspect(observed);
    failures.AddRange(fields!.Report(observed, endTick, prefix + "-fields.csv"));
    if (live.DiscoveryCompleted != 19 || metrics.Count("discovered") != 1) failures.Add("discovery");
    if (delivered.Min() < .95 * published || domain.Store.FanoutFaultCount != 0) failures.Add("delivery");
    if (!double.TryParse(Environment.GetEnvironmentVariable("MFD_REFERENCE_HZ"), CultureInfo.InvariantCulture,
        out double reference) || !double.IsFinite(reference) || reference < 30) failures.Add("reference_missing");
    else if (metrics.Count("Realtime") < .95 * reference * elapsed) failures.Add("visual_rate");
    if (reconnects > 0) failures.Add("reconnect");
    if (!continuous || metrics.Count("gaps") > 0) failures.Add("stream_interruption");
    if (allAges.Any(age => age < 0)) failures.Add("clock_regression");
    File.WriteAllText(prefix + "-summary.json", System.Text.Json.JsonSerializer.Serialize(new
    {
        result, reconnects, delivered, failures,
        Valid = observed.Values.Count(v => v.State == ReadingState.Valid),
        Scheduled = observed.Count, Unresolved = new[] { SimVarIds.OxygenTotalPct },
        Errors = observed.Where(kv => kv.Value.State != ReadingState.Valid)
            .Select(kv => new { kv.Key, Status = kv.Value.State.ToString(), kv.Value.Error })
    }, new System.Text.Json.JsonSerializerOptions
    {
        WriteIndented = true,
        NumberHandling = System.Text.Json.Serialization.JsonNumberHandling.AllowNamedFloatingPointLiterals
    }));
    if (failures.Count != 0)
    {
        Console.Error.WriteLine("LIVE FAIL " + string.Join(",", failures));
        return 1;
    }
}
return distinct == 0 || domain.Store.FanoutFaultCount > 0 || delivered.Min() == 0
    || scenario == "silence" && !restored
    || scenario == "slow" && count > 1 && delivered[1] <= delivered[0] ? 1 : 0;
