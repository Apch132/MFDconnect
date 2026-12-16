using MFDConnect.Shared.Models.Telemetry;

namespace MFDConnect.Shared.Models.AircraftState;

/// <summary>
/// APU facet — never counted as a propulsive engine (016.7.1).
/// Present only when real APU signals exist.
/// </summary>
public sealed record AircraftApuState(
    TelemetryValue<bool> GeneratorSwitch = default,
    TelemetryValue<bool> GeneratorActive = default)
{
    public bool HasAnySignal =>
        GeneratorSwitch.HasValue || GeneratorActive.HasValue;
}
