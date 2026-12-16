using MFDConnect.Shared.Models.Builder;
using MFDConnect.Shared.Models.Configuration;

namespace MFDConnect.Core.Builder;

/// <summary>
/// Advanced coherence analysis for Builder definitions (012.4).
/// Detects unreachable surfaces · dead navigation · hybrid pages · visibility/state conflicts.
/// Emits warnings for non-blocking issues; errors only for Runtime-breaking incoherence.
/// </summary>
internal static class BuilderCoherenceAnalyzer
{
    public static BuilderValidationReport Analyze(
        BuilderDefinition definition,
        List<BuilderValidationIssue> issues)
    {
        ArgumentNullException.ThrowIfNull(definition);
        ArgumentNullException.ThrowIfNull(issues);

        var actionsById = definition.Actions
            .Where(a => !string.IsNullOrWhiteSpace(a.Id.Value))
            .GroupBy(a => a.Id.Value, StringComparer.Ordinal)
            .ToDictionary(g => g.Key, g => g.First(), StringComparer.Ordinal);

        var pagesById = definition.Pages
            .Where(p => !string.IsNullOrWhiteSpace(p.Id.Value))
            .GroupBy(p => p.Id.Value, StringComparer.Ordinal)
            .ToDictionary(g => g.Key, g => g.First(), StringComparer.Ordinal);

        var subPageOwner = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var page in definition.Pages)
        {
            foreach (var sub in page.EffectiveSubPages)
            {
                if (!string.IsNullOrWhiteSpace(sub.Id.Value))
                {
                    subPageOwner[sub.Id.Value] = page.Id.Value;
                }
            }
        }

        var boundActionIds = CollectBoundActionIds(definition);
        var ignored = new List<string>();
        var recommendations = new List<string>();

        var osbReachable = ComputeOsbReachablePages(definition, pagesById, actionsById, boundActionIds);
        var functionReachable = ComputeFunctionReachablePages(definition);

        var unreachablePages = new List<string>();
        foreach (var page in definition.Pages)
        {
            var id = page.Id.Value;
            if (string.IsNullOrWhiteSpace(id))
            {
                continue;
            }

            if (osbReachable.Contains(id))
            {
                continue;
            }

            if (functionReachable.Contains(id) || page.IsEntrypoint)
            {
                unreachablePages.Add(id);
                issues.Add(Warn(
                    "BLD_PAGE_OSB_UNREACHABLE",
                    "Page is not reachable via OSB-bound navigation from root (function-bridge / entrypoint only).",
                    id));
                continue;
            }

            unreachablePages.Add(id);
            issues.Add(Error(
                "BLD_PAGE_INACCESSIBLE",
                "Page is inaccessible: not reachable from root via OSB navigation or FunctionId bridge.",
                id));
        }

        var orphanSubPages = AnalyzeOrphanSubPages(definition, issues);
        AnalyzeDeadNavigationAndLoops(definition, pagesById, actionsById, boundActionIds, issues);
        AnalyzeImpossibleDestinations(definition, subPageOwner, issues);

        var orphanFunctionIds = AnalyzeOrphanFunctionIds(
            definition,
            boundActionIds,
            ignored,
            issues);

        var unreachableActions = AnalyzeUnreachableActions(
            definition,
            boundActionIds,
            ignored,
            issues);

        var unusedWidgets = AnalyzeUnusedWidgets(definition, issues);
        AnalyzeOsbLabelCollisions(definition, issues);
        AnalyzeVisibilityConflicts(definition, actionsById, issues);
        AnalyzeContradictoryStates(definition, actionsById, issues);
        var hybridPages = AnalyzeHybridPages(definition, actionsById, issues);

        if (hybridPages.Count > 0)
        {
            recommendations.Add(
                "Bind FunctionId + PageActionId on residual Direct/Option OSB actions to eliminate hybrid pages.");
        }

        if (unreachablePages.Count > 0)
        {
            recommendations.Add(
                "Expose OSB NavigatePage bindings (or entrypoints) for OSB-unreachable pages such as AP / ENV.");
        }

        if (orphanSubPages.Count > 0)
        {
            recommendations.Add(
                "Reference orphan sub-pages via OpenSubPage actions or DefaultSubPageId, or remove them.");
        }

