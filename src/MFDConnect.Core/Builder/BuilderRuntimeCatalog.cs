using MFDConnect.Shared.Contracts;
using MFDConnect.Shared.Models.Builder;
using MFDConnect.Shared.Models.Mfd;

namespace MFDConnect.Core.Builder;

/// <summary>
/// Runtime catalogue projected exclusively from validated Builder definitions.
/// Does not invent pages, OSB titles, widgets, or zones outside the Builder document.
/// </summary>
public sealed class BuilderRuntimeCatalog : IBuilderRuntimeCatalog
{
    private readonly IBuilderRuntimeService _runtime;
    private readonly object _gate = new();
    private CatalogSnapshot _snapshot;

    public BuilderRuntimeCatalog(IBuilderRuntimeService runtime)
    {
        _runtime = runtime ?? throw new ArgumentNullException(nameof(runtime));
        _snapshot = Project(_runtime);
    }

    public string RootPageId => _runtime.Definition.RootPageId.Value;

    public bool IsReady => _runtime.IsLoaded && _runtime.Validation.IsValid;

    public IReadOnlyList<BuilderRuntimePageView> Pages
    {
        get
        {
            EnsureFresh();
            return _snapshot.Pages;
        }
    }

    public IReadOnlyList<BuilderRuntimeActionView> Actions
    {
        get
        {
            EnsureFresh();
            return _snapshot.ActionList;
        }
    }

    public BuilderRuntimeProjectionStats ProjectionStats
    {
        get
        {
            EnsureFresh();
            return _snapshot.Stats;
        }
    }

