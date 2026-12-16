using MFDConnect.Shared.Models.Keymap;
using MFDConnect.Shared.Models.Layout;
using MFDConnect.Shared.Models.LayoutBuilder;

namespace MFDConnect.Shared.Contracts;

/// <summary>
/// Selection state for the MFD Layout Builder (UI only — no layout mutations).
/// </summary>
public interface IMfdLayoutBuilderSelectionService
{
    MfdLayoutBuilderSelectionState Current { get; }

    event EventHandler? SelectionChanged;

    void SelectPhysicalInput(PhysicalInputId? physicalInputId);

    void SelectPage(string? pageId);

    void SelectFunction(string? functionId, string? subPageId = null);

    void SetPendingAssignmentKind(MfdLayoutAssignmentKind? kind);

    void Clear();
}
