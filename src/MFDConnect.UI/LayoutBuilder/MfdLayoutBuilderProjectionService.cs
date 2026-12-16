using MFDConnect.Core.Navigation;
using MFDConnect.Core.Keymap;
using MFDConnect.Core.Layout;
using MFDConnect.Shared.Models.Mfd;
using MFDConnect.Shared.Contracts;
using MFDConnect.Shared.Models.Keymap;
using MFDConnect.Shared.Models.Layout;
using MFDConnect.Shared.Models.LayoutBuilder;

namespace MFDConnect.UI.LayoutBuilder;

/// <summary>
/// Pure UI projection from <see cref="MfdLayoutDefinition"/> (014.x).
/// Does not call Core layout mutations or Keymap Runtime.
/// </summary>
public sealed class MfdLayoutBuilderProjectionService : IMfdLayoutBuilderProjectionService
{
    private readonly IBuilderRuntimeCatalog _builder;

    public MfdLayoutBuilderProjectionService(IBuilderRuntimeCatalog builder) => _builder = builder;

    public IReadOnlyList<MfdLayoutPhysicalInputItem> ProjectPhysicalInputs(
        MfdLayoutDefinition definition,
        MfdLayoutBuilderSelectionState selection,
        MfdLayoutCaptureSessionState? captureSession,
        IReadOnlySet<string>? conflictPhysicalInputIds = null)
    {
        ArgumentNullException.ThrowIfNull(definition);
        ArgumentNullException.ThrowIfNull(selection);

        var conflicts = conflictPhysicalInputIds ?? new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var pageByInput = definition.PageAssignments
            .ToDictionary(a => a.PhysicalInputId, a => a, EqualityComparer<PhysicalInputId>.Default);
        var functionByInput = definition.FunctionAssignments
            .Where(a => a.IsEnabled && a.ToBindingContext().Matches(selection.SelectedPageId, selection.SelectedSubPageId))
            .OrderByDescending(a => !string.IsNullOrWhiteSpace(a.SubPageId))
            .ThenByDescending(a => a.Priority)
            .GroupBy(a => a.PhysicalInputId)
            .ToDictionary(g => g.Key, g => g.ToArray(), EqualityComparer<PhysicalInputId>.Default);
        var navByInput = definition.NavigationSlots
            .ToDictionary(a => a.PhysicalInputId, a => a, EqualityComparer<PhysicalInputId>.Default);

        var items = new List<MfdLayoutPhysicalInputItem>(definition.PhysicalInputs.Count);
        foreach (var input in definition.PhysicalInputs)
        {
            navByInput.TryGetValue(input.Id, out var nav);
            pageByInput.TryGetValue(input.Id, out var page);
            functionByInput.TryGetValue(input.Id, out var functions);
            var primaryFunction = functions?.FirstOrDefault();
            var multiFunction = functions is { Length: > 1 }
                && functions[0].ToBindingContext().StableKey == functions[1].ToBindingContext().StableKey
                && functions[0].Priority == functions[1].Priority;

            MfdLayoutAssignmentKind? kind = null;
            string? pageId = null;
            string? functionId = null;
            string? label = null;
            var assigned = false;

            if (nav is not null)
            {
                kind = MfdLayoutAssignmentKind.Navigation;
                functionId = nav.FunctionId;
                label = nav.FunctionId;
                assigned = true;
            }

            if (page is not null)
            {
                kind = MfdLayoutAssignmentKind.Page;
                pageId = page.PageId;
                functionId = page.PageFunctionId;
                label = page.PageId;
                assigned = true;
            }

            if (primaryFunction is not null)
            {
                kind = MfdLayoutAssignmentKind.Function;
                pageId = primaryFunction.PageId;
                functionId = primaryFunction.FunctionId;
                label = primaryFunction.FunctionId;
                assigned = true;
            }

            var isConflict = conflicts.Contains(input.Id.Value) || multiFunction;

            var visual = ResolveVisualState(
                input.Id,
                assigned,
                isConflict,
                selection,
                captureSession);

            items.Add(new MfdLayoutPhysicalInputItem(
                input.Id,
                input.Kind,
                input.DisplayName,
                input.BezelIndex,
                visual,
                kind,
                pageId,
                functionId,
                label,
                isConflict));
        }

        return items;
    }

