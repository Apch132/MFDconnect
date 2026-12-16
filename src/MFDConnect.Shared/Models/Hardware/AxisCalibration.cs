namespace MFDConnect.Shared.Models.Hardware;

/// <summary>Axis calibration / transform parameters (Core-owned math).</summary>
public sealed record AxisCalibration(
    double? RawMinimum,
    double? RawMaximum,
    double DeadZone,
    bool Invert,
    AxisNormalizedRange Range)
{
    public static AxisCalibration Default { get; } = new(
        RawMinimum: null,
        RawMaximum: null,
        DeadZone: 0.0,
        Invert: false,
        Range: AxisNormalizedRange.ZeroToOne);
}
