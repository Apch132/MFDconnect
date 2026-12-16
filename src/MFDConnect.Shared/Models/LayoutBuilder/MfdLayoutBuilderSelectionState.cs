using MFDConnect.Shared.Models.Keymap;
using MFDConnect.Shared.Models.Layout;

namespace MFDConnect.Shared.Models.LayoutBuilder;

/// <summary>
/// Immutable selection snapshot for the MFD Layout Builder (014.0).
/// No business logic — UI state only.
/// </summary>
public sealed record MfdLayoutBuilderSelectionState(
    PhysicalInputId? SelectedPhysicalInputId = null,
    string? SelectedPageId = null,
    string? SelectedFunctionId = null,
    string? SelectedSubPageId = null,
    MfdLayoutAssignmentKind? PendingAssignmentKind = null)
{
    public bool HasPhysicalSelection => SelectedPhysicalInputId is not null;

    public bool HasPageSelection => !string.IsNullOrWhiteSpace(SelectedPageId);

    public bool HasFunctionSelection => !string.IsNullOrWhiteSpace(SelectedFunctionId);

    public static MfdLayoutBuilderSelectionState Empty { get; } = new();
}
