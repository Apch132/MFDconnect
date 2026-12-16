namespace MFDConnect.SimConnect;

/// <summary>Real adapter knobs — mirrors Fake resilience defaults unless overridden.</summary>
public sealed class SimConnectTelemetryOptions
{
    public static readonly TimeSpan MinSnapshotPeriod = TimeSpan.FromMilliseconds(50);
    public static readonly TimeSpan MaxSnapshotPeriod = TimeSpan.FromMilliseconds(100);

    public TimeSpan SnapshotPeriod { get; init; } = TimeSpan.FromMilliseconds(50);

    public TimeSpan SamplePeriod { get; init; } = TimeSpan.FromMilliseconds(50);

    public TimeSpan FreshnessWindow { get; init; } = TimeSpan.FromMilliseconds(250);

    public TimeSpan InitialBackoff { get; init; } = TimeSpan.FromMilliseconds(25);

    public double BackoffMultiplier { get; init; } = 2.0;

    public TimeSpan MaxBackoff { get; init; } = TimeSpan.FromMilliseconds(500);

    public int MaxReconnectAttempts { get; init; } = 5;

    public bool AutoReconnectOnLoss { get; init; } = true;

    public bool AutoWaitForSimulator { get; init; } = true;

    public TimeSpan ResilienceIdlePeriod { get; init; } = TimeSpan.FromMilliseconds(20);

    public double NominalPublishHz { get; init; } = 20;

    public TimeProvider TimeProvider { get; init; } = TimeProvider.System;

    public string ApplicationName { get; init; } = "MFDConnect";

    public void Validate()
    {
        if (FreshnessWindow <= TimeSpan.Zero)
        {
            throw new ArgumentOutOfRangeException(nameof(FreshnessWindow));
        }

        if (NominalPublishHz is < 10 or > 20)
        {
            throw new ArgumentOutOfRangeException(nameof(NominalPublishHz));
        }

        if (SnapshotPeriod < MinSnapshotPeriod || SnapshotPeriod > MaxSnapshotPeriod)
        {
            throw new ArgumentOutOfRangeException(nameof(SnapshotPeriod));
        }

        if (SamplePeriod <= TimeSpan.Zero)
        {
            throw new ArgumentOutOfRangeException(nameof(SamplePeriod));
        }

        if (MaxBackoff < InitialBackoff)
        {
            throw new ArgumentOutOfRangeException(nameof(MaxBackoff));
        }

        if (BackoffMultiplier < 1.0)
        {
            throw new ArgumentOutOfRangeException(nameof(BackoffMultiplier));
        }

        if (MaxReconnectAttempts < 1)
        {
            throw new ArgumentOutOfRangeException(nameof(MaxReconnectAttempts));
        }

        ArgumentNullException.ThrowIfNull(TimeProvider);
        ArgumentException.ThrowIfNullOrWhiteSpace(ApplicationName);
    }
}
