namespace MFDConnect.Core.Builder;

/// <summary>
/// Explicit temporary gateways still outside full Builder ownership (frozen 012.5).
/// Each entry must remain documented until removed (Keymap 013 / residual cleanup).
/// </summary>
public static class BuilderTemporaryGateways
{
    /// <summary>Removed in 012.3 — UI chrome consumes <c>IBuilderRuntimeCatalog</c> OSB surfaces exclusively.</summary>
    public const string RemovedLegacyForPageUiSurfaces =
        "REMOVED 012.3: IMfdPageActionCatalog.ForPage — no longer consumed by Runtime UI OSB chrome.";

    public const string LegacyTryResolveFallback =
        "IMfdPageActionCatalog.TryResolveFunction — residual fallback for non-migrated / unbound local actions.";

    public const string ReservedDiagnosticsPage =
        "mfd.page.diagnostics — reserved route; not declared in Builder catalogue / not rendered.";

    public const string UnboundLocalActionsWithoutFunctionId =
        "Local Builder actions without FunctionId (e.g. settings.display, checklist.open, hud.refresh) — still dual-listed on legacy ForPage for tests / residual invoke.";

    public const string VisibilityFeaturePredicatesDeferred =
        "Feature/Profile visibility predicates evaluate as visible until a session-context evaluator lands.";

    /// <summary>Active temporary gateways (removed entries are not counted).</summary>
    public static IReadOnlyList<string> All { get; } =
    [
        LegacyTryResolveFallback,
        ReservedDiagnosticsPage,
        UnboundLocalActionsWithoutFunctionId,
        VisibilityFeaturePredicatesDeferred,
    ];

    public static IReadOnlyList<string> Removed { get; } =
    [
        RemovedLegacyForPageUiSurfaces,
    ];

    public static int Count => All.Count;
}