        if (orphanFunctionIds.Count > 0)
        {
            recommendations.Add(
                "Bind orphan FunctionIds to OSB slots, or reserve them explicitly for Keymap (013).");
        }

        var subPageCount = definition.Pages.Sum(p => p.EffectiveSubPages.Count);
        var widgetCount = definition.Pages.Sum(p =>
            p.EffectiveWidgets.Count + p.EffectiveSubPages.Sum(s => s.EffectiveWidgets.Count));
        var osbCount = definition.Pages.Sum(p =>
            p.EffectiveOsbSlots.Count + p.EffectiveSubPages.Sum(s => s.EffectiveOsbSlots.Count));

        var statistics = new BuilderValidationStatistics(
            PageCount: definition.Pages.Count,
            ActionCount: definition.Actions.Count,
            SubPageCount: subPageCount,
            WidgetCount: widgetCount,
            OsbSlotCount: osbCount,
            ReachablePageCount: osbReachable.Count,
            UnreachablePageCount: unreachablePages.Count,
            OrphanSubPageCount: orphanSubPages.Count,
            HybridPageCount: hybridPages.Count,
            OrphanFunctionIdCount: orphanFunctionIds.Count,
            UnreachableActionCount: unreachableActions,
            UnusedWidgetCount: unusedWidgets,
            ErrorCount: 0,
            WarningCount: 0);

