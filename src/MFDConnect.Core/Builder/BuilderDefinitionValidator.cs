using MFDConnect.Shared.Contracts;
using MFDConnect.Shared.Models.Builder;
using MFDConnect.Shared.Models.Configuration;
using MFDConnect.Shared.Models.Mfd;

namespace MFDConnect.Core.Builder;

/// <summary>
/// Structural + advanced coherence validation for Builder definitions (012.4).
/// Blocking errors refuse Runtime load; warnings remain consultable via diagnostics / report.
/// </summary>
public sealed class BuilderDefinitionValidator : IBuilderDefinitionValidator
{
    public BuilderValidationResult Validate(BuilderDefinition definition)
    {
        ArgumentNullException.ThrowIfNull(definition);

        var issues = new List<BuilderValidationIssue>();

        if (string.IsNullOrWhiteSpace(definition.Id.Value))
        {
            issues.Add(Error("BLD_ID_EMPTY", "Builder definition identity is empty."));
        }

        if (string.IsNullOrWhiteSpace(definition.DisplayName))
        {
            issues.Add(Error("BLD_NAME_EMPTY", "Builder definition display name is empty."));
        }

        if (definition.SchemaVersion <= 0)
        {
            issues.Add(Error("BLD_SCHEMA_INVALID", "Builder schema version must be positive."));
        }

        if (definition.Pages.Count == 0)
        {
            issues.Add(Error("BLD_PAGES_EMPTY", "Builder definition must declare at least one page."));
            var emptyReport = BuilderCoherenceAnalyzer.Analyze(definition, issues);
            return BuilderValidationResult.FromIssues(issues, emptyReport);
        }

        var pageIds = new HashSet<string>(StringComparer.Ordinal);
        var actionIds = new HashSet<string>(StringComparer.Ordinal);
        var allSubPageIds = new HashSet<string>(StringComparer.Ordinal);
        var referencedPageIds = new HashSet<string>(StringComparer.Ordinal);

        ValidateActions(definition, actionIds, referencedPageIds, issues);
        ValidatePages(definition, pageIds, actionIds, allSubPageIds, issues);

        if (string.IsNullOrWhiteSpace(definition.RootPageId.Value)
            || !pageIds.Contains(definition.RootPageId.Value))
        {
            issues.Add(Error(
                "BLD_ROOT_MISSING",
                "Root page id is missing or not present in the page catalogue.",
                definition.RootPageId.Value));
        }
        else
        {
            referencedPageIds.Add(definition.RootPageId.Value);
        }

        foreach (var page in definition.Pages)
        {
            if (page.IsEntrypoint)
            {
                referencedPageIds.Add(page.Id.Value);
            }
        }

        foreach (var page in definition.Pages)
        {
            if (!referencedPageIds.Contains(page.Id.Value))
            {
                issues.Add(Error(
                    "BLD_PAGE_ORPHAN",
                    "Page is orphaned: not root, not an entrypoint, and not referenced by any action.",
                    page.Id.Value));
            }
        }

        foreach (var action in definition.Actions)
        {
            if (action.TargetPageId is { } pageTarget
                && !string.IsNullOrWhiteSpace(pageTarget.Value)
                && !pageIds.Contains(pageTarget.Value))
            {
                issues.Add(Error(
                    "BLD_ACTION_TARGET_PAGE_UNKNOWN",
                    $"Action targets unknown page '{pageTarget.Value}'.",
                    action.Id.Value));
            }

            if (action.TargetSubPageId is { } subTarget
                && !string.IsNullOrWhiteSpace(subTarget.Value)
                && !allSubPageIds.Contains(subTarget.Value))
            {
                issues.Add(Error(
                    "BLD_ACTION_TARGET_SUBPAGE_UNKNOWN",
                    $"Action targets unknown sub-page '{subTarget.Value}'.",
                    action.Id.Value));
            }
        }

        var report = BuilderCoherenceAnalyzer.Analyze(definition, issues);
        return BuilderValidationResult.FromIssues(issues, report);
    }

