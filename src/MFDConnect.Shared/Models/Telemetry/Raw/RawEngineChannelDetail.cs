namespace MFDConnect.Shared.Models.Telemetry.Raw;

/// <summary>Per-engine enriched raw cells (016.7.1). All optional — Absent when unknown.</summary>
internal sealed record RawEngineChannelDetail(
    RawTelemetryValue<double> N1Percent,
    RawTelemetryValue<double> N2Percent,
    RawTelemetryValue<double> Rpm,
    RawTelemetryValue<double> EgtRankine,
    RawTelemetryValue<double> IttRankine,
    RawTelemetryValue<double> TorquePercent,
    RawTelemetryValue<double> ManifoldPressureInHg,
    RawTelemetryValue<double> MixtureNormalized,
    RawTelemetryValue<double> OilPressurePsi,
    RawTelemetryValue<double> OilTemperatureRankine,
    RawTelemetryValue<double> PropRpm,
    RawTelemetryValue<double> PropLeverNormalized,
    RawTelemetryValue<bool> Afterburner,
    RawTelemetryValue<double> ChtRankine,
    RawTelemetryValue<double> FuelFlowPph)
{
    public RawTelemetryValue<double> ConditionDetent { get; init; } = RawTelemetryValue<double>.Absent();
    public RawTelemetryValue<bool> Fire { get; init; } = RawTelemetryValue<bool>.Absent();
    public RawTelemetryValue<bool> EngineFailed { get; init; } = RawTelemetryValue<bool>.Absent();
    public RawTelemetryValue<bool> GeneralFailed { get; init; } = RawTelemetryValue<bool>.Absent();
    public RawTelemetryValue<bool> Starting { get; init; } = RawTelemetryValue<bool>.Absent();
    public RawTelemetryValue<bool> Igniting { get; init; } = RawTelemetryValue<bool>.Absent();
    public RawTelemetryValue<double> OilQuantity { get; init; } = RawTelemetryValue<double>.Absent();
    public RawTelemetryValue<double> OilLeaked { get; init; } = RawTelemetryValue<double>.Absent();
    public RawTelemetryValue<double> FuelPressure { get; init; } = RawTelemetryValue<double>.Absent();
    public RawTelemetryValue<double> Vibration { get; init; } = RawTelemetryValue<double>.Absent();
    public RawTelemetryValue<double> TurbineVibration { get; init; } = RawTelemetryValue<double>.Absent();
    public RawTelemetryValue<double> BladeAngle { get; init; } = RawTelemetryValue<double>.Absent();
    public RawTelemetryValue<bool> Feathered { get; init; } = RawTelemetryValue<bool>.Absent();
    public RawTelemetryValue<bool> ReverseEngaged { get; init; } = RawTelemetryValue<bool>.Absent();
    public RawTelemetryValue<double> PrimaryNozzle { get; init; } = RawTelemetryValue<double>.Absent();
    public RawTelemetryValue<bool> MagLeft { get; init; } = RawTelemetryValue<bool>.Absent();
    public RawTelemetryValue<bool> MagRight { get; init; } = RawTelemetryValue<bool>.Absent();
    public RawTelemetryValue<double> Transmission16K { get; init; } = RawTelemetryValue<double>.Absent();
    public RawTelemetryValue<double> TurbineTemp16K { get; init; } = RawTelemetryValue<double>.Absent();
    public RawTelemetryValue<double> RotorTemperature { get; init; } = RawTelemetryValue<double>.Absent();
    public RawTelemetryValue<double> MainRotorSpeed { get; init; } = RawTelemetryValue<double>.Absent();
    public RawTelemetryValue<double> SecondRotorSpeed { get; init; } = RawTelemetryValue<double>.Absent();
    public RawTelemetryValue<double> ApuSpeed { get; init; } = RawTelemetryValue<double>.Absent();
    public RawTelemetryValue<bool> OilWarning { get; init; } = RawTelemetryValue<bool>.Absent();
    public RawTelemetryValue<double> MaxOilRankine { get; init; } = RawTelemetryValue<double>.Absent();
    public RawTelemetryValue<double> MaxEgtRankine { get; init; } = RawTelemetryValue<double>.Absent();
    public RawTelemetryValue<string> Category { get; init; }
    public static RawEngineChannelDetail Absent { get; } = new(
        RawTelemetryValue<double>.Absent(),
        RawTelemetryValue<double>.Absent(),
        RawTelemetryValue<double>.Absent(),
        RawTelemetryValue<double>.Absent(),
        RawTelemetryValue<double>.Absent(),
        RawTelemetryValue<double>.Absent(),
        RawTelemetryValue<double>.Absent(),
        RawTelemetryValue<double>.Absent(),
        RawTelemetryValue<double>.Absent(),
        RawTelemetryValue<double>.Absent(),
        RawTelemetryValue<double>.Absent(),
        RawTelemetryValue<double>.Absent(),
        RawTelemetryValue<bool>.Absent(),
        RawTelemetryValue<double>.Absent(),
        RawTelemetryValue<double>.Absent());
}
