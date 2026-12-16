using MFDConnect.Shared.Models.Layout;
using MFDConnect.Shared.Models.LayoutBuilder;

namespace MFDConnect.Shared.Contracts;

/// <summary>
/// Projects <see cref="MfdLayoutDefinition"/> into bindable UI rows.
/// No persistence · no Keymap mutation · no business rules beyond visual state.
/// </summary>
public interface IMfdLayoutBuilderProjectionService
{
    IReadOnlyList<MfdLayoutPhysicalInputItem> ProjectPhysicalInputs(
        MfdLayoutDefinition definition,
        MfdLayoutBuilderSelectionState selection,
        MfdLayoutCaptureSessionState? captureSession,
        IReadOnlySet<string>? conflictPhysicalInputIds = null);

    IReadOnlyList<MfdLayoutPageChoiceItem> ProjectPageChoices(
        MfdLayoutPageCatalog catalog,
        MfdLayoutDefinition definition,
        MfdLayoutBuilderSelectionState selection);

    IReadOnlyList<MfdLayoutFunctionChoiceItem> ProjectFunctionChoices(
        IReadOnlyList<MfdLayoutFunctionCatalogEntry> allowedFunctions,
        MfdLayoutDefinition definition,
        MfdLayoutBuilderSelectionState selection);

    IReadOnlyList<MfdDropSlotItem> ProjectDropSlots(
        MfdLayoutDefinition definition,
        MfdLayoutBuilderSelectionState selection,
        MfdLayoutCaptureSessionState? captureSession,
        MfdLayoutBuilderWorkMode workMode,
        IReadOnlyList<MFDConnect.Shared.Models.Mfd.MfdContextualPageAction>? mapMenu = null);

    IReadOnlyList<MfdSpecialControlItem> ProjectSpecialControls();
}
