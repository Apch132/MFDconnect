namespace MFDConnect.Shared.Models.SimConnectCatalog;

/// <summary>
/// Explicit availability for an optional / catalogued SimVar observation.
/// Distinct from transport <c>TelemetryValueQuality</c> — used by catalogue diagnostics
/// and multi-cadence collection so missing data never looks like a live zero.
/// </summary>
public enum SimVarAvailabilityStatus
{
    NeverReceived = 0,
    Available = 1,
    Unsupported = 2,
    TimedOut = 3,
    Faulted = 4,
    Stale = 5,
}
