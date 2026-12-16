using MFDConnect.Shared.Models.Keymap;
using MFDConnect.Shared.Models.Layout;

namespace MFDConnect.Shared.Models.LayoutBuilder;

/// <summary>
/// One interactive drop slot on the virtual MFD screen edge (aligned to a physical OSB).
/// </summary>
public sealed record MfdDropSlotItem(
    int HidIndex,
    PhysicalInputId PhysicalInputId,
    PhysicalInputKind Kind,
    int BezelIndex,
    string EdgeLabel,
    MfdLayoutInputVisualState VisualState,
    MfdLayoutAssignmentKind? AssignmentKind,
    string? AssignedPageId,
    string? AssignedFunctionId,
    string? AssignedLabel,
    bool IsConflict,
    bool IsDropTarget);