    public bool TryGetPage(string pageId, out BuilderRuntimePageView page)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(pageId);
        EnsureFresh();
        return _snapshot.ById.TryGetValue(pageId, out page!);
    }

    public bool TryGetPageByRuntimeKey(MfdPageKey runtimeKey, out BuilderRuntimePageView page)
    {
        EnsureFresh();
        return _snapshot.ByRuntimeKey.TryGetValue(runtimeKey, out page!);
    }

    public bool TryGetAction(string actionId, out BuilderRuntimeActionView action)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(actionId);
        EnsureFresh();
        return _snapshot.ActionsById.TryGetValue(actionId, out action!);
    }

    public bool TryGetActionByFunctionId(string functionId, out BuilderRuntimeActionView action)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(functionId);
        EnsureFresh();
        return _snapshot.ActionsByFunction.TryGetValue(functionId, out action!);
    }

    public IReadOnlyList<BuilderRuntimeOsbView> GetOsbSlots(string pageId, string? subPageId = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(pageId);
        EnsureFresh();

        if (!_snapshot.ById.TryGetValue(pageId, out var page))
        {
            return Array.Empty<BuilderRuntimeOsbView>();
        }

        if (string.IsNullOrWhiteSpace(subPageId))
        {
            return page.OsbSlots;
        }

        var sub = page.SubPages.FirstOrDefault(s =>
            string.Equals(s.SubPageId, subPageId, StringComparison.Ordinal));
        return sub?.OsbSlots ?? Array.Empty<BuilderRuntimeOsbView>();
    }

    public IReadOnlyList<BuilderRuntimeActionView> GetPageActions(string pageId, string? subPageId = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(pageId);
        EnsureFresh();

        var slots = GetOsbSlots(pageId, subPageId);
        var seen = new HashSet<string>(StringComparer.Ordinal);
        var list = new List<BuilderRuntimeActionView>();
        foreach (var slot in slots)
        {
            if (string.IsNullOrWhiteSpace(slot.ActionId) || !seen.Add(slot.ActionId))
            {
                continue;
            }

            if (_snapshot.ActionsById.TryGetValue(slot.ActionId, out var action))
            {
                list.Add(action);
            }
        }

        return list;
    }

    public bool TryGetOsbSurface(string pageId, string? subPageId, out BuilderRuntimeOsbSurface surface)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(pageId);
        EnsureFresh();

        if (!_snapshot.ById.TryGetValue(pageId, out var page))
        {
            surface = BuilderRuntimeOsbSurface.Empty;
            return false;
        }

        surface = BuildSurface(page, subPageId, _snapshot);
        return true;
    }

    public bool TryGetOsbSurfaceByRuntimeKey(
        MfdPageKey runtimeKey,
        string? subPageId,
        out BuilderRuntimeOsbSurface surface)
    {
        EnsureFresh();
        if (!_snapshot.ByRuntimeKey.TryGetValue(runtimeKey, out var page))
        {
            surface = BuilderRuntimeOsbSurface.Empty;
            return false;
        }

        surface = BuildSurface(page, subPageId, _snapshot);
        return true;
    }

    /// <summary>Rebuild projection after a Builder reload.</summary>
    public void Refresh()
    {
        lock (_gate)
        {
            _snapshot = Project(_runtime);
        }
    }

    private void EnsureFresh()
    {
        if (!ReferenceEquals(_snapshot.SourceDefinition, _runtime.Definition))
        {
            Refresh();
        }
    }

    private static BuilderRuntimeOsbSurface BuildSurface(
        BuilderRuntimePageView page,
        string? subPageId,
        CatalogSnapshot snapshot)
    {
        IReadOnlyList<BuilderRuntimeOsbView> slots;
        string title = page.Title;
        string shortLabel = page.ShortLabel;

        if (string.IsNullOrWhiteSpace(subPageId))
        {
            slots = page.OsbSlots;
        }
        else
        {
            var sub = page.SubPages.FirstOrDefault(s =>
                string.Equals(s.SubPageId, subPageId, StringComparison.Ordinal));
            if (sub is null)
            {
                // No invalid intermediate: fall back to page-level OSB rather than empty hybrid state.
                slots = page.OsbSlots;
                subPageId = null;
            }
            else
            {
                slots = sub.OsbSlots;
                title = sub.Title;
                shortLabel = sub.ShortLabel;
            }
        }

        var actions = CollectActions(slots, snapshot.ActionsById);
        var fullyProjected = IsFullyProjected(page, slots, snapshot.ActionsById);

        return new BuilderRuntimeOsbSurface(
            PageId: page.PageId,
            SubPageId: subPageId,
            Title: title,
            ShortLabel: shortLabel,
            Family: page.Family,
            RuntimePageKey: page.RuntimePageKey,
            IsFullyProjected: fullyProjected,
            Slots: slots,
            Actions: actions);
    }

    private static IReadOnlyList<BuilderRuntimeActionView> CollectActions(
        IReadOnlyList<BuilderRuntimeOsbView> slots,
        IReadOnlyDictionary<string, BuilderRuntimeActionView> actionsById)
    {
        var seen = new HashSet<string>(StringComparer.Ordinal);
        var list = new List<BuilderRuntimeActionView>();
        foreach (var slot in slots)
        {
            if (string.IsNullOrWhiteSpace(slot.ActionId) || !seen.Add(slot.ActionId))
            {
                continue;
            }

            if (actionsById.TryGetValue(slot.ActionId, out var action))
            {
                list.Add(action);
            }
        }

        return list;
    }

    /// <summary>
    /// Fully projected = Runtime key present · every bound OSB resolves · Direct/Option with FunctionId has PageActionId.
    /// Hybrid = Runtime page whose OSB still binds a Direct/Option without FunctionId (residual dual ForPage listing).
    /// </summary>
    internal static bool IsFullyProjected(
        BuilderRuntimePageView page,
        IReadOnlyList<BuilderRuntimeOsbView> slots,
        IReadOnlyDictionary<string, BuilderRuntimeActionView> actionsById)
    {
        if (page.RuntimePageKey is null)
        {
            return false;
        }

        foreach (var slot in slots)
        {
            if (string.IsNullOrWhiteSpace(slot.ActionId))
            {
                continue;
            }

            if (!actionsById.TryGetValue(slot.ActionId, out var action))
            {
                return false;
            }

            if (action.Kind is BuilderActionKind.Direct or BuilderActionKind.Option)
            {
                if (string.IsNullOrWhiteSpace(action.FunctionId))
                {
                    return false;
                }

                if (string.IsNullOrWhiteSpace(action.PageActionId))
                {
                    return false;
                }
            }
        }

        return true;
    }

    private static CatalogSnapshot Project(IBuilderRuntimeService runtime)
    {
        var definition = runtime.Definition;
        var actions = definition.Actions.ToDictionary(a => a.Id.Value, StringComparer.Ordinal);
        var actionViews = definition.Actions
            .Select(ProjectAction)
            .ToArray();

        var actionsById = actionViews.ToDictionary(a => a.ActionId, StringComparer.Ordinal);
        var actionsByFunction = actionViews
            .Where(a => !string.IsNullOrWhiteSpace(a.FunctionId))
            .GroupBy(a => a.FunctionId!, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(g => g.Key, g => g.First(), StringComparer.OrdinalIgnoreCase);

        var pages = definition.Pages
            .OrderBy(p => p.Order)
            .ThenBy(p => p.Id.Value, StringComparer.Ordinal)
            .Select(p => ProjectPage(p, actions))
            .ToArray();

        var byId = pages.ToDictionary(p => p.PageId, StringComparer.Ordinal);
        var byRuntime = pages
            .Where(p => p.RuntimePageKey is not null)
            .ToDictionary(p => p.RuntimePageKey!.Value);

        var fully = new List<string>();
        var hybrid = new List<string>();
        foreach (var page in pages)
        {
            if (page.RuntimePageKey is null)
            {
                continue;
            }

            if (IsFullyProjected(page, page.OsbSlots, actionsById))
            {
                fully.Add(page.PageId);
            }
            else
            {
                hybrid.Add(page.PageId);
            }
        }

        var stats = new BuilderRuntimeProjectionStats(
            FullyProjectedPageCount: fully.Count,
            HybridPageCount: hybrid.Count,
            TemporaryGatewayCount: BuilderTemporaryGateways.Count,
            FullyProjectedPageIds: fully,
            HybridPageIds: hybrid);

        return new CatalogSnapshot(
            definition,
            pages,
            byId,
            byRuntime,
            actionViews,
            actionsById,
            actionsByFunction,
            stats);
    }

    private static BuilderRuntimeActionView ProjectAction(BuilderActionDefinition action)
    {
        var visibility = action.EffectiveVisibility;
        return new BuilderRuntimeActionView(
            ActionId: action.Id.Value,
            Label: action.Label,
            Kind: action.Kind,
            FunctionId: action.FunctionId,
            TargetPageId: action.TargetPageId?.Value,
            TargetSubPageId: action.TargetSubPageId?.Value,
            IsEnabled: action.IsEnabled,
            PageActionId: action.PageActionId,
            Parameters: action.EffectiveParameters,
            VisibilityKind: visibility.Kind,
            IsVisible: EvaluateVisibility(visibility),
            StateKey: action.StateKey);
    }

    private static BuilderRuntimePageView ProjectPage(
        BuilderPageDefinition page,
        IReadOnlyDictionary<string, BuilderActionDefinition> actions) =>
        new(
            PageId: page.Id.Value,
            Title: page.Title,
            ShortLabel: page.ShortLabel,
            Order: page.Order,
            IsEnabled: page.IsEnabled,
            IsEntrypoint: page.IsEntrypoint,
            Family: page.Family,
            RuntimePageKey: page.RuntimePageKey,
            DefaultSubPageId: page.DefaultSubPageId?.Value,
            SubPages: page.EffectiveSubPages
                .OrderBy(s => s.Order)
                .Select(s => ProjectSubPage(s, actions))
                .ToArray(),
            Zones: ProjectZones(page.EffectiveContentZones),
            Widgets: ProjectWidgets(page.EffectiveWidgets),
            OsbSlots: ProjectOsb(page.EffectiveOsbSlots, actions));

    private static BuilderRuntimeSubPageView ProjectSubPage(
        BuilderSubPageDefinition sub,
        IReadOnlyDictionary<string, BuilderActionDefinition> actions) =>
        new(
            SubPageId: sub.Id.Value,
            ParentPageId: sub.ParentPageId.Value,
            Title: sub.Title,
            ShortLabel: sub.ShortLabel,
            Order: sub.Order,
            IsEnabled: sub.IsEnabled,
            Zones: ProjectZones(sub.EffectiveContentZones),
            Widgets: ProjectWidgets(sub.EffectiveWidgets),
            OsbSlots: ProjectOsb(sub.EffectiveOsbSlots, actions));

    private static IReadOnlyList<BuilderRuntimeZoneView> ProjectZones(
        IReadOnlyList<BuilderContentZoneDefinition> zones) =>
        zones
            .OrderBy(z => z.Order)
            .Select(z => new BuilderRuntimeZoneView(
                z.Id.Value,
                z.Kind,
                z.DisplayName,
                z.Order,
                z.IsEnabled))
            .ToArray();

    private static IReadOnlyList<BuilderRuntimeWidgetView> ProjectWidgets(
        IReadOnlyList<BuilderWidgetDefinition> widgets) =>
        widgets
            .OrderBy(w => w.Order)
            .Select(w => new BuilderRuntimeWidgetView(
                w.Id.Value,
                w.Kind,
                w.ZoneId.Value,
                w.DisplayName,
                w.Order,
                w.IsEnabled,
                w.EffectiveParameters))
            .ToArray();

    private static IReadOnlyList<BuilderRuntimeOsbView> ProjectOsb(
        IReadOnlyList<BuilderOsbSlotDefinition> slots,
        IReadOnlyDictionary<string, BuilderActionDefinition> actions) =>
        slots
            .OrderBy(s => s.Edge)
            .ThenBy(s => s.Index)
            .Select(s =>
            {
                BuilderActionDefinition? action = null;
                if (s.ActionId is { } actionId)
                {
                    actions.TryGetValue(actionId.Value, out action);
                }

                var slotVisibility = s.EffectiveVisibility;
                var actionVisibility = action?.EffectiveVisibility ?? BuilderVisibilityCondition.Always;
                var isVisible = EvaluateVisibility(slotVisibility) && EvaluateVisibility(actionVisibility);
                var isAvailable = s.IsEnabled && (action?.IsEnabled ?? false) && isVisible;

                return new BuilderRuntimeOsbView(
                    SlotId: s.Id.Value,
                    Edge: s.Edge,
                    Index: s.Index,
                    Title: s.Title,
                    ActionId: s.ActionId?.Value,
                    ActionLabel: action?.Label,
                    ActionKind: action?.Kind,
                    FunctionId: action?.FunctionId,
                    TargetPageId: action?.TargetPageId?.Value,
                    TargetSubPageId: action?.TargetSubPageId?.Value,
                    IsEnabled: s.IsEnabled && (action?.IsEnabled ?? false),
                    PageActionId: action?.PageActionId,
                    Parameters: action?.EffectiveParameters,
                    VisibilityKind: slotVisibility.Kind == BuilderVisibilityKind.Always
                        ? actionVisibility.Kind
                        : slotVisibility.Kind,
                    IsVisible: isVisible,
                    IsAvailable: isAvailable,
                    StateKey: action?.StateKey);
            })
            .ToArray();

    /// <summary>
    /// Minimal visibility evaluation (Always/Never). Feature/Profile predicates stay visible
    /// until a session-context evaluator lands — temporary gateway documented in BuilderTemporaryGateways.
    /// </summary>
    internal static bool EvaluateVisibility(BuilderVisibilityCondition? condition)
    {
        if (condition is null)
        {
            return true;
        }

        return condition.Kind switch
        {
            BuilderVisibilityKind.Never => false,
            BuilderVisibilityKind.And =>
                condition.Children is null || condition.Children.Count == 0
                || condition.Children.All(EvaluateVisibility),
            BuilderVisibilityKind.Or =>
                condition.Children is null
                || condition.Children.Count == 0
                || condition.Children.Any(EvaluateVisibility),
            _ => true,
        };
    }

    private sealed record CatalogSnapshot(
        BuilderDefinition SourceDefinition,
        IReadOnlyList<BuilderRuntimePageView> Pages,
        Dictionary<string, BuilderRuntimePageView> ById,
        Dictionary<MfdPageKey, BuilderRuntimePageView> ByRuntimeKey,
        IReadOnlyList<BuilderRuntimeActionView> ActionList,
        Dictionary<string, BuilderRuntimeActionView> ActionsById,
        Dictionary<string, BuilderRuntimeActionView> ActionsByFunction,
        BuilderRuntimeProjectionStats Stats);
}
