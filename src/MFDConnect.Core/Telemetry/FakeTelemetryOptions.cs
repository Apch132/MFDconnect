namespace MFDConnect.Core.Telemetry;

/// <summary>
/// Deterministic fake telemetry knobs for tests and offline Launcher composition.
/// Cadences are validated against the frozen 10–20 Hz publish band when auto-publish is enabled.
/// </summary>
public sealed class FakeTelemetryOptions
{
    /// <summary>Minimum publish period (20 Hz).</summary>
    public static readonly TimeSpan MinSnapshotPeriod = TimeSpan.FromMilliseconds(50);

    /// <summary>Maximum publish period (10 Hz).</summary>
    public static readonly TimeSpan MaxSnapshotPeriod = TimeSpan.FromMilliseconds(100);

    /// <summary>Periodic snapshot publication cadence when auto-publish is enabled (target 10–20 Hz).</summary>
    public TimeSpan SnapshotPeriod { get; init; } = TimeSpan.FromMilliseconds(50);

    /// <summary>
    /// Internal generation / receive cadence. May be faster than <see cref="SnapshotPeriod"/>;
    /// excess samples coalesce (latest-wins) before publication.
    /// </summary>
    public TimeSpan GenerationPeriod { get; init; } = TimeSpan.FromMilliseconds(25);

    /// <summary>
    /// Values older than this window while the link claims live data are published as <c>Stale</c>.
    /// </summary>
    public TimeSpan FreshnessWindow { get; init; } = TimeSpan.FromMilliseconds(250);

    public TimeSpan StartingDelay { get; init; } = TimeSpan.Zero;

    public TimeSpan ConnectingDelay { get; init; } = TimeSpan.Zero;

    /// <summary>
    /// Fixed delay used by the manual <c>SimulateReconnectAsync</c> hook.
    /// Auto-reconnect uses <see cref="InitialBackoff"/> / <see cref="MaxBackoff"/> instead.
    /// </summary>
    public TimeSpan ReconnectDelay { get; init; } = TimeSpan.FromMilliseconds(10);

    /// <summary>Initial exponential backoff for WaitingForSimulator / Reconnecting (Fake defaults).</summary>
    public TimeSpan InitialBackoff { get; init; } = TimeSpan.FromMilliseconds(25);

    /// <summary>Exponential multiplier (&gt;= 1).</summary>
    public double BackoffMultiplier { get; init; } = 2.0;

    /// <summary>Upper bound for a single backoff delay.</summary>
    public TimeSpan MaxBackoff { get; init; } = TimeSpan.FromMilliseconds(500);

    /// <summary>
    /// Max failed auto-reconnect attempts in one Reconnecting episode before <c>Faulted</c>.
    /// WaitingForSimulator retries are unbounded (Launcher stays usable).
    /// </summary>
    public int MaxReconnectAttempts { get; init; } = 5;

    /// <summary>
    /// When true, link loss automatically runs the bounded reconnect policy.
    /// When false, tests drive recovery via <c>SimulateReconnectAsync</c>.
    /// </summary>
    public bool AutoReconnectOnLoss { get; init; } = true;

    /// <summary>
    /// When true, <c>WaitingForSimulator</c> polls with bounded backoff until the endpoint is available.
    /// </summary>
    public bool AutoWaitForSimulator { get; init; } = true;

    /// <summary>
    /// Idle poll period while Connected/Degraded (resilience supervisor heartbeat).
    /// </summary>
    public TimeSpan ResilienceIdlePeriod { get; init; } = TimeSpan.FromMilliseconds(20);

    /// <summary>
    /// When true, Start progresses through Connecting → Connected.
    /// When false, Start settles in WaitingForSimulator until a presence signal.
    /// </summary>
    public bool SimulatorAvailableOnStart { get; init; } = true;

    /// <summary>When false, generation/publication run only via explicit test hooks.</summary>
    public bool AutoPublishSnapshots { get; init; } = true;

    /// <summary>When false, generation does not run automatically (publication may still run).</summary>
    public bool AutoGenerateSamples { get; init; } = true;

    public double NominalPublishHz { get; init; } = 20;

    /// <summary>Generation sequence at/under which the fake aircraft remains on ground.</summary>
    public long AirborneAfterGeneration { get; init; } = 10;

    /// <summary>Bounded event mailbox capacity used by <see cref="AircraftStateCoordinator"/> fan-out.</summary>
    public int EventMailboxCapacity { get; init; } = 64;

    public string SessionTitle { get; init; } = "Fake MSFS session";

    public string AircraftTitle { get; init; } = "Fake C172";

    public string AtcId { get; init; } = "N12345";

    /// <summary>Injectable clock for freshness / cadence tests. Defaults to system time.</summary>
    public TimeProvider TimeProvider { get; init; } = TimeProvider.System;

    /// <summary>
    /// Validates bounds. Auto-publish periods must stay within 10–20 Hz;
    /// manual/test infinite periods are allowed when auto-publish is off.
    /// </summary>
    public void Validate()
    {
        if (FreshnessWindow <= TimeSpan.Zero)
        {
            throw new ArgumentOutOfRangeException(nameof(FreshnessWindow), "Freshness window must be positive.");
        }

        if (EventMailboxCapacity < 1)
        {
            throw new ArgumentOutOfRangeException(nameof(EventMailboxCapacity), "Event mailbox capacity must be >= 1.");
        }

        if (NominalPublishHz is < 10 or > 20)
        {
            throw new ArgumentOutOfRangeException(nameof(NominalPublishHz), "Nominal publish Hz must be within 10–20.");
        }

        if (AirborneAfterGeneration < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(AirborneAfterGeneration));
        }

        if (InitialBackoff < TimeSpan.Zero)
        {
            throw new ArgumentOutOfRangeException(nameof(InitialBackoff));
        }

        if (MaxBackoff < TimeSpan.Zero)
        {
            throw new ArgumentOutOfRangeException(nameof(MaxBackoff));
        }

        if (MaxBackoff < InitialBackoff)
        {
            throw new ArgumentOutOfRangeException(nameof(MaxBackoff), "MaxBackoff must be >= InitialBackoff.");
        }

        if (BackoffMultiplier < 1.0)
        {
            throw new ArgumentOutOfRangeException(nameof(BackoffMultiplier), "BackoffMultiplier must be >= 1.");
        }

        if (MaxReconnectAttempts < 1)
        {
            throw new ArgumentOutOfRangeException(nameof(MaxReconnectAttempts), "MaxReconnectAttempts must be >= 1.");
        }

        if (ResilienceIdlePeriod < TimeSpan.Zero)
        {
            throw new ArgumentOutOfRangeException(nameof(ResilienceIdlePeriod));
        }

        if (AutoPublishSnapshots)
        {
            if (SnapshotPeriod < MinSnapshotPeriod || SnapshotPeriod > MaxSnapshotPeriod)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(SnapshotPeriod),
                    $"Auto-publish SnapshotPeriod must be between {MinSnapshotPeriod.TotalMilliseconds} ms and {MaxSnapshotPeriod.TotalMilliseconds} ms (10–20 Hz).");
            }

            if (GenerationPeriod <= TimeSpan.Zero)
            {
                throw new ArgumentOutOfRangeException(nameof(GenerationPeriod), "Generation period must be positive when auto-publish is enabled.");
            }
        }

        ArgumentNullException.ThrowIfNull(TimeProvider);
        ArgumentException.ThrowIfNullOrWhiteSpace(SessionTitle);
        ArgumentException.ThrowIfNullOrWhiteSpace(AircraftTitle);
        ArgumentException.ThrowIfNullOrWhiteSpace(AtcId);
    }
}