    private static void ValidateActions(
        BuilderDefinition definition,
        HashSet<string> actionIds,
        HashSet<string> referencedPageIds,
        List<BuilderValidationIssue> issues)
    {
        var functionIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var pageActionIds = new HashSet<string>(StringComparer.Ordinal);

        foreach (var action in definition.Actions)
        {
            if (string.IsNullOrWhiteSpace(action.Id.Value) || !actionIds.Add(action.Id.Value))
            {
                issues.Add(Error("BLD_ACTION_ID_DUP", "Action identity must be unique and non-empty.", action.Id.Value));
                continue;
            }

            if (string.IsNullOrWhiteSpace(action.Label))
            {
                issues.Add(Error("BLD_ACTION_LABEL_EMPTY", "Action label is empty.", action.Id.Value));
            }

            try
            {
                action.EnsureHardwareFree();
            }
            catch (InvalidOperationException ex)
            {
                issues.Add(Error("BLD_ACTION_HID", ex.Message, action.Id.Value));
            }

            if (!string.IsNullOrWhiteSpace(action.FunctionId))
            {
                if (!functionIds.Add(action.FunctionId))
                {
                    issues.Add(Error(
                        "BLD_ACTION_FUNCTION_DUP",
                        $"Duplicate FunctionId '{action.FunctionId}'.",
                        action.Id.Value));
                }
            }

            if (action.Kind is BuilderActionKind.NavigatePage or BuilderActionKind.OpenSubPage)
            {
                if (action.TargetPageId is null || string.IsNullOrWhiteSpace(action.TargetPageId.Value.Value))
                {
                    issues.Add(Error(
                        "BLD_ACTION_TARGET_PAGE_MISSING",
                        "Navigate/OpenSubPage action requires TargetPageId.",
                        action.Id.Value));
                }
                else
                {
                    referencedPageIds.Add(action.TargetPageId.Value.Value);
                }

                if (!string.IsNullOrWhiteSpace(action.PageActionId))
                {
                    issues.Add(Error(
                        "BLD_ACTION_NAV_HAS_PAGE_ACTION",
                        "Navigation actions must not declare PageActionId.",
                        action.Id.Value));
                }
            }

            if (action.Kind == BuilderActionKind.OpenSubPage)
            {
                if (action.TargetSubPageId is null || string.IsNullOrWhiteSpace(action.TargetSubPageId.Value.Value))
                {
                    issues.Add(Error(
                        "BLD_ACTION_TARGET_SUBPAGE_MISSING",
                        "OpenSubPage action requires TargetSubPageId.",
                        action.Id.Value));
                }
            }

            if (action.Kind is BuilderActionKind.GoBack or BuilderActionKind.GoParent
                or BuilderActionKind.Next or BuilderActionKind.Previous
                or BuilderActionKind.GoHome)
            {
                if (action.TargetPageId is { } unexpectedPage && !string.IsNullOrWhiteSpace(unexpectedPage.Value))
                {
                    issues.Add(Error(
                        "BLD_ACTION_TARGET_UNEXPECTED",
                        $"{action.Kind} must not declare TargetPageId.",
                        action.Id.Value));
                }

                if (!string.IsNullOrWhiteSpace(action.PageActionId))
                {
                    issues.Add(Error(
                        "BLD_ACTION_CHROME_HAS_PAGE_ACTION",
                        $"{action.Kind} must not declare PageActionId.",
                        action.Id.Value));
                }
            }

            if (action.Kind is BuilderActionKind.Direct or BuilderActionKind.Option)
            {
                if (action.TargetPageId is { } localPage && !string.IsNullOrWhiteSpace(localPage.Value))
                {
                    issues.Add(Error(
                        "BLD_ACTION_LOCAL_HAS_TARGET",
                        "Local Direct/Option actions must not declare a navigation target.",
                        action.Id.Value));
                }

                if (!string.IsNullOrWhiteSpace(action.FunctionId)
                    && string.IsNullOrWhiteSpace(action.PageActionId))
                {
                    issues.Add(Error(
                        "BLD_ACTION_RUNTIME_IMPL_MISSING",
                        "Direct/Option actions with FunctionId require PageActionId (Runtime invoke token).",
                        action.Id.Value));
                }

                if (!string.IsNullOrWhiteSpace(action.PageActionId) && !pageActionIds.Add(action.PageActionId))
                {
                    issues.Add(Error(
                        "BLD_ACTION_PAGE_ACTION_DUP",
                        $"Duplicate PageActionId '{action.PageActionId}'.",
                        action.Id.Value));
                }
            }

            foreach (var pair in action.EffectiveParameters)
            {
                if (string.IsNullOrWhiteSpace(pair.Key))
                {
                    issues.Add(Error(
                        "BLD_ACTION_PARAM_INVALID",
                        "Action parameter keys must be non-empty.",
                        action.Id.Value));
                }
            }

            if (action.TargetPageId is { } pageTarget && !string.IsNullOrWhiteSpace(pageTarget.Value))
            {
                referencedPageIds.Add(pageTarget.Value);
            }
        }
    }

