namespace MFDConnect.UI.Controls.Indicators;

/// <summary>
/// Discrete flag presentation state. Injected by ViewModels — no domain logic.
/// </summary>
public enum FlagState
{
    Off = 0,
    On = 1,
    Armed = 2,
    Latched = 3,
    Unavailable = 4,
}
