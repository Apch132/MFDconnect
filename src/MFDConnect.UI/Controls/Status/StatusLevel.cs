namespace MFDConnect.UI.Controls.Status;

/// <summary>
/// Doctrine semantic status levels (UI_DOCTRINE §6.3). Presentation only.
/// </summary>
public enum StatusLevel
{
    Normal = 0,
    Information = 1,
    Caution = 2,
    Warning = 3,
    Failed = 4,
    Unavailable = 5,
    NotImplemented = 6,
}
