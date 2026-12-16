using MFDConnect.Shared.Models.Telemetry;

namespace MFDConnect.Shared.Contracts;

/// <summary>
/// TEMPORARY (016.7.1A) — diagnostic access to the SimConnect catalogue ValueBag.
/// Implemented only by the live SimConnect telemetry provider. Remove after triage.
/// </summary>
public interface ITelemetryBagProbe
{
    /// <summary>Point-in-time probe; never invents bag keys.</summary>
    TelemetryBagProbeSnapshot CaptureBagProbe();

    /// <summary>
    /// Writes a timestamped dump under %LOCALAPPDATA%\MFDConnect\Diagnostics\.
    /// Returns the full path written, or null when unavailable.
    /// </summary>
    string? DumpTelemetryBag();
}
