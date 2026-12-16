namespace MFDConnect.UI.Controls.Avionics;

/// <summary>
/// Common visual states for MFD avionics components (016.2).
/// Each state maps to official avionics tokens — never decorative color.
/// </summary>
public enum AvionicsVisualState
{
    Normal = 0,
    Active = 1,
    Selected = 2,
    Focus = 3,
    Disabled = 4,
    Unavailable = 5,
    Caution = 6,
    Warning = 7,
    Fault = 8,
    Offline = 9,
}
