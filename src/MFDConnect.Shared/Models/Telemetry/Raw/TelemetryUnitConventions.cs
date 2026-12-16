namespace MFDConnect.Shared.Models.Telemetry.Raw;

/// <summary>
/// Frozen internal unit and angle conventions for the raw → DTO kernel (006.4).
/// Sources may deliver other units; <see cref="RawTelemetryNormalizer"/> converts into these.
/// </summary>
internal static class TelemetryUnitConventions
{
    // Position / orientation
    public const string LatitudeUnit = "degrees";
    public const string LongitudeUnit = "degrees";
    public const string AltitudeUnit = "feet";
    public const string AngleUnit = "degrees";

    // Speeds
    public const string HorizontalSpeedUnit = "knots";
    public const string VerticalSpeedUnit = "feet_per_minute";

    // Environment
    public const string WindSpeedUnit = "knots";
    public const string TemperatureUnit = "celsius";
    public const string PressureUnit = "millibars";

    // Engines / controls (generic, normalized)
    public const string NormalizedUnit = "normalized_0_1";
    public const string SurfaceNormalizedUnit = "normalized_-1_1";

    // Reasonable validation bounds (exclusive of NaN / Infinity which are always Invalid)
    public const double MinLatitudeDegrees = -90.0;
    public const double MaxLatitudeDegrees = 90.0;
    public const double MinLongitudeDegrees = -180.0;
    public const double MaxLongitudeDegrees = 180.0;
    public const double MinAltitudeFeet = -2000.0;
    public const double MaxAltitudeFeet = 100_000.0;
    public const double MinPitchDegrees = -90.0;
    public const double MaxPitchDegrees = 90.0;
    public const double MinBankDegrees = -180.0;
    public const double MaxBankDegrees = 180.0;
    public const double MinHeadingDegrees = 0.0;
    public const double MaxHeadingDegreesExclusive = 360.0;
    public const double MinHorizontalSpeedKnots = 0.0;
    public const double MaxHorizontalSpeedKnots = 1000.0;
    public const double MinVerticalSpeedFpm = -30_000.0;
    public const double MaxVerticalSpeedFpm = 30_000.0;
    public const double MinWindKnots = 0.0;
    public const double MaxWindKnots = 300.0;
    public const double MinTemperatureCelsius = -100.0;
    public const double MaxTemperatureCelsius = 100.0;
    public const double MinPressureMillibars = 800.0;
    public const double MaxPressureMillibars = 1100.0;
    public const int MinEngineCount = 0;
    public const int MaxEngineCount = 8;
    public const double MinNormalized = 0.0;
    public const double MaxNormalized = 1.0;
    public const double MinSurfaceNormalized = -1.0;
    public const double MaxSurfaceNormalized = 1.0;
    public const double MinDistanceNm = 0.0;
    public const double MaxDistanceNm = 20_000.0;
    public const double MinVisibilityMeters = 0.0;
    public const double MaxVisibilityMeters = 100_000.0;
    public const double MinPrecipRate = 0.0;
    public const double MaxPrecipRate = 500.0;
    public const double MinPrecipState = 0.0;
    public const double MaxPrecipState = 255.0;
    public const double MinStructuralIcePercent = 0.0;
    public const double MaxStructuralIcePercent = 100.0;
    // Wind XYZ may be signed body/world components.
    public const double MinWindComponentKnots = -300.0;
    public const double MaxWindComponentKnots = 300.0;

    /// <summary>Normalizes heading into [0, 360).</summary>
    public static double NormalizeHeadingDegrees(double headingDegrees)
    {
        var h = headingDegrees % 360.0;
        if (h < 0)
        {
            h += 360.0;
        }

        return h;
    }
}
