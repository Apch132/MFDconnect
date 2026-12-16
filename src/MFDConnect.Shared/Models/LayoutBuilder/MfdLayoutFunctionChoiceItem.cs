namespace MFDConnect.Shared.Models.LayoutBuilder;

/// <summary>
/// Bindable function choice for option distribution (page-filtered only).
/// </summary>
public sealed record MfdLayoutFunctionChoiceItem(
    string FunctionId,
    string DisplayName,
    string? SubPageId,
    bool IsEnabled,
    bool IsSelected,
    bool IsAlreadyAssigned);
