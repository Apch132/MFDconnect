namespace MFDConnect.Shared.Models.SimConnectCatalog;

/// <summary>
/// Collection cadence classes for catalogue-driven sampling (009.4).
/// Exact periods are defined by <see cref="SimVarCadenceSchedule"/>.
/// </summary>
public enum SimVarCollectionCadence
{
    /// <summary>High-rate flight dynamics / controls (~20 Hz).</summary>
    Realtime = 0,

    /// <summary>Fast instruments / engines (~10 Hz).</summary>
    Fast = 1,

    /// <summary>Normal systems (~2–5 Hz).</summary>
    Normal = 2,

    /// <summary>Slow environment / identity (~0.5–1 Hz).</summary>
    Slow = 3,

    /// <summary>Once when the SimConnect session becomes Connected.</summary>
    OnConnect = 4,

    /// <summary>Once when the loaded aircraft identity changes.</summary>
    OnAircraftChanged = 5,

    /// <summary>Explicit request only (diagnostics / rare pages).</summary>
    OnDemand = 6,
}

/// <summary>
/// Documented default periods for cadence classes. Adjustable if the live adapter
/// imposes a coarser shared sample loop; catalogue grouping remains authoritative.
/// </summary>
public static class SimVarCadenceSchedule
{
    public static readonly TimeSpan RealtimePeriod = TimeSpan.FromMilliseconds(50);   // 20 Hz
    public static readonly TimeSpan FastPeriod = TimeSpan.FromMilliseconds(100);       // 10 Hz
    public static readonly TimeSpan NormalPeriod = TimeSpan.FromMilliseconds(250);     // 4 Hz
    public static readonly TimeSpan SlowPeriod = TimeSpan.FromMilliseconds(1000);      // 1 Hz

    /// <summary>
    /// Multiplier over the cadence period before an Available observation becomes Stale (010.2C).
    /// Slow @ 1 Hz → ~3 s, not the global 250 ms snapshot freshness window.
    /// </summary>
    public const int StalePeriodMultiplier = 3;

    public static TimeSpan? PeriodOf(SimVarCollectionCadence cadence) =>
        cadence switch
        {
            SimVarCollectionCadence.Realtime => RealtimePeriod,
            SimVarCollectionCadence.Fast => FastPeriod,
            SimVarCollectionCadence.Normal => NormalPeriod,
            SimVarCollectionCadence.Slow => SlowPeriod,
            SimVarCollectionCadence.OnConnect => null,
            SimVarCollectionCadence.OnAircraftChanged => null,
            SimVarCollectionCadence.OnDemand => null,
            _ => null,
        };

    public static bool IsPeriodic(SimVarCollectionCadence cadence) =>
        PeriodOf(cadence) is not null;

    /// <summary>
    /// Cadence-aware stale threshold. One-shot cadences use a generous bound so they are
    /// not falsely marked Stale between rare refreshes.
    /// </summary>
    public static TimeSpan StaleThresholdOf(SimVarCollectionCadence cadence)
    {
        if (PeriodOf(cadence) is { } period)
        {
            return TimeSpan.FromTicks(period.Ticks * StalePeriodMultiplier);
        }

        // OnConnect / OnAircraftChanged / OnDemand — retain Available until reconnect or change.
        return TimeSpan.FromMinutes(30);
    }
}