        return BuilderValidationReport.FromIssues(
            issues,
            statistics,
            ignored.OrderBy(s => s, StringComparer.Ordinal).ToArray(),
            recommendations,
            unreachablePages.OrderBy(s => s, StringComparer.Ordinal).ToArray(),
            orphanSubPages.OrderBy(s => s, StringComparer.Ordinal).ToArray(),
            hybridPages.OrderBy(s => s, StringComparer.Ordinal).ToArray(),
            orphanFunctionIds.OrderBy(s => s, StringComparer.Ordinal).ToArray());
    }

    private static HashSet<string> CollectBoundActionIds(BuilderDefinition definition)
    {
        var bound = new HashSet<string>(StringComparer.Ordinal);
        foreach (var page in definition.Pages)
        {
            CollectSlots(page.EffectiveOsbSlots, bound);
            foreach (var sub in page.EffectiveSubPages)
            {
                CollectSlots(sub.EffectiveOsbSlots, bound);
            }
        }

        return bound;

        static void CollectSlots(IReadOnlyList<BuilderOsbSlotDefinition> slots, HashSet<string> target)
        {
            foreach (var slot in slots)
            {
                if (slot.ActionId is { } actionId && !string.IsNullOrWhiteSpace(actionId.Value))
                {
                    target.Add(actionId.Value);
                }
            }
        }
    }

    private static HashSet<string> ComputeOsbReachablePages(
        BuilderDefinition definition,
        IReadOnlyDictionary<string, BuilderPageDefinition> pagesById,
        IReadOnlyDictionary<string, BuilderActionDefinition> actionsById,
        HashSet<string> boundActionIds)
    {
        var reachable = new HashSet<string>(StringComparer.Ordinal);
        var queue = new Queue<string>();

        void Seed(string? pageId)
        {
            if (string.IsNullOrWhiteSpace(pageId) || !pagesById.ContainsKey(pageId) || !reachable.Add(pageId))
            {
                return;
            }

            queue.Enqueue(pageId);
        }

        Seed(definition.RootPageId.Value);
        foreach (var page in definition.Pages.Where(p => p.IsEntrypoint))
        {
            Seed(page.Id.Value);
        }

        while (queue.Count > 0)
        {
            var currentId = queue.Dequeue();
            if (!pagesById.TryGetValue(currentId, out var page))
            {
                continue;
            }

            foreach (var slot in EnumerateSlots(page))
            {
                if (slot.ActionId is not { } actionId
                    || !boundActionIds.Contains(actionId.Value)
                    || !actionsById.TryGetValue(actionId.Value, out var action))
                {
                    continue;
                }

                if (action.Kind is BuilderActionKind.NavigatePage or BuilderActionKind.OpenSubPage
                    && action.TargetPageId is { } target
                    && !string.IsNullOrWhiteSpace(target.Value))
                {
                    Seed(target.Value);
                }
            }
        }

        return reachable;
    }

    private static HashSet<string> ComputeFunctionReachablePages(BuilderDefinition definition)
    {
        var reachable = new HashSet<string>(StringComparer.Ordinal);
        foreach (var action in definition.Actions)
        {
            if (action.Kind is not (BuilderActionKind.NavigatePage or BuilderActionKind.OpenSubPage))
            {
                continue;
            }

            if (string.IsNullOrWhiteSpace(action.FunctionId))
            {
                continue;
            }

            if (action.TargetPageId is { } target && !string.IsNullOrWhiteSpace(target.Value))
            {
                reachable.Add(target.Value);
            }
        }

        return reachable;
    }

    private static List<string> AnalyzeOrphanSubPages(
        BuilderDefinition definition,
        List<BuilderValidationIssue> issues)
    {
        var referenced = new HashSet<string>(StringComparer.Ordinal);
        foreach (var action in definition.Actions)
        {
            if (action.TargetSubPageId is { } sub && !string.IsNullOrWhiteSpace(sub.Value))
            {
                referenced.Add(sub.Value);
            }
        }

        foreach (var page in definition.Pages)
        {
            if (page.DefaultSubPageId is { } def && !string.IsNullOrWhiteSpace(def.Value))
            {
                referenced.Add(def.Value);
            }
        }

        var orphans = new List<string>();
        foreach (var page in definition.Pages)
        {
            foreach (var sub in page.EffectiveSubPages)
            {
                if (string.IsNullOrWhiteSpace(sub.Id.Value) || referenced.Contains(sub.Id.Value))
                {
                    continue;
                }

                orphans.Add(sub.Id.Value);
                issues.Add(Warn(
                    "BLD_SUBPAGE_ORPHAN",
                    "Sub-page is orphaned: not DefaultSubPageId and not targeted by any OpenSubPage action.",
                    sub.Id.Value));
            }
        }

        return orphans;
    }

    private static void AnalyzeDeadNavigationAndLoops(
        BuilderDefinition definition,
        IReadOnlyDictionary<string, BuilderPageDefinition> pagesById,
        IReadOnlyDictionary<string, BuilderActionDefinition> actionsById,
        HashSet<string> boundActionIds,
        List<BuilderValidationIssue> issues)
    {
        // Dead navigation: Navigate/OpenSubPage bound on a page but target disabled / Never-visible.
        foreach (var page in definition.Pages)
        {
            foreach (var slot in EnumerateSlots(page))
            {
                if (slot.ActionId is not { } actionId
                    || !actionsById.TryGetValue(actionId.Value, out var action))
                {
                    continue;
                }

                if (action.Kind is not (BuilderActionKind.NavigatePage or BuilderActionKind.OpenSubPage))
                {
                    continue;
                }

                if (action.TargetPageId is { } targetId
                    && pagesById.TryGetValue(targetId.Value, out var targetPage))
                {
                    if (!targetPage.IsEnabled)
                    {
                        issues.Add(Error(
                            "BLD_NAV_DEAD_DISABLED",
                            $"Navigation targets disabled page '{targetId.Value}'.",
                            action.Id.Value));
                    }

                    if (IsNever(targetPage.EffectiveVisibility))
                    {
                        issues.Add(Error(
                            "BLD_NAV_DEAD_NEVER",
                            $"Navigation targets Never-visible page '{targetId.Value}'.",
                            action.Id.Value));
                    }
                }

                // Self-loop: NavigatePage bound on page X targeting page X.
                if (action.Kind == BuilderActionKind.NavigatePage
                    && action.TargetPageId is { } selfTarget
                    && string.Equals(selfTarget.Value, page.Id.Value, StringComparison.Ordinal)
                    && boundActionIds.Contains(action.Id.Value)
                    && PageBindsAction(page, action.Id.Value))
                {
                    issues.Add(Error(
                        "BLD_NAV_SELF_LOOP",
                        "Forbidden self-loop: NavigatePage targets the page that binds it.",
                        action.Id.Value));
                }
            }
        }

        // Cycle detection on NavigatePage edges (warning — cycles are navigable with BACK).
        var graph = new Dictionary<string, HashSet<string>>(StringComparer.Ordinal);
        foreach (var page in definition.Pages)
        {
            var edges = new HashSet<string>(StringComparer.Ordinal);
            foreach (var slot in EnumerateSlots(page))
            {
                if (slot.ActionId is not { } actionId
                    || !actionsById.TryGetValue(actionId.Value, out var action)
                    || action.Kind != BuilderActionKind.NavigatePage
                    || action.TargetPageId is not { } target
                    || string.IsNullOrWhiteSpace(target.Value))
                {
                    continue;
                }

                edges.Add(target.Value);
            }

            graph[page.Id.Value] = edges;
        }

        var visiting = new HashSet<string>(StringComparer.Ordinal);
        var visited = new HashSet<string>(StringComparer.Ordinal);
        foreach (var node in graph.Keys)
        {
            DetectCycle(node, graph, visiting, visited, issues, path: []);
        }
    }

    private static void DetectCycle(
        string node,
        IReadOnlyDictionary<string, HashSet<string>> graph,
        HashSet<string> visiting,
        HashSet<string> visited,
        List<BuilderValidationIssue> issues,
        List<string> path)
    {
        if (visited.Contains(node))
        {
            return;
        }

        if (!visiting.Add(node))
        {
            var cycleStart = path.IndexOf(node);
            if (cycleStart >= 0 && path.Count - cycleStart >= 2)
            {
                var cycle = string.Join(" → ", path.Skip(cycleStart).Append(node));
                issues.Add(Warn(
                    "BLD_NAV_CYCLE",
                    $"Navigation cycle detected: {cycle}.",
                    node));
            }

            return;
        }

        path.Add(node);
        if (graph.TryGetValue(node, out var edges))
        {
            foreach (var next in edges)
            {
                DetectCycle(next, graph, visiting, visited, issues, path);
            }
        }

        path.RemoveAt(path.Count - 1);
        visiting.Remove(node);
        visited.Add(node);
    }

    private static void AnalyzeImpossibleDestinations(
        BuilderDefinition definition,
        IReadOnlyDictionary<string, string> subPageOwner,
        List<BuilderValidationIssue> issues)
    {
        foreach (var action in definition.Actions)
        {
            if (action.Kind != BuilderActionKind.OpenSubPage)
            {
                continue;
            }

            if (action.TargetPageId is not { } pageId
                || action.TargetSubPageId is not { } subId
                || string.IsNullOrWhiteSpace(pageId.Value)
                || string.IsNullOrWhiteSpace(subId.Value))
            {
                continue;
            }

            if (!subPageOwner.TryGetValue(subId.Value, out var owner)
                || !string.Equals(owner, pageId.Value, StringComparison.Ordinal))
            {
                issues.Add(Error(
                    "BLD_NAV_IMPOSSIBLE_SUBPAGE",
                    $"OpenSubPage destination is impossible: sub-page '{subId.Value}' is not under page '{pageId.Value}'.",
                    action.Id.Value));
            }
        }
    }

    private static List<string> AnalyzeOrphanFunctionIds(
        BuilderDefinition definition,
        HashSet<string> boundActionIds,
        List<string> ignored,
        List<BuilderValidationIssue> issues)
    {
        var orphans = new List<string>();
        foreach (var action in definition.Actions)
        {
            if (string.IsNullOrWhiteSpace(action.FunctionId))
            {
                continue;
            }

            if (boundActionIds.Contains(action.Id.Value))
            {
                continue;
            }

            if (IsChromeKind(action.Kind) || action.Kind is BuilderActionKind.NavigatePage or BuilderActionKind.OpenSubPage)
            {
                ignored.Add($"function-bridge:{action.FunctionId}");
                continue;
            }

            orphans.Add(action.FunctionId);
            issues.Add(Warn(
                "BLD_FUNCTION_ORPHAN",
                $"FunctionId '{action.FunctionId}' is never bound to an OSB slot.",
                action.Id.Value));
        }

        return orphans;
    }

    private static int AnalyzeUnreachableActions(
        BuilderDefinition definition,
        HashSet<string> boundActionIds,
        List<string> ignored,
        List<BuilderValidationIssue> issues)
    {
        var count = 0;
        foreach (var action in definition.Actions)
        {
            if (boundActionIds.Contains(action.Id.Value))
            {
                continue;
            }

            if (IsChromeKind(action.Kind)
                || action.Kind is BuilderActionKind.NavigatePage or BuilderActionKind.OpenSubPage)
            {
                ignored.Add($"unbound-nav:{action.Id.Value}");
                continue;
            }

            if (!string.IsNullOrWhiteSpace(action.FunctionId))
            {
                // Covered by orphan FunctionId rule.
                continue;
            }

            count++;
            issues.Add(Warn(
                "BLD_ACTION_UNREACHABLE",
                "Action is never bound to an OSB slot and has no FunctionId bridge.",
                action.Id.Value));
        }

        return count;
    }

    private static int AnalyzeUnusedWidgets(
        BuilderDefinition definition,
        List<BuilderValidationIssue> issues)
    {
        var count = 0;
        foreach (var page in definition.Pages)
        {
            count += AnalyzeWidgetList(page.EffectiveWidgets, page.EffectiveVisibility, issues);
            foreach (var sub in page.EffectiveSubPages)
            {
                count += AnalyzeWidgetList(
                    sub.EffectiveWidgets,
                    CombineVisibility(page.EffectiveVisibility, sub.EffectiveVisibility),
                    issues);
            }
        }

        return count;
    }

    private static int AnalyzeWidgetList(
        IReadOnlyList<BuilderWidgetDefinition> widgets,
        BuilderVisibilityCondition ownerVisibility,
        List<BuilderValidationIssue> issues)
    {
        var count = 0;
        foreach (var widget in widgets)
        {
            if (widget.Kind == BuilderWidgetKind.Unknown)
            {
                count++;
                issues.Add(Warn(
                    "BLD_WIDGET_UNUSED_UNKNOWN",
                    "Widget kind is Unknown — treated as unused composition.",
                    widget.Id.Value));
            }

            if (IsNever(widget.EffectiveVisibility) || IsNever(ownerVisibility))
            {
                count++;
                issues.Add(Warn(
                    "BLD_WIDGET_UNUSED_NEVER",
                    "Widget is Never-visible (directly or via owner) and will never render.",
                    widget.Id.Value));
            }
        }

        return count;
    }

    private static void AnalyzeOsbLabelCollisions(
        BuilderDefinition definition,
        List<BuilderValidationIssue> issues)
    {
        foreach (var page in definition.Pages)
        {
            AnalyzeLabelCollisions(page.EffectiveOsbSlots, page.Id.Value, issues);
            foreach (var sub in page.EffectiveSubPages)
            {
                AnalyzeLabelCollisions(sub.EffectiveOsbSlots, sub.Id.Value, issues);
            }
        }
    }

    private static void AnalyzeLabelCollisions(
        IReadOnlyList<BuilderOsbSlotDefinition> slots,
        string ownerId,
        List<BuilderValidationIssue> issues)
    {
        var titles = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var slot in slots.Where(s => s.IsEnabled && !string.IsNullOrWhiteSpace(s.Title)))
        {
            if (titles.TryGetValue(slot.Title, out var firstId))
            {
                issues.Add(Warn(
                    "BLD_OSB_LABEL_COLLISION",
                    $"OSB label '{slot.Title}' collides on '{ownerId}' (also used by '{firstId}').",
                    slot.Id.Value));
            }
            else
            {
                titles[slot.Title] = slot.Id.Value;
            }
        }
    }

    private static void AnalyzeVisibilityConflicts(
        BuilderDefinition definition,
        IReadOnlyDictionary<string, BuilderActionDefinition> actionsById,
        List<BuilderValidationIssue> issues)
    {
        foreach (var page in definition.Pages)
        {
            ValidateVisibilityTree(page.EffectiveVisibility, page.Id.Value, issues);
            AnalyzeSlotActionVisibility(page.EffectiveOsbSlots, actionsById, issues);
            foreach (var sub in page.EffectiveSubPages)
            {
                ValidateVisibilityTree(sub.EffectiveVisibility, sub.Id.Value, issues);
                AnalyzeSlotActionVisibility(sub.EffectiveOsbSlots, actionsById, issues);
            }
        }

        foreach (var action in definition.Actions)
        {
            ValidateVisibilityTree(action.EffectiveVisibility, action.Id.Value, issues);
        }
    }

    private static void AnalyzeSlotActionVisibility(
        IReadOnlyList<BuilderOsbSlotDefinition> slots,
        IReadOnlyDictionary<string, BuilderActionDefinition> actionsById,
        List<BuilderValidationIssue> issues)
    {
        foreach (var slot in slots)
        {
            ValidateVisibilityTree(slot.EffectiveVisibility, slot.Id.Value, issues);

            if (slot.ActionId is not { } actionId
                || !actionsById.TryGetValue(actionId.Value, out var action))
            {
                continue;
            }

            if (!IsNever(slot.EffectiveVisibility) && IsNever(action.EffectiveVisibility))
            {
                issues.Add(Warn(
                    "BLD_VISIBILITY_CONFLICT",
                    "OSB slot is visible but bound action Visibility is Never.",
                    slot.Id.Value));
            }
        }
    }

    private static void ValidateVisibilityTree(
        BuilderVisibilityCondition condition,
        string targetId,
        List<BuilderValidationIssue> issues)
    {
        switch (condition.Kind)
        {
            case BuilderVisibilityKind.FeatureEnabled:
            case BuilderVisibilityKind.ProfileFlag:
            case BuilderVisibilityKind.PageActive:
                if (string.IsNullOrWhiteSpace(condition.ReferenceId))
                {
                    issues.Add(Error(
                        "BLD_VISIBILITY_REF_MISSING",
                        $"{condition.Kind} visibility requires ReferenceId.",
                        targetId));
                }

                break;

            case BuilderVisibilityKind.And:
            case BuilderVisibilityKind.Or:
                if (condition.Children is null || condition.Children.Count == 0)
                {
                    issues.Add(Error(
                        "BLD_VISIBILITY_CHILDREN_EMPTY",
                        $"{condition.Kind} visibility requires at least one child.",
                        targetId));
                    break;
                }

                var hasAlways = condition.Children.Any(c => c.Kind == BuilderVisibilityKind.Always);
                var hasNever = condition.Children.Any(c => c.Kind == BuilderVisibilityKind.Never);
                if (condition.Kind == BuilderVisibilityKind.And && hasAlways && hasNever)
                {
                    issues.Add(Warn(
                        "BLD_VISIBILITY_CONTRADICTION",
                        "And visibility combines Always and Never — result is permanently hidden.",
                        targetId));
                }

                if (condition.Kind == BuilderVisibilityKind.Or && hasAlways && hasNever)
                {
                    issues.Add(Warn(
                        "BLD_VISIBILITY_REDUNDANT",
                        "Or visibility combines Always and Never — Never child is redundant.",
                        targetId));
                }

                foreach (var child in condition.Children)
                {
                    ValidateVisibilityTree(child, targetId, issues);
                }

                break;
        }
    }

    private static void AnalyzeContradictoryStates(
        BuilderDefinition definition,
        IReadOnlyDictionary<string, BuilderActionDefinition> actionsById,
        List<BuilderValidationIssue> issues)
    {
        foreach (var page in definition.Pages)
        {
            AnalyzeStateKeysOnSurface(page.EffectiveOsbSlots, actionsById, page.Id.Value, issues);
            foreach (var sub in page.EffectiveSubPages)
            {
                AnalyzeStateKeysOnSurface(sub.EffectiveOsbSlots, actionsById, sub.Id.Value, issues);
            }
        }

        foreach (var action in definition.Actions)
        {
            if (action.Kind == BuilderActionKind.Option && string.IsNullOrWhiteSpace(action.StateKey))
            {
                issues.Add(Warn(
                    "BLD_STATE_KEY_MISSING",
                    "Option action should declare StateKey for coherent Runtime state projection.",
                    action.Id.Value));
            }
        }
    }

    private static void AnalyzeStateKeysOnSurface(
        IReadOnlyList<BuilderOsbSlotDefinition> slots,
        IReadOnlyDictionary<string, BuilderActionDefinition> actionsById,
        string ownerId,
        List<BuilderValidationIssue> issues)
    {
        var stateOwners = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var slot in slots)
        {
            if (slot.ActionId is not { } actionId
                || !actionsById.TryGetValue(actionId.Value, out var action)
                || string.IsNullOrWhiteSpace(action.StateKey))
            {
                continue;
            }

            if (stateOwners.TryGetValue(action.StateKey, out var first)
                && !string.Equals(first, action.Id.Value, StringComparison.Ordinal))
            {
                issues.Add(Warn(
                    "BLD_STATE_KEY_CONFLICT",
                    $"StateKey '{action.StateKey}' is claimed by multiple actions on '{ownerId}'.",
                    action.Id.Value));
            }
            else
            {
                stateOwners[action.StateKey] = action.Id.Value;
            }
        }
    }

    private static List<string> AnalyzeHybridPages(
        BuilderDefinition definition,
        IReadOnlyDictionary<string, BuilderActionDefinition> actionsById,
        List<BuilderValidationIssue> issues)
    {
        var hybrid = new List<string>();
        foreach (var page in definition.Pages)
        {
            if (page.RuntimePageKey is null)
            {
                continue;
            }

            if (IsFullyProjected(page.EffectiveOsbSlots, actionsById))
            {
                continue;
            }

            hybrid.Add(page.Id.Value);
            issues.Add(Warn(
                "BLD_PAGE_HYBRID",
                "Page still has Direct/Option OSB actions without FunctionId (hybrid residual).",
                page.Id.Value));
        }

        return hybrid;
    }

    private static bool IsFullyProjected(
        IReadOnlyList<BuilderOsbSlotDefinition> slots,
        IReadOnlyDictionary<string, BuilderActionDefinition> actionsById)
    {
        foreach (var slot in slots)
        {
            if (slot.ActionId is not { } actionId
                || !actionsById.TryGetValue(actionId.Value, out var action))
            {
                continue;
            }

            if (action.Kind is BuilderActionKind.Direct or BuilderActionKind.Option
                && (string.IsNullOrWhiteSpace(action.FunctionId)
                    || string.IsNullOrWhiteSpace(action.PageActionId)))
            {
                return false;
            }
        }

        return true;
    }

    private static IEnumerable<BuilderOsbSlotDefinition> EnumerateSlots(BuilderPageDefinition page)
    {
        foreach (var slot in page.EffectiveOsbSlots)
        {
            yield return slot;
        }

        foreach (var sub in page.EffectiveSubPages)
        {
            foreach (var slot in sub.EffectiveOsbSlots)
            {
                yield return slot;
            }
        }
    }

    private static bool PageBindsAction(BuilderPageDefinition page, string actionId) =>
        EnumerateSlots(page).Any(s =>
            s.ActionId is { } id && string.Equals(id.Value, actionId, StringComparison.Ordinal));

    private static bool IsChromeKind(BuilderActionKind kind) =>
        kind is BuilderActionKind.GoHome or BuilderActionKind.GoBack
            or BuilderActionKind.GoParent or BuilderActionKind.Next or BuilderActionKind.Previous;

    private static bool IsNever(BuilderVisibilityCondition condition) =>
        condition.Kind == BuilderVisibilityKind.Never
        || (condition.Kind == BuilderVisibilityKind.And
            && condition.Children is { Count: > 0 }
            && condition.Children.Any(IsNever));

    private static BuilderVisibilityCondition CombineVisibility(
        BuilderVisibilityCondition a,
        BuilderVisibilityCondition b)
    {
        if (IsNever(a) || IsNever(b))
        {
            return BuilderVisibilityCondition.Never;
        }

        if (a.Kind == BuilderVisibilityKind.Always)
        {
            return b;
        }

        if (b.Kind == BuilderVisibilityKind.Always)
        {
            return a;
        }

        return BuilderVisibilityCondition.All(a, b);
    }

    private static BuilderValidationIssue Error(string code, string message, string? targetId = null) =>
        new(ValidationSeverity.Error, code, message, targetId);

    private static BuilderValidationIssue Warn(string code, string message, string? targetId = null) =>
        new(ValidationSeverity.Warning, code, message, targetId);
}
