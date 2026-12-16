using MFDConnect.Shared.Models.Builder;

namespace MFDConnect.Core.Builder;

/// <summary>Builds <see cref="BuilderLoadDiagnostics"/> snapshots with validation + projection counters.</summary>
internal static class BuilderDiagnosticsFactory
{
    public static BuilderLoadDiagnostics Create(
        BuilderDefinitionSourceKind source,
        BuilderDefinition? definition,
        BuilderDefinitionStoreLoadStatus storeStatus,
        bool storeExists,
        string? storePath,
        int validationErrorCount,
        string? fallbackReason,
        int? documentVersionOverride = null,
        BuilderValidationReport? report = null)
    {
        var actions = definition?.Actions ?? Array.Empty<BuilderActionDefinition>();
        var migrated = actions.Count(a =>
            !string.IsNullOrWhiteSpace(a.FunctionId)
            && BuilderMigratedNavigationRoutes.IsMigrated(a.FunctionId!));

        var projection = ComputeProjectionCounts(definition);
        var hybridPages = report?.HybridPages
            ?? projection.HybridIds
            ?? Array.Empty<string>();
        var hybridCount = report?.Statistics.HybridPageCount ?? projection.Hybrid;
        var fullyCount = report is null
            ? projection.FullyProjected
            : Math.Max(0, (definition?.Pages.Count(p => p.RuntimePageKey is not null) ?? 0) - hybridCount);

        var status = report?.Status
            ?? (validationErrorCount > 0
                ? BuilderValidationStatus.Invalid
                : BuilderValidationStatus.Valid);
        var errorCount = report?.Statistics.ErrorCount ?? validationErrorCount;
        var warningCount = report?.Statistics.WarningCount ?? 0;

        return new BuilderLoadDiagnostics(
            ActiveSource: source,
            DocumentVersion: documentVersionOverride
                ?? definition?.SchemaVersion
                ?? BuilderDefinition.CurrentSchemaVersion,
            LoadedAtUtc: DateTimeOffset.UtcNow,
            PageCount: definition?.Pages.Count ?? 0,
            ValidationErrorCount: validationErrorCount,
            LastFallbackReason: fallbackReason,
            StoreStatus: storeStatus,
            StoreExists: storeExists,
            StorePath: storePath,
            ActionCount: actions.Count,
            MigratedActionCount: migrated,
            TemporaryGatewayCount: BuilderTemporaryGateways.Count,
            FullyProjectedPageCount: fullyCount,
            HybridPageCount: hybridCount,
            ValidationStatus: status,
            WarningCount: warningCount,
            ErrorCount: errorCount,
            UnreachablePages: report?.UnreachablePages ?? Array.Empty<string>(),
            OrphanSubPages: report?.OrphanSubPages ?? Array.Empty<string>(),
            HybridPages: hybridPages,
            OrphanFunctionIds: report?.OrphanFunctionIds ?? Array.Empty<string>());
    }

    private static (int FullyProjected, int Hybrid, IReadOnlyList<string> HybridIds) ComputeProjectionCounts(
        BuilderDefinition? definition)
    {
        if (definition is null)
        {
            return (0, 0, Array.Empty<string>());
        }

        var actionsById = definition.Actions.ToDictionary(a => a.Id.Value, StringComparer.Ordinal);
        var fully = 0;
        var hybridIds = new List<string>();

        foreach (var page in definition.Pages)
        {
            if (page.RuntimePageKey is null)
            {
                continue;
            }

            if (IsFullyProjectedPage(page.EffectiveOsbSlots, actionsById))
            {
                fully++;
            }
            else
            {
                hybridIds.Add(page.Id.Value);
            }
        }

        return (fully, hybridIds.Count, hybridIds);
    }

    private static bool IsFullyProjectedPage(
        IReadOnlyList<BuilderOsbSlotDefinition> slots,
        IReadOnlyDictionary<string, BuilderActionDefinition> actionsById)
    {
        foreach (var slot in slots)
        {
            if (slot.ActionId is not { } actionId)
            {
                continue;
            }

            if (!actionsById.TryGetValue(actionId.Value, out var action))
            {
                return false;
            }

            if (action.Kind is BuilderActionKind.Direct or BuilderActionKind.Option)
            {
                if (string.IsNullOrWhiteSpace(action.FunctionId)
                    || string.IsNullOrWhiteSpace(action.PageActionId))
                {
                    return false;
                }
            }
        }

        return true;
    }
}