    public IReadOnlyList<MfdLayoutPageChoiceItem> ProjectPageChoices(
        MfdLayoutPageCatalog catalog,
        MfdLayoutDefinition definition,
        MfdLayoutBuilderSelectionState selection)
    {
        ArgumentNullException.ThrowIfNull(catalog);
        ArgumentNullException.ThrowIfNull(definition);
        ArgumentNullException.ThrowIfNull(selection);

        var assignedPages = new HashSet<string>(
            definition.PageAssignments.Select(p => p.PageId),
            StringComparer.OrdinalIgnoreCase);

        return catalog.EffectivePages
            .Where(p => p.IsAssignableAsMainPage && p.IsEnabled && p.RuntimePageKey is not null)
            .Where(p => _builder.TryGetPageByRuntimeKey(p.RuntimePageKey!.Value, out var owner)
                && owner.IsEnabled && owner.PageId == p.PageId)
            .OrderBy(p => p.Order)
            .Select(p => new MfdLayoutPageChoiceItem(
                p.PageId,
                p.DisplayName,
                p.ShortLabel,
                p.PageFunctionId,
                p.IsAssignableAsMainPage,
                IsSelected: string.Equals(selection.SelectedPageId, p.PageId, StringComparison.OrdinalIgnoreCase),
                IsAlreadyAssigned: assignedPages.Contains(p.PageId)))
            .ToArray();
    }

    public IReadOnlyList<MfdLayoutFunctionChoiceItem> ProjectFunctionChoices(
        IReadOnlyList<MfdLayoutFunctionCatalogEntry> allowedFunctions,
        MfdLayoutDefinition definition,
        MfdLayoutBuilderSelectionState selection)
    {
        ArgumentNullException.ThrowIfNull(allowedFunctions);
        ArgumentNullException.ThrowIfNull(definition);
        ArgumentNullException.ThrowIfNull(selection);

        var assigned = new HashSet<string>(
            definition.FunctionAssignments
                .Where(a => string.Equals(a.PageId, selection.SelectedPageId, StringComparison.OrdinalIgnoreCase))
                .Select(a => a.FunctionId),
            StringComparer.OrdinalIgnoreCase);

        return allowedFunctions
            .Where(f => _builder.TryGetActionByFunctionId(f.FunctionId, out var a) && a.IsEnabled && a.IsVisible)
            .Select(f => new MfdLayoutFunctionChoiceItem(
                f.FunctionId,
                f.DisplayName,
                f.SubPageId,
                f.IsEnabled,
                IsSelected: string.Equals(selection.SelectedFunctionId, f.FunctionId, StringComparison.OrdinalIgnoreCase)
                    && string.Equals(selection.SelectedSubPageId, f.SubPageId, StringComparison.OrdinalIgnoreCase),
                IsAlreadyAssigned: assigned.Contains(f.FunctionId)))
            .ToArray();
    }

