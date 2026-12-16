namespace MFDConnect.Shared.Models.Configuration;

/// <summary>
/// Persistable D1 viewport calibration. Defaults to doctrine nominal geometry.
/// Safe inset remains a development hypothesis — not irreversible.
/// </summary>
public sealed record D1CalibrationConfiguration(
    int OffsetX,
    int OffsetY,
    int Width,
    int Height,
    int? SafeInset,
    CalibrationState State)
{
    public static D1CalibrationConfiguration Nominal { get; } = new(
        OffsetX: 0,
        OffsetY: D1Geometry.VisibleOffsetY,
        Width: D1Geometry.VisibleWidth,
        Height: D1Geometry.VisibleHeight,
        SafeInset: D1Geometry.SafeInsetX,
        State: CalibrationState.Nominal);

    public bool MatchesNominalGeometry =>
        OffsetX == 0
        && OffsetY == D1Geometry.VisibleOffsetY
        && Width == D1Geometry.VisibleWidth
        && Height == D1Geometry.VisibleHeight;
}
