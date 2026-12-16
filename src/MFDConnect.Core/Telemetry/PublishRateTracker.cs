namespace MFDConnect.Core.Telemetry;

/// <summary>
/// Bounded sliding-window publish-rate estimator (effective Hz).
/// Uses an injectable <see cref="TimeProvider"/> for deterministic tests.
/// </summary>
public sealed class PublishRateTracker
{
    private readonly TimeProvider _time;
    private readonly TimeSpan _window;
    private readonly Queue<DateTimeOffset> _marks = new();

    public PublishRateTracker(TimeProvider? time = null, TimeSpan? window = null)
    {
        _time = time ?? TimeProvider.System;
        _window = window ?? TimeSpan.FromSeconds(1);
        if (_window <= TimeSpan.Zero)
        {
            throw new ArgumentOutOfRangeException(nameof(window), "Window must be positive.");
        }
    }

    public int SampleCount => _marks.Count;

    public void Mark(DateTimeOffset? atUtc = null)
    {
        var now = atUtc ?? _time.GetUtcNow();
        _marks.Enqueue(now);
        Trim(now);
    }

    public double? EffectiveHz(DateTimeOffset? atUtc = null)
    {
        var now = atUtc ?? _time.GetUtcNow();
        Trim(now);
        if (_marks.Count < 2)
        {
            return _marks.Count == 1 ? null : null;
        }

        var oldest = _marks.Peek();
        var span = now - oldest;
        if (span <= TimeSpan.Zero)
        {
            return null;
        }

        return (_marks.Count - 1) / span.TotalSeconds;
    }

    public void Reset() => _marks.Clear();

    private void Trim(DateTimeOffset now)
    {
        var cutoff = now - _window;
        while (_marks.Count > 0 && _marks.Peek() < cutoff)
        {
            _ = _marks.Dequeue();
        }
    }
}