    private static void ValidatePages(
        BuilderDefinition definition,
        HashSet<string> pageIds,
        HashSet<string> actionIds,
        HashSet<string> allSubPageIds,
        List<BuilderValidationIssue> issues)
    {
        var runtimeKeys = new HashSet<MfdPageKey>();

        foreach (var page in definition.Pages)
        {
            if (string.IsNullOrWhiteSpace(page.Id.Value) || !pageIds.Add(page.Id.Value))
            {
                issues.Add(Error("BLD_PAGE_ID_DUP", "Page identity must be unique and non-empty.", page.Id.Value));
                continue;
            }

            if (string.IsNullOrWhiteSpace(page.Title))
            {
                issues.Add(Error("BLD_PAGE_TITLE_EMPTY", "Page title is empty.", page.Id.Value));
            }

            if (page.RuntimePageKey is { } runtimeKey && !runtimeKeys.Add(runtimeKey))
            {
                issues.Add(Error(
                    "BLD_PAGE_RUNTIME_KEY_DUP",
                    $"Runtime page key '{runtimeKey}' is assigned to more than one Builder page.",
                    page.Id.Value));
            }

            var zoneIds = new HashSet<string>(StringComparer.Ordinal);
            ValidateZones(page.EffectiveContentZones, page.Id.Value, zoneIds, issues);
            ValidateWidgets(page.EffectiveWidgets, page.Id.Value, zoneIds, issues);
            ValidateOsbSlots(page.EffectiveOsbSlots, page.Id.Value, actionIds, issues);

            if (page.DefaultSubPageId is { } defaultSub
                && page.EffectiveSubPages.All(s =>
                    !string.Equals(s.Id.Value, defaultSub.Value, StringComparison.Ordinal)))
            {
                issues.Add(Error(
                    "BLD_DEFAULT_SUBPAGE_MISSING",
                    "DefaultSubPageId does not exist on this page.",
                    page.Id.Value));
            }

            var subIds = new HashSet<string>(StringComparer.Ordinal);
            foreach (var sub in page.EffectiveSubPages)
            {
                if (string.IsNullOrWhiteSpace(sub.Id.Value) || !subIds.Add(sub.Id.Value))
                {
                    issues.Add(Error(
                        "BLD_SUBPAGE_ID_DUP",
                        "Sub-page identity must be unique within its parent.",
                        sub.Id.Value));
                    continue;
                }

                if (!allSubPageIds.Add(sub.Id.Value))
                {
                    issues.Add(Error(
                        "BLD_SUBPAGE_ID_GLOBAL_DUP",
                        "Sub-page identity must be unique across the definition.",
                        sub.Id.Value));
                }

                if (!string.Equals(sub.ParentPageId.Value, page.Id.Value, StringComparison.Ordinal))
                {
                    issues.Add(Error(
                        "BLD_SUBPAGE_PARENT_MISMATCH",
                        "Sub-page ParentPageId does not match its containing page.",
                        sub.Id.Value));
                }

                if (string.IsNullOrWhiteSpace(sub.Title))
                {
                    issues.Add(Error("BLD_SUBPAGE_TITLE_EMPTY", "Sub-page title is empty.", sub.Id.Value));
                }

                var subZones = new HashSet<string>(StringComparer.Ordinal);
                ValidateZones(sub.EffectiveContentZones, sub.Id.Value, subZones, issues);
                ValidateWidgets(sub.EffectiveWidgets, sub.Id.Value, subZones, issues);
                ValidateOsbSlots(sub.EffectiveOsbSlots, sub.Id.Value, actionIds, issues);
            }
        }
    }

