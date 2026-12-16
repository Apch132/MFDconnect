using Bench;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text.Json;

internal sealed class ProbeRun(Block[] blocks, int seconds, int warmup, TraceWriter trace)
{
    private sealed class StreamStats
    {
        public double First = -1;
        public double Last;
        public double InitialGap;
        public readonly Dictionary<int,List<double>> Windows = [];
        public int Count;
        public readonly List<double> Gaps = [];
        public readonly HashSet<uint> Objects = [];
    }
    private readonly Dictionary<uint, StreamStats> _stats = blocks.ToDictionary(b => b.Id, _ => new StreamStats());
    private readonly Stopwatch _clock = new();
    private double _startMs, _endMs;
    private long _allocatedAtStart;
    private TimeSpan _cpuAtStart;
    private long _allocatedAtEnd;
    private TimeSpan _cpuAtEnd;
    private void CaptureCost(double ms)
    {
        if (ms < warmup * 1000 || _allocatedAtEnd > 0) return;
        if (_allocatedAtStart == 0)
        {
            using var p = Process.GetCurrentProcess();
            _startMs = ms;
            _cpuAtStart = p.TotalProcessorTime;
            _allocatedAtStart = GC.GetTotalAllocatedBytes(true);
        }
        else if (ms >= (warmup + seconds) * 1000 - 50)
        {
            _endMs = ms;
            _allocatedAtEnd = GC.GetTotalAllocatedBytes(true);
            using var p = Process.GetCurrentProcess();
            _cpuAtEnd = p.TotalProcessorTime;
        }
    }
    internal bool CompactTrace { get; } = Environment.GetEnvironmentVariable("MFD_BENCH_COMPACT") == "1";
    private int _errors;
    private readonly object _sync = new();
    public Block[] Blocks => blocks;
    public void Start() { _clock.Start(); Log("session", "start"); }
    public bool Running => _clock.Elapsed.TotalSeconds < warmup + seconds;
    public void Log(string group, string kind, string? detail = null) => trace.Write(1, group, kind, detail);
    public void Reject(string group, string reason)
    {
        Interlocked.Increment(ref _errors);
        Log(group, "rejected", reason);
    }

    public void Receive(Block block, ReadOnlySpan<double> values, uint? objectId = null)
    {
        lock (_sync)
        {
            double ms = _clock.Elapsed.TotalMilliseconds;
            if (values.Length != block.Fields.Length) { Reject(block.Name, "size"); return; }
            foreach (double v in values)
                if (!double.IsFinite(v)) { Reject(block.Name, "nonfinite"); return; }
            var st = _stats[block.Id];
            if (objectId is uint id && st.Objects.Add(id) && st.Objects.Count > 1)
                Reject(block.Name, $"object changed to {id}");
            if (st.First < 0) st.First = ms;
            if (CompactTrace) CaptureCost(ms);
            if (ms < warmup * 1000 || ms >= (warmup + seconds) * 1000) return;
            var at = ms - warmup * 1000;
            int window = (int)(at / 10000);
            if (!st.Windows.TryGetValue(window, out var gaps)) st.Windows[window] = gaps = [];
            if (st.Count > 0)
            {
                st.Gaps.Add(at - st.Last);
                gaps.Add(at - st.Last);
            }
            else st.InitialGap = at;
            st.Last = at;
            st.Count++;
            Log(block.Name, "sample", $"{at:F3} {string.Join(" ", values.ToArray())}");
        }
    }

    private static double P(List<double> sorted, double p) =>
        sorted.Count == 0 ? -1 : sorted[(int)Math.Ceiling(p * sorted.Count) - 1];

    private int Report(string transport)
    {
        lock (_sync)
        {
            if (_allocatedAtEnd > 0)
                Log("bench", "measurement_cost", $"duration_ms={_endMs - _startMs:F1} cpu_ms={(_cpuAtEnd - _cpuAtStart).TotalMilliseconds:F1} allocated_bytes={_allocatedAtEnd - _allocatedAtStart}");
            bool ok = !Running && _errors == 0 && trace.Lost == 0;
            Console.WriteLine("transport,group,seconds,count,hz,first_ms,gap_p50_ms,gap_p95_ms,gap_p99_ms,max_gap_ms,tail_ms,errors,lost,pass,stream_timing_ok");
            foreach (var b in blocks)
            {
                var st = _stats[b.Id];
                foreach (var (index, gaps) in st.Windows)
                {
                    gaps.Sort();
                    Log(b.Name, "window", $"start_s={index * 10} n={gaps.Count + (index == 0 ? 1 : 0)} p50_ms={P(gaps,.5):F3} p95_ms={P(gaps,.95):F3} p99_ms={P(gaps,.99):F3} max_ms={P(gaps,1):F3}");
                }
                var tail = seconds * 1000 - st.Last;
                st.Gaps.Sort();
                var gap = st.Gaps.Count == 0 ? -1 : st.Gaps[^1];
                var hz = (double)st.Count / seconds;
                bool timing = st.First >= 0 && st.First <= (b.Slow ? 3000 : 2000) &&
                    hz >= (b.Slow ? 0.9 : 18) && gap >= 0 &&
                    Math.Max(st.InitialGap, Math.Max(gap, tail)) <= (b.Slow ? 3000 : 250) &&
                    P(st.Gaps, .95) <= (b.Slow ? 2000 : 100);
                bool pass = timing && _errors == 0 && trace.Lost == 0;
                ok &= pass;
                Console.WriteLine($"{transport},{b.Name},{seconds},{st.Count},{hz:F3},{st.First:F3},{P(st.Gaps,.5):F3},{P(st.Gaps,.95):F3},{P(st.Gaps,.99):F3},{gap:F3},{tail:F3},{_errors},{trace.Lost},{pass},{timing}");
            }
            return ok ? 0 : 1;
        }
    }