    public IReadOnlyList<MfdDropSlotItem> ProjectDropSlots(
        MfdLayoutDefinition definition,
        MfdLayoutBuilderSelectionState selection,
        MfdLayoutCaptureSessionState? captureSession,
        MfdLayoutBuilderWorkMode workMode,
        IReadOnlyList<MFDConnect.Shared.Models.Mfd.MfdContextualPageAction>? mapMenu = null)
    {
        ArgumentNullException.ThrowIfNull(definition);
        ArgumentNullException.ThrowIfNull(selection);

        var functions = workMode == MfdLayoutBuilderWorkMode.Functions && selection.HasPageSelection;
        var pageId = functions ? selection.SelectedPageId! : _builder.RootPageId;
        var sub = functions ? selection.SelectedSubPageId : null;
        var visible = functions ? definition with { PageAssignments = [] }
            : definition with { FunctionAssignments = [] };
        var inputs = ProjectPhysicalInputs(visible, selection, captureSession).ToDictionary(i => i.Id);
        var flags = new Dictionary<int, string>();
        if (_builder.TryGetOsbSurface(pageId, sub, out var menu))
        {
            if (menu.RuntimePageKey == MfdPageKey.Map)
                menu = MfdOsbRoutes.OverlayContextualLabels(menu, mapMenu ?? MapOsbMenus.Create(MapActionIds.Contexts.Main, 0));
            var projected = new MfdLayoutProjector().Project(definition);
            var resolver = new KeymapResolver();
            var preview = MfdOsbRoutes.Project(menu, _builder, id => resolver.Resolve(projected, id, pageId, sub));
            foreach (var slot in preview.Slots)
                flags[MfdBezelGeometry.At(slot.Edge, slot.Index).Hid] = slot.ActionLabel ?? slot.Title;
        }
        var slots = new List<MfdDropSlotItem>(CarrierAceHidLayout.PeripheralSlotCount);

        foreach (var hid in CarrierAceHidLayout.PeripheralHidIndices)
        {
            var id = CarrierAceHidLayout.ToPhysicalInputId(hid);
            if (!inputs.TryGetValue(id, out var item))
            {
                continue;
            }

            var edgeLabel = flags.GetValueOrDefault(hid, string.Empty);
            var button = MfdBezelGeometry.Buttons.Single(b => b.Hid == hid);
            var menuLink = mapMenu?.Any(a => a.Edge == button.Edge && a.Index == button.Index
                && MapOsbMenus.IsMenuLink(a.ActionId)) == true;
            var isDropTarget = !menuLink && (workMode == MfdLayoutBuilderWorkMode.Pages || functions)
                && !definition.NavigationSlots.Any(n => n.IsEnabled && n.PhysicalInputId.Equals(id));

            slots.Add(new MfdDropSlotItem(
                hid,
                item.Id,
                item.Kind,
                item.BezelIndex ?? 0,
                edgeLabel,
                item.VisualState,
                item.AssignmentKind,
                item.AssignedPageId,
                item.AssignedFunctionId,
                item.AssignedLabel,
                item.IsConflict,
                isDropTarget));
        }

        return slots;
    }

    public IReadOnlyList<MfdSpecialControlItem> ProjectSpecialControls()
    {
        return CarrierAceHidLayout.SpecialControls
            .Select(s =>
            {
                var group = s.HidIndex switch
                {
                    CarrierAceHidLayout.Night or CarrierAceHidLayout.Day => MfdSpecialControlGroup.LeftRocker,
                    CarrierAceHidLayout.SymUp or CarrierAceHidLayout.SymDown => MfdSpecialControlGroup.RightRocker,
                    CarrierAceHidLayout.GainUp or CarrierAceHidLayout.GainDown => MfdSpecialControlGroup.Gain,
                    CarrierAceHidLayout.ContUp or CarrierAceHidLayout.ContDown => MfdSpecialControlGroup.Cont,
                    CarrierAceHidLayout.BrtPress or CarrierAceHidLayout.BrtCcw or CarrierAceHidLayout.BrtCw =>
                        MfdSpecialControlGroup.Brightness,
                    _ => MfdSpecialControlGroup.SideSwitch,
                };

                return new MfdSpecialControlItem(
                    s.HidIndex,
                    new PhysicalInputId(s.ControlId),
                    s.DefaultLabel,
                    s.DefaultLabel,
                    group,
                    IsScreenPower: s.HidIndex == CarrierAceHidLayout.BrtPress,
                    IsBrightnessDown: s.HidIndex == CarrierAceHidLayout.BrtCcw,
                    IsBrightnessUp: s.HidIndex == CarrierAceHidLayout.BrtCw);
            })
            .ToArray();
    }

    private static MfdLayoutInputVisualState ResolveVisualState(
        PhysicalInputId id,
        bool assigned,
        bool isConflict,
        MfdLayoutBuilderSelectionState selection,
        MfdLayoutCaptureSessionState? captureSession)
    {
        if (captureSession is not null
            && captureSession.Phase is MfdLayoutCapturePhase.WaitingForPhysicalInput
                or MfdLayoutCapturePhase.CandidateReady)
        {
            if (captureSession.CapturedPhysicalInputId is { } captured && captured.Equals(id))
            {
                return MfdLayoutInputVisualState.Listening;
            }
        }

        if (selection.SelectedPhysicalInputId is { } selected && selected.Equals(id))
        {
            return MfdLayoutInputVisualState.Selected;
        }

        if (isConflict)
        {
            return MfdLayoutInputVisualState.Conflict;
        }

        if (captureSession is not null
            && captureSession.Phase == MfdLayoutCapturePhase.WaitingForPhysicalInput)
        {
            return MfdLayoutInputVisualState.Listening;
        }

        return assigned ? MfdLayoutInputVisualState.Assigned : MfdLayoutInputVisualState.Free;
    }
}