    private static void ValidateZones(
        IReadOnlyList<BuilderContentZoneDefinition> zones,
        string ownerId,
        HashSet<string> zoneIds,
        List<BuilderValidationIssue> issues)
    {
        foreach (var zone in zones)
        {
            if (string.IsNullOrWhiteSpace(zone.Id.Value) || !zoneIds.Add(zone.Id.Value))
            {
                issues.Add(Error(
                    "BLD_ZONE_ID_DUP",
                    $"Content zone identity must be unique within '{ownerId}'.",
                    zone.Id.Value));
            }

            if (string.IsNullOrWhiteSpace(zone.DisplayName))
            {
                issues.Add(Error("BLD_ZONE_NAME_EMPTY", "Content zone display name is empty.", zone.Id.Value));
            }
        }
    }

    private static void ValidateWidgets(
        IReadOnlyList<BuilderWidgetDefinition> widgets,
        string ownerId,
        HashSet<string> zoneIds,
        List<BuilderValidationIssue> issues)
    {
        var widgetIds = new HashSet<string>(StringComparer.Ordinal);
        foreach (var widget in widgets)
        {
            if (string.IsNullOrWhiteSpace(widget.Id.Value) || !widgetIds.Add(widget.Id.Value))
            {
                issues.Add(Error(
                    "BLD_WIDGET_ID_DUP",
                    $"Widget identity must be unique within '{ownerId}'.",
                    widget.Id.Value));
            }

            if (!zoneIds.Contains(widget.ZoneId.Value))
            {
                issues.Add(Error(
                    "BLD_WIDGET_ZONE_MISSING",
                    $"Widget references unknown content zone '{widget.ZoneId.Value}'.",
                    widget.Id.Value));
            }

            if (string.IsNullOrWhiteSpace(widget.DisplayName))
            {
                issues.Add(Error("BLD_WIDGET_NAME_EMPTY", "Widget display name is empty.", widget.Id.Value));
            }
        }
    }

    private static void ValidateOsbSlots(
        IReadOnlyList<BuilderOsbSlotDefinition> slots,
        string ownerId,
        HashSet<string> actionIds,
        List<BuilderValidationIssue> issues)
    {
        var slotIds = new HashSet<string>(StringComparer.Ordinal);
        var edgeIndex = new HashSet<(BuilderOsbEdge Edge, int Index)>();

        foreach (var slot in slots)
        {
            if (string.IsNullOrWhiteSpace(slot.Id.Value) || !slotIds.Add(slot.Id.Value))
            {
                issues.Add(Error(
                    "BLD_OSB_ID_DUP",
                    $"OSB slot identity must be unique within '{ownerId}'.",
                    slot.Id.Value));
            }

            if (slot.Index is < 1 or > 9)
            {
                issues.Add(Error(
                    "BLD_OSB_INDEX_RANGE",
                    "OSB slot index must be in 1..9.",
                    slot.Id.Value));
            }

            if (!edgeIndex.Add((slot.Edge, slot.Index)))
            {
                issues.Add(Error(
                    "BLD_OSB_EDGE_INDEX_DUP",
                    $"Duplicate OSB binding for {slot.Edge}{slot.Index} on '{ownerId}'.",
                    slot.Id.Value));
            }

            if (slot.IsEnabled && string.IsNullOrWhiteSpace(slot.Title))
            {
                issues.Add(Error(
                    "BLD_OSB_TITLE_EMPTY",
                    "Enabled OSB slot must declare a title.",
                    slot.Id.Value));
            }

            if (slot.ActionId is { } actionId)
            {
                if (string.IsNullOrWhiteSpace(actionId.Value))
                {
                    issues.Add(Error("BLD_OSB_ACTION_EMPTY", "OSB ActionId is empty.", slot.Id.Value));
                }
                else if (!actionIds.Contains(actionId.Value))
                {
                    issues.Add(Error(
                        "BLD_OSB_ACTION_MISSING",
                        $"OSB slot references unknown action '{actionId.Value}'.",
                        slot.Id.Value));
                }
            }
            else if (slot.IsEnabled)
            {
                issues.Add(Error(
                    "BLD_OSB_ACTION_REQUIRED",
                    "Enabled OSB slot must reference an action.",
                    slot.Id.Value));
            }
        }
    }

    private static BuilderValidationIssue Error(string code, string message, string? targetId = null) =>
        new(ValidationSeverity.Error, code, message, targetId);
}