    public static async Task<int> Execute(string[] args)
    {
        if (args.Length != 5 || args[1] is not ("native" or "managed" or "wrapper" or "scalar")
            || !int.TryParse(args[3], out int seconds) || seconds is < 5 or > 1800
            || !int.TryParse(args[4], out int warmup) || warmup is < 0 or > 60
            || (args[1] == "scalar" && args[2] != "altitude")
            || (args[2] == "internal" && args[1] != "wrapper")
            || Block.Select(args[2]).Length == 0)
        {
            Console.Error.WriteLine("probe native|managed|wrapper|scalar altitude|internal|rt|fast|env|trio|all|catalogue|<family> seconds warmup");
            return 2;
        }
        if (!OperatingSystem.IsWindows() || RuntimeInformation.ProcessArchitecture != Architecture.X64)
        {
            Console.Error.WriteLine("Windows x64 and a running MSFS 2024 flight are required.");
            return 2;
        }
        var blocks = Block.Select(args[2]);
        await using var trace = new TraceWriter($"probe-{args[1]}-{args[2]}-{Guid.NewGuid():N}.jsonl");
        var run = new ProbeRun(blocks, seconds, warmup, trace);
        try
        {
            // The probe runs in its own short-lived child. Pin this SDK binary for
            // that process only and keep it loaded until all callbacks have stopped.
            if (Environment.GetEnvironmentVariable("MFD_NATIVE_DLL") is { Length: > 0 } dll)
            {
                var handle = NativeLibrary.Load(Path.GetFullPath(dll));
                foreach (var asm in new[] { typeof(ProbeRun).Assembly, typeof(SimConnect.NET.SimConnectClient).Assembly })
                    NativeLibrary.SetDllImportResolver(asm, (name, _, _) =>
                        name.Equals("SimConnect.dll", StringComparison.OrdinalIgnoreCase) ? handle : IntPtr.Zero);
            }
            run.Log("bench", "settings", string.Join(" ", args));
            foreach (var b in blocks)
                run.Log(b.Name, "schema", JsonSerializer.Serialize(new { b.Id, b.Period,
                    Fields = b.Fields.Select(f => new { f.Name, f.Unit }) }));
            switch (args[1])
            {
                case "native": NativeReference.Compare(run); break;
                case "managed": ManagedReference.Compare(run); break;
                default: await WrapperProbe.Compare(run, args[1] == "scalar"); break;
            }
        }
        catch (Exception ex)
        {
            run.Reject("session", ex.ToString());
            Console.Error.WriteLine(ex);
            return ex.GetBaseException() is FileNotFoundException or DllNotFoundException or BadImageFormatException ? 2 : 1;
        }
        using var process = Process.GetCurrentProcess();
        run.Log("bench", "cost", $"cpu_ms={process.TotalProcessorTime.TotalMilliseconds:F1} peak_bytes={process.PeakWorkingSet64} allocated_bytes={GC.GetTotalAllocatedBytes()}");
        return run.Report(args[1]);
    }

    public void RecordModules()
    {
        using var process = Process.GetCurrentProcess();
        foreach (ProcessModule module in process.Modules)
        {
            if (!module.ModuleName.Contains("SimConnect", StringComparison.OrdinalIgnoreCase)) continue;
            if (module.ModuleName.Equals("SimConnect.dll", StringComparison.OrdinalIgnoreCase)
                && Environment.GetEnvironmentVariable("MFD_NATIVE_DLL") is { Length: > 0 } expected
                && !StringComparer.OrdinalIgnoreCase.Equals(Path.GetFullPath(expected), Path.GetFullPath(module.FileName)))
                throw new BadImageFormatException("Different native SimConnect library loaded: " + module.FileName);
            using var stream = File.OpenRead(module.FileName);
            Log("session", "module", $"{module.FileName} {module.FileVersionInfo.FileVersion} {Convert.ToHexString(SHA256.HashData(stream))}");
        }
    }

    internal static async Task VerifyTraceAsync()
    {
        var path = Path.Combine(Path.GetTempPath(), $"mfd-probe-{Guid.NewGuid():N}.jsonl");
        try
        {
            await using (var trace = new TraceWriter(path))
            {
                var blocks = Block.Select("trio");
                var run = new ProbeRun(blocks, 5, 0, trace);
                run.Start();
                foreach (var b in blocks)
                {
                    var data = new double[b.Fields.Length];
                    run.Receive(b, data);
                    run.Receive(b, data.AsSpan(1));
                    data[0] = double.NaN;
                    run.Receive(b, data);
                    if (run._stats[b.Id].Count != 1) throw new InvalidDataException(b.Name);
                }
                if (run._errors != 6) throw new InvalidDataException("Rejected payload count");
            }
            var records = File.ReadAllLines(path);
            if (records.Length != 11) throw new InvalidDataException("Trace count");
            foreach (var line in records)
            {
                using var record = JsonDocument.Parse(line);
                _ = record.RootElement.GetProperty("Kind").GetString();
            }
        }
        finally { File.Delete(path); }
    }

    public static void Verify()
    {
        if (Block.Select("trio").Length != 3 || Block.Select("all").Length != 12 ||
            Block.Select("bad").Length != 0 || P([1, 2, 3, 4], .95) != 4)
            throw new InvalidDataException("Invalid probe manifest or percentile");
        NativeReference.VerifyDecoder();
    }
}
