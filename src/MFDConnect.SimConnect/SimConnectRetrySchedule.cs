namespace MFDConnect.SimConnect;

/// <summary>Pure exponential backoff — same formula as Core Fake schedule.</summary>
internal static class SimConnectRetrySchedule
{
    public static TimeSpan ComputeBackoff(
        int attemptZeroBased,
        TimeSpan initialBackoff,
        double multiplier,
        TimeSpan maxBackoff)
    {
        if (attemptZeroBased < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(attemptZeroBased));
        }

        var factor = Math.Pow(multiplier, attemptZeroBased);
        var ms = initialBackoff.TotalMilliseconds * factor;
        var capped = Math.Min(ms, maxBackoff.TotalMilliseconds);
        return TimeSpan.FromMilliseconds(capped);
    }
}
