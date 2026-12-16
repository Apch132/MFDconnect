namespace MFDConnect.Shared.Models.LayoutBuilder;

/// <summary>
/// Bindable main-page choice for page distribution (catalogue-driven).
/// </summary>
public sealed record MfdLayoutPageChoiceItem(
    string PageId,
    string DisplayName,
    string ShortLabel,
    string PageFunctionId,
    bool IsAssignableAsMainPage,
    bool IsSelected,
    bool IsAlreadyAssigned);
