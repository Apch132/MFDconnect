namespace MFDConnect.UI.Controls.Gauges;

/// <summary>
/// Presentation zone for gauges. Injected thresholds decide the zone — no domain rules.
/// </summary>
public enum GaugeZone
{
    Normal = 0,
    Caution = 1,
    Warning = 2,
}
