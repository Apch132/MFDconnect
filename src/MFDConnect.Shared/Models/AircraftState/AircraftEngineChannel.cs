using MFDConnect.Shared.Models.Telemetry;

namespace MFDConnect.Shared.Models.AircraftState;

/// <summary>
/// Per-engine enriched telemetry cells (016.7.1). All fields optional/honest —
/// never invent zeros. Additive to the generic power slice.
/// </summary>
public sealed record AircraftEngineChannel(
    TelemetryValue<double> N1Percent = default,
    TelemetryValue<double> N2Percent = default,
    TelemetryValue<double> Rpm = default,
    TelemetryValue<double> EgtRankine = default,
    TelemetryValue<double> IttRankine = default,
    TelemetryValue<double> TorquePercent = default,
    TelemetryValue<double> ManifoldPressureInHg = default,
    TelemetryValue<double> MixtureNormalized = default,
    TelemetryValue<double> OilPressurePsi = default,
    TelemetryValue<double> OilTemperatureRankine = default,
    TelemetryValue<double> PropRpm = default,
    TelemetryValue<double> PropLeverNormalized = default,
    TelemetryValue<bool> Afterburner = default,
    TelemetryValue<double> ChtRankine = default,
    TelemetryValue<double> FuelFlowPph = default,
    TelemetryValue<double> ConditionDetent = default)
{
    public TelemetryValue<bool> Fire { get; init; }
    public TelemetryValue<bool> EngineFailed { get; init; }
    public TelemetryValue<bool> GeneralFailed { get; init; }
    public TelemetryValue<bool> Starting { get; init; }
    public TelemetryValue<bool> Igniting { get; init; }
    public TelemetryValue<double> OilQuantity { get; init; }
    public TelemetryValue<double> OilLeaked { get; init; }
    public TelemetryValue<double> FuelPressure { get; init; }
    public TelemetryValue<double> Vibration { get; init; }
    public TelemetryValue<double> TurbineVibration { get; init; }
    public TelemetryValue<double> BladeAngle { get; init; }
    public TelemetryValue<bool> Feathered { get; init; }
    public TelemetryValue<bool> ReverseEngaged { get; init; }
    public TelemetryValue<double> PrimaryNozzle { get; init; }
    public TelemetryValue<bool> MagLeft { get; init; }
    public TelemetryValue<bool> MagRight { get; init; }
    public TelemetryValue<double> Transmission16K { get; init; }
    public TelemetryValue<double> TurbineTemp16K { get; init; }
    public TelemetryValue<double> RotorTemperature { get; init; }
    public TelemetryValue<double> MainRotorSpeed { get; init; }
    public TelemetryValue<double> SecondRotorSpeed { get; init; }
    public TelemetryValue<double> ApuSpeed { get; init; }
    public TelemetryValue<bool> OilWarning { get; init; }
    public TelemetryValue<double> MaxOilRankine { get; init; }
    public TelemetryValue<double> MaxEgtRankine { get; init; }
    public TelemetryValue<string> Category { get; init; }
    public static AircraftEngineChannel Empty { get; } = new();
}
