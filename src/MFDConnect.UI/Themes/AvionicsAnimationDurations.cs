namespace MFDConnect.UI.Themes;

/// <summary>
/// Official base animation durations for MFD avionics (016.2).
/// Useful motion only — no decorative effects.
/// </summary>
public static class AvionicsAnimationDurations
{
    public static readonly TimeSpan ColorTransition = TimeSpan.FromMilliseconds(120);

    public static readonly TimeSpan GaugeVariation = TimeSpan.FromMilliseconds(180);

    public static readonly TimeSpan NeedleMotion = TimeSpan.FromMilliseconds(200);

    public static readonly TimeSpan AppearDisappear = TimeSpan.FromMilliseconds(100);

    public static readonly TimeSpan StateChange = TimeSpan.FromMilliseconds(150);

    public static readonly TimeSpan Fade = TimeSpan.FromMilliseconds(120);

    public static double ToMilliseconds(TimeSpan duration) => duration.TotalMilliseconds;
}
