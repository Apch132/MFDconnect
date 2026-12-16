using MFDConnect.Shared.Models.Keymap;
using MFDConnect.Shared.Models.Layout;

namespace MFDConnect.Shared.Models.LayoutBuilder;

/// <summary>
/// Bindable projection of one physical input on the virtual MFD.
/// Derived from <see cref="MfdLayoutDefinition"/> — never from Keymap Runtime.
/// </summary>
public sealed record MfdLayoutPhysicalInputItem(
    PhysicalInputId Id,
    PhysicalInputKind Kind,
    string DisplayName,
    int? BezelIndex,
    MfdLayoutInputVisualState VisualState,
    MfdLayoutAssignmentKind? AssignmentKind,
    string? AssignedPageId,
    string? AssignedFunctionId,
    string? AssignedLabel,
    bool IsConflict);
