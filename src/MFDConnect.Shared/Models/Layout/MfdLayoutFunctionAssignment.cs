using MFDConnect.Shared.Models.Keymap;

namespace MFDConnect.Shared.Models.Layout;

/// <summary>
/// Level-2 assignment: a page-scoped function on a physical input.
/// Projects to a contextual Keymap binding (PageId / optional SubPageId).
/// </summary>
public sealed record MfdLayoutFunctionAssignment(
    MfdLayoutSlotId Id,
    PhysicalInputId PhysicalInputId,
    string PageId,
    string FunctionId,
    string? SubPageId = null,
    bool IsEnabled = true,
    int Priority = 0)
{
    public MfdLayoutAssignmentKind Kind => MfdLayoutAssignmentKind.Function;

    public KeymapBindingContext ToBindingContext() =>
        new(PageId, SubPageId);
}
