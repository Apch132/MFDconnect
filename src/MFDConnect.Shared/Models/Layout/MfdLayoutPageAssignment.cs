using MFDConnect.Shared.Models.Keymap;

namespace MFDConnect.Shared.Models.Layout;

/// <summary>
/// Level-1 assignment: one main page on one physical input.
/// Projects to a Global Keymap binding with the page's open FunctionId.
/// </summary>
public sealed record MfdLayoutPageAssignment(
    MfdLayoutSlotId Id,
    PhysicalInputId PhysicalInputId,
    string PageId,
    string PageFunctionId,
    bool IsEnabled = true,
    int Priority = 0)
{
    public MfdLayoutAssignmentKind Kind => MfdLayoutAssignmentKind.Page;
}
