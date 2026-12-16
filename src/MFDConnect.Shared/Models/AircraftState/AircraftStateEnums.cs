namespace MFDConnect.Shared.Models.AircraftState;

/// <summary>
/// Session-level honesty for whether usable aircraft domain data is available.
/// Aggregate only — does not overwrite per-field <c>TelemetryValue</c> quality.
/// </summary>
public enum AircraftStateAvailability
{
    /// <summary>Never projected (no domain snapshot yet).</summary>
    None = 0,

    /// <summary>At least one facet usable; others missing, stale, or unavailable.</summary>
    Partial = 1,

    /// <summary>Core situational-awareness facets usable.</summary>
    Ready = 2,

    /// <summary>Connection/session cannot provide usable aircraft data now.</summary>
    Unavailable = 3,
}

/// <summary>
/// Coarse UI doctrine signal derived from connection + field freshness.
/// Exact mapping is Core policy (007.2+); semantics are frozen here.
/// </summary>
public enum AircraftDegradationLevel
{
    /// <summary>Connected with current data within freshness.</summary>
    None = 0,

    /// <summary>
    /// Stale fields or waiting/degraded transport while last state is retained honestly.
    /// </summary>
    Soft = 1,

    /// <summary>
    /// Faulted / stopped / no usable projection — UI must show unavailable doctrine.
    /// </summary>
    Hard = 2,
}
