using System.Diagnostics;
using MFDConnect.Shared.Models.SimConnectCatalog;
using MFDConnect.SimConnect.Acquisition;

// Written only by the owner thread. Read after StopAsync. Bounded even on an 8 h run.
internal sealed class FieldMetrics
{
    private sealed class Series
    {
        public long First, Last, Count;
        public double Max;
        public readonly int[] Histogram = new int[3002];
        public int Percentile(double p)
        {
            long left = (long)Math.Ceiling((Count - 1) * p);
            for (int i = 0; i < Histogram.Length; i++)
                if ((left -= Histogram[i]) <= 0) return i;
            return 3001;
        }
    }

    private readonly Dictionary<string, Series> _fields = [];
    private readonly long _start = Stopwatch.GetTimestamp();
    private readonly HashSet<string>? _required = Environment.GetEnvironmentVariable("MFD_REQUIRED") is { } path
        ? File.ReadLines(path).Select(s => s.Trim()).Where(s => s.Length > 0 && !s.StartsWith(';')).ToHashSet()
        : null;

    internal void Record(Field field, long tick)
    {
        if (!_fields.TryGetValue(field.Key, out var s)) _fields.Add(field.Key, s = new());
        if (s.Count++ == 0) s.First = tick;
        else
        {
            double ms = Stopwatch.GetElapsedTime(s.Last, tick).TotalMilliseconds;
            s.Max = Math.Max(ms, s.Max);
            s.Histogram[(int)Math.Min(3001, Math.Ceiling(ms))]++;
        }
        s.Last = tick;
    }

    internal List<string> Report(Dictionary<string,Observation> snapshot, long end, string file)
    {
        var failures = new List<string>();
        double seconds = Stopwatch.GetElapsedTime(_start, end).TotalSeconds;
        if (seconds < 60) failures.Add("short_run");
        if (_required is not { Count: > 0 }) failures.Add("profile_missing");
        else foreach (string key in _required.Except(snapshot.Keys)) failures.Add("not_scheduled:" + key);
        using var csv = new StreamWriter(file);
        csv.WriteLine("key,cadence,state,required,count,hz,first_ms,p50_ms,p95_ms,p99_ms,max_ms,end_age_ms,pass");
        foreach (var (key, o) in snapshot.OrderBy(p => p.Key))
        {
            var s = _fields.GetValueOrDefault(key) ?? new Series();
            var period = SimVarCadenceSchedule.PeriodOf(o.Field.Cadence)?.TotalMilliseconds;
            double first = s.Count == 0 ? double.NaN : Stopwatch.GetElapsedTime(_start, s.First).TotalMilliseconds;
            double tail = s.Count == 0 ? double.NaN : Stopwatch.GetElapsedTime(s.Last, end).TotalMilliseconds;
            bool ok = o.State == ReadingState.Valid && s.Count > 0;
            if (period is double ms)
                ok &= s.Count / seconds >= 900 / ms && s.Percentile(.95) <= 2 * ms && s.Max <= 3 * ms && tail <= 3 * ms;
            else ok &= s.Count == 1 && first <= 5000;
            bool required = _required?.Contains(key) ?? true;
            if (!ok && required) failures.Add("field:" + key);
            csv.WriteLine($"{key},{o.Field.Cadence},{o.State},{required},{s.Count},{s.Count/seconds:F3},{first:F2},{s.Percentile(.5)},{s.Percentile(.95)},{s.Percentile(.99)},{s.Max:F2},{tail:F2},{ok}");
        }
        return failures;
    }
}
