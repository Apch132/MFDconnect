namespace MFDConnect.Shared.Presentation.Hud;

/// <summary>
/// Pilot-view attitude projection from raw SimConnect signs (016.3B).
/// MSFS raw convention (no normalisation upstream):
///   PLANE PITCH DEGREES  &gt; 0  =&gt; nose DOWN;
///   PLANE BANK  DEGREES  &gt; 0  =&gt; left wing DOWN (roll left).
/// Screen: +Y downward; WinUI RotateTransform + = clockwise.
/// Only the horizon (and its solidary pitch ladder) moves — the aircraft symbol stays fixed.
/// </summary>
public static class HudAttitudeConventions
{
    /// <summary>
    /// Horizon vertical offset in screen pixels from center, applied to the attitude layer.
    /// Nose up (raw pitch &lt; 0) moves the horizon DOWN (+Y); nose down (raw pitch &gt; 0) moves it UP (−Y).
    /// </summary>
    public static double HorizonOffsetY(double rawPitchDegrees, double pixelsPerDegree) =>
        -rawPitchDegrees * pixelsPerDegree;

    /// <summary>
    /// Attitude-layer rotation angle for WinUI (degrees, clockwise positive).
    /// Right roll (raw bank &lt; 0) rotates the visual horizon counter-clockwise (− angle, tilts left);
    /// left roll (raw bank &gt; 0) rotates it clockwise (+ angle, tilts right).
    /// </summary>
    public static double AttitudeRotateDegrees(double rawBankDegrees) => rawBankDegrees;

    /// <summary>Shortest signed rotation from one bank angle to another, in degrees.</summary>
    public static double ShortestBankDeltaDegrees(double from, double to) =>
        Math.IEEERemainder(to - from, 360d);

    /// <summary>
    /// Pitch-ladder mark Y relative to the horizon line, expressed in pilot degrees (up positive).
    /// Positive climb marks sit above the horizon (−Y on screen); dive marks sit below (+Y).
    /// </summary>
    public static double PitchLadderMarkOffsetY(double pilotMarkDegrees, double pixelsPerDegree) =>
        -pilotMarkDegrees * pixelsPerDegree;

    /// <summary>
    /// Approximate air-relative marker offset from the fixed aircraft boresight.
    /// Positive angle of attack places velocity below the nose (+Y). No pitch or bank
    /// rotation is applied: incidence is aircraft-relative, not horizon-relative.
    /// Sideslip and wind-relative versus ground-relative trajectory are not modelled.
    /// </summary>
    public static double FlightPathOffsetY(double angleOfAttackDegrees, double pixelsPerDegree) =>
        angleOfAttackDegrees * pixelsPerDegree;
}
