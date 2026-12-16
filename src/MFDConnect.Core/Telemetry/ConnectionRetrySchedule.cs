namespace MFDConnect.Core.Telemetry;

/// <summary>
/// Pure bounded exponential backoff for WaitingForSimulator / Reconnecting policies.
/// </summary>
public static class ConnectionRetrySchedule
{
    /// <summary>
    /// Computes delay for a zero-based attempt: <c>min(max, initial × multiplier^attempt)</c>.
    /// </summary>
    public static TimeSpan ComputeBackoff(
        int attemptZeroBased,
        TimeSpan initialBackoff,
        double multiplier,
        TimeSpan maxBackoff)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(attemptZeroBased);

        if (initialBackoff < TimeSpan.Zero)
        {
            throw new ArgumentOutOfRangeException(nameof(initialBackoff));
        }

        if (maxBackoff < TimeSpan.Zero)
        {
            throw new ArgumentOutOfRangeException(nameof(maxBackoff));
        }

        if (multiplier < 1.0)
        {
            throw new ArgumentOutOfRangeException(nameof(multiplier), "Multiplier must be >= 1.");
        }

        if (initialBackoff == TimeSpan.Zero || maxBackoff == TimeSpan.Zero)
        {
            return TimeSpan.Zero;
        }

        var factor = Math.Pow(multiplier, attemptZeroBased);
        if (double.IsInfinity(factor) || double.IsNaN(factor))
        {
            return maxBackoff;
        }

        var ms = initialBackoff.TotalMilliseconds * factor;
        if (double.IsInfinity(ms) || ms >= maxBackoff.TotalMilliseconds)
        {
            return maxBackoff;
        }

        return TimeSpan.FromMilliseconds(ms);
    }
}
