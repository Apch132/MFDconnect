namespace MFDConnect.Shared.Models.Builder;

/// <summary>
/// Diagnostics snapshot for the Builder load pipeline (store → validate → project).
/// Integrates with existing Diagnostics contracts — no dedicated UI required.
/// </summary>
public sealed record BuilderLoadDiagnostics(
    BuilderDefinitionSourceKind ActiveSource,
    int DocumentVersion,
    DateTimeOffset LoadedAtUtc,
    int PageCount,
    int ValidationErrorCount,
    string? LastFallbackReason,
    BuilderDefinitionStoreLoadStatus StoreStatus,
    bool StoreExists,
    string? StorePath,
    int ActionCount = 0,
    int MigratedActionCount = 0,
    int TemporaryGatewayCount = 0,
    int FullyProjectedPageCount = 0,
    int HybridPageCount = 0,
    BuilderValidationStatus ValidationStatus = BuilderValidationStatus.Valid,
    int WarningCount = 0,
    int ErrorCount = 0,
    IReadOnlyList<string>? UnreachablePages = null,
    IReadOnlyList<string>? OrphanSubPages = null,
    IReadOnlyList<string>? HybridPages = null,
    IReadOnlyList<string>? OrphanFunctionIds = null)
{
    public IReadOnlyList<string> EffectiveUnreachablePages =>
        UnreachablePages ?? Array.Empty<string>();

    public IReadOnlyList<string> EffectiveOrphanSubPages =>
        OrphanSubPages ?? Array.Empty<string>();

    public IReadOnlyList<string> EffectiveHybridPages =>
        HybridPages ?? Array.Empty<string>();

    public IReadOnlyList<string> EffectiveOrphanFunctionIds =>
        OrphanFunctionIds ?? Array.Empty<string>();

    public string ActiveSourceLabel => ActiveSource switch
    {
        BuilderDefinitionSourceKind.Persisted => "persisted",
        BuilderDefinitionSourceKind.EmbeddedFallback => "embedded fallback",
        _ => ActiveSource.ToString(),
    };

    public string Summary =>
        $"Builder source={ActiveSourceLabel}; documentVersion={DocumentVersion}; pages={PageCount}; " +
        $"actions={ActionCount}; migrated={MigratedActionCount}; gateways={TemporaryGatewayCount}; " +
        $"fullyProjected={FullyProjectedPageCount}; hybrid={HybridPageCount}; " +
        $"validationStatus={ValidationStatus}; errors={ErrorCount}; warnings={WarningCount}; " +
        $"unreachable={EffectiveUnreachablePages.Count}; orphanSubPages={EffectiveOrphanSubPages.Count}; " +
        $"orphanFunctionIds={EffectiveOrphanFunctionIds.Count}; " +
        $"validationErrors={ValidationErrorCount}; store={StoreStatus}" +
        (string.IsNullOrWhiteSpace(LastFallbackReason) ? string.Empty : $"; fallback={LastFallbackReason}");
}

/// <summary>Result of <see cref="Contracts.IBuilderDefinitionStore.LoadAsync"/>.</summary>
public sealed record BuilderDefinitionStoreLoadResult(
    BuilderDefinitionStoreLoadStatus Status,
    BuilderDefinition? Definition,
    int? DocumentVersion = null,
    string? Message = null)
{
    public static BuilderDefinitionStoreLoadResult Loaded(BuilderDefinition definition, int documentVersion) =>
        new(BuilderDefinitionStoreLoadStatus.Loaded, definition, documentVersion);

    public static BuilderDefinitionStoreLoadResult NotFound(string? message = null) =>
        new(
            BuilderDefinitionStoreLoadStatus.NotFound,
            null,
            Message: message ?? "Builder definition file not found.");

    public static BuilderDefinitionStoreLoadResult Corrupted(string message) =>
        new(BuilderDefinitionStoreLoadStatus.Corrupted, null, Message: message);

    public static BuilderDefinitionStoreLoadResult UnknownVersion(int documentVersion) =>
        new(
            BuilderDefinitionStoreLoadStatus.UnknownVersion,
            null,
            documentVersion,
            $"Unsupported Builder documentVersion {documentVersion} (supported: {BuilderDefinition.CurrentSchemaVersion}).");

    public static BuilderDefinitionStoreLoadResult Invalid(string message, int? documentVersion = null) =>
        new(BuilderDefinitionStoreLoadStatus.Invalid, null, documentVersion, message);
}
