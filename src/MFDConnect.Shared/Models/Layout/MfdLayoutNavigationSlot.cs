using MFDConnect.Shared.Models.Keymap;

namespace MFDConnect.Shared.Models.Layout;

/// <summary>
/// Global navigation assignment (HOME / BACK) on a physical input.
/// </summary>
public sealed record MfdLayoutNavigationSlot(
    MfdLayoutSlotId Id,
    PhysicalInputId PhysicalInputId,
    string FunctionId,
    bool IsEnabled = true,
    int Priority = 0)
{
    public MfdLayoutAssignmentKind Kind => MfdLayoutAssignmentKind.Navigation;
}
