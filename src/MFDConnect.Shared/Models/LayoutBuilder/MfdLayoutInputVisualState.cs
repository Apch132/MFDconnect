namespace MFDConnect.Shared.Models.LayoutBuilder;

/// <summary>
/// Visual state of a physical input on the virtual MFD (UI projection only).
/// </summary>
public enum MfdLayoutInputVisualState
{
    Free = 0,
    Assigned = 1,
    Selected = 2,
    Conflict = 3,
    Listening = 4,
}
