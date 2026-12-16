namespace MFDConnect.SimConnect;

/// <summary>Per-engine sample (1-based index in the parent list order). Enriched fields additive (016.7.1).</summary>
internal sealed record SimConnectEngineSample(
    double PowerNormalized,
    double ThrottleNormalized,
    double? Combustion,
    double N1Percent = double.NaN,
    double N2Percent = double.NaN,
    double Rpm = double.NaN,
    double EgtRankine = double.NaN,
    double IttRankine = double.NaN,
    double TorquePercent = double.NaN,
    double ManifoldPressureInHg = double.NaN,
    double MixtureNormalized = double.NaN,
    double OilPressurePsi = double.NaN,
    double OilTemperatureRankine = double.NaN,
    double PropRpm = double.NaN,
    double PropLeverNormalized = double.NaN,
    double? Afterburner = null,
    double ChtRankine = double.NaN,
    double FuelFlowPph = double.NaN,
    double ConditionDetent = double.NaN)
{
    public double Fire { get; init; } = double.NaN;
    public double EngineFailed { get; init; } = double.NaN;
    public double GeneralFailed { get; init; } = double.NaN;
    public double Starting { get; init; } = double.NaN;
    public double Igniting { get; init; } = double.NaN;
    public double OilQuantity { get; init; } = double.NaN;
    public double OilLeaked { get; init; } = double.NaN;
    public double FuelPressure { get; init; } = double.NaN;
    public double Vibration { get; init; } = double.NaN;
    public double TurbineVibration { get; init; } = double.NaN;
    public double BladeAngle { get; init; } = double.NaN;
    public double Feathered { get; init; } = double.NaN;
    public double ReverseEngaged { get; init; } = double.NaN;
    public double PrimaryNozzle { get; init; } = double.NaN;
    public double MagLeft { get; init; } = double.NaN;
    public double MagRight { get; init; } = double.NaN;
    public double Transmission16K { get; init; } = double.NaN;
    public double TurbineTemp16K { get; init; } = double.NaN;
    public double RotorTemperature { get; init; } = double.NaN;
    public double MainRotorSpeed { get; init; } = double.NaN;
    public double SecondRotorSpeed { get; init; } = double.NaN;
    public double ApuSpeed { get; init; } = double.NaN;
    public double OilWarning { get; init; } = double.NaN;
    public double MaxOilRankine { get; init; } = double.NaN;
    public double MaxEgtRankine { get; init; } = double.NaN;
    public string? Category { get; init; }
}
