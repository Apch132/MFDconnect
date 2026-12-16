namespace MFDConnect.Shared.Presentation.Hud;

/// <summary>
/// Display-geometry scales for HUD symbology (content zone), not aircraft-specific envelopes.
/// The same metrics apply to GA, airliner, and fighter — only available SimConnect cells drive visibility.
/// </summary>
public static class HudSymbologyMetrics
{
    /// <summary>Pitch ladder pixels per degree at reference content height.</summary>
    public const double PitchPixelsPerDegree = 7.5;

    /// <summary>Visible pitch ladder half-range (degrees).</summary>
    public const double PitchLadderHalfRangeDegrees = 20;

    /// <summary>Heading tape pixels per degree.</summary>
    public const double HeadingPixelsPerDegree = 4.0;

    /// <summary>IAS tape pixels per knot.</summary>
    public const double IasPixelsPerKnot = 2.4;

    /// <summary>Altitude tape pixels per foot.</summary>
    public const double AltPixelsPerFoot = 0.12;

    /// <summary>VS tape pixels per 100 fpm.</summary>
    public const double VsPixelsPerHundredFpm = 3.5;

    /// <summary>VS display half-range (fpm).</summary>
    public const double VsHalfRangeFpm = 2000;

    public const double IasTickIntervalKnots = 10;

    public const double AltTickIntervalFeet = 100;

    public const double HeadingTickIntervalDegrees = 10;

    public const double PitchTickIntervalDegrees = 5;
}
