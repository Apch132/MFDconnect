using System.Collections.Concurrent;
using System.Diagnostics;

internal sealed record LiveResult(double Seconds, long Published, long Distinct, double P95,
    double P99, long Rt, long Fast, long Env, long Errors, long Starts, long Lost)
{
    internal IEnumerable<string> Failures()
    {
        if (Starts != 1) yield return "session_generation";
        if (Errors != 0) yield return "exception_or_rejection";
        if (Lost != 0) yield return "trace_incomplete";
        if (Rt < Seconds * 18) yield return "realtime_rx";
        if (Fast < Seconds * 9) yield return "fast_rx";
        if (Env < Seconds * 0.9) yield return "environment_rx";
        if (Published / Seconds is < 18 or > 21) yield return "publish_rate";
        if (Distinct / Seconds < 18) yield return "motion_rate";
        if (!double.IsFinite(P95) || P95 > 100) yield return "p95";
        if (!double.IsFinite(P99) || P99 > 150) yield return "p99";
    }
}

internal sealed class RunMetrics(TraceWriter trace)
{
    private readonly ConcurrentDictionary<string, long> _counts = new();
    private readonly Dictionary<string, long> _last = [];
    private readonly long _origin = Stopwatch.GetTimestamp();

    internal bool CheckContinuity()
    {
        lock (_last)
            return _last.Count == 3 && _last.All(pair =>
                Stopwatch.GetElapsedTime(pair.Value).TotalMilliseconds <= LimitMs(pair.Key));
    }

    private static double LimitMs(string group) => group switch
    {
        "Realtime" => 250,
        "Fast" => 300,
        _ => 3000
    };

    public long Count(string key) => _counts.GetValueOrDefault(key);

    public void Observe(int generation, string group, string kind, string? detail)
    {
        trace.Write(generation, group, kind, detail);
        if (kind == "discovered" && Stopwatch.GetElapsedTime(_origin).TotalSeconds <= 5)
            _counts.AddOrUpdate(kind, 1, (_, n) => n + 1);
        if (kind == "accepted" && group is "Realtime" or "Fast" or "Environment")
        {
            lock (_last)
            {
                var now = Stopwatch.GetTimestamp();
                var first = !_last.TryGetValue(group, out var previous);
                var elapsed = Stopwatch.GetElapsedTime(first ? _origin : previous, now).TotalMilliseconds;
                if (first) trace.Write(generation, group, "first_accepted", elapsed.ToString("F3"));
                var limit = first ? (group == "Environment" ? 3000 : 2000) : LimitMs(group);
                if (elapsed > limit)
                {
                    _counts.AddOrUpdate("gaps", 1, (_, n) => n + 1);
                    trace.Write(generation, group, "gap", elapsed.ToString("F3"));
                }
                _last[group] = now;
            }
            _counts.AddOrUpdate(group, 1, (_, n) => n + 1);
        }
        if (kind is "subscribe_error" or "exception" or "rejected" or "unmatched" or "late_error" or "retired_packet" or "stop_error" or "clear_error" or "Fault" or "Timeout" or "Rejected")
            _counts.AddOrUpdate("errors", 1, (_, n) => n + 1);
        if (group == "session" && kind == "start")
            _counts.AddOrUpdate("starts", 1, (_, n) => n + 1);
    }

    internal static int SelfTest()
    {
        var good = new LiveResult(60, 1200, 1200, 55, 80, 4200, 4200, 60, 0, 1, 0);
        var historical = new LiveResult(61.01, 978, 141, 688.1, 810.3, 0, 0, 0, 0, 1, 0);
        var failures = historical.Failures().ToArray();
        Console.WriteLine("Historical failure reasons: " + string.Join(",", failures));
        return good.Failures().Any() || failures.Length != 7 ||
            new[] { good with { Rt = 0 }, good with { Fast = 0 }, good with { Env = 0 },
                good with { Starts = 2 }, good with { Errors = 1 }, good with { Lost = 1 },
                good with { P95 = double.NaN }, good with { P99 = 151 } }
            .Any(x => !x.Failures().Any()) ? 1 : 0;
    }
}
