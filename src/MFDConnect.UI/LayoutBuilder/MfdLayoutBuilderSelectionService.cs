using MFDConnect.Shared.Contracts;
using MFDConnect.Shared.Models.Keymap;
using MFDConnect.Shared.Models.Layout;
using MFDConnect.Shared.Models.LayoutBuilder;

namespace MFDConnect.UI.LayoutBuilder;

/// <summary>Layout Builder selection state holder (014.0 — UI only).</summary>
public sealed class MfdLayoutBuilderSelectionService : IMfdLayoutBuilderSelectionService
{
    public MfdLayoutBuilderSelectionState Current { get; private set; } = MfdLayoutBuilderSelectionState.Empty;

    public event EventHandler? SelectionChanged;

    public void SelectPhysicalInput(PhysicalInputId? physicalInputId)
    {
        if (Equals(Current.SelectedPhysicalInputId, physicalInputId))
        {
            return;
        }

        Current = Current with { SelectedPhysicalInputId = physicalInputId };
        RaiseChanged();
    }

    public void SelectPage(string? pageId)
    {
        var normalized = string.IsNullOrWhiteSpace(pageId) ? null : pageId.Trim();
        if (string.Equals(Current.SelectedPageId, normalized, StringComparison.OrdinalIgnoreCase)
            && Current.SelectedFunctionId is null
            && Current.SelectedSubPageId is null)
        {
            return;
        }

        // Changing page clears function selection (options are page-scoped).
        Current = Current with
        {
            SelectedPageId = normalized,
            SelectedFunctionId = null,
            SelectedSubPageId = null,
        };
        RaiseChanged();
    }

    public void SelectFunction(string? functionId, string? subPageId = null)
    {
        var normalizedFunction = string.IsNullOrWhiteSpace(functionId) ? null : functionId.Trim();
        var normalizedSub = string.IsNullOrWhiteSpace(subPageId) ? null : subPageId.Trim();
        if (string.Equals(Current.SelectedFunctionId, normalizedFunction, StringComparison.OrdinalIgnoreCase)
            && string.Equals(Current.SelectedSubPageId, normalizedSub, StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        Current = Current with
        {
            SelectedFunctionId = normalizedFunction,
            SelectedSubPageId = normalizedSub,
        };
        RaiseChanged();
    }

    public void SetPendingAssignmentKind(MfdLayoutAssignmentKind? kind)
    {
        if (Current.PendingAssignmentKind == kind)
        {
            return;
        }

        Current = Current with { PendingAssignmentKind = kind };
        RaiseChanged();
    }

    public void Clear()
    {
        if (Current == MfdLayoutBuilderSelectionState.Empty)
        {
            return;
        }

        Current = MfdLayoutBuilderSelectionState.Empty;
        RaiseChanged();
    }

    private void RaiseChanged() => SelectionChanged?.Invoke(this, EventArgs.Empty);
}
