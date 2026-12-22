using MFDConnect.Shared.Contracts;
using MFDConnect.Shared.Models.Builder;

namespace MFDConnect.Core.Builder;

/// <summary>
/// Loads Builder definitions from an optional store with deterministic embedded fallback.
/// Persistence DTOs never leave the store adapter.
/// </summary>
public sealed class StoreBackedBuilderDefinitionSource : IBuilderDefinitionSource, IBuilderLoadDiagnostics
{
    private readonly IBuilderDefinitionStore? _store;
    private readonly IBuilderDefinitionValidator _validator;
    private readonly Func<BuilderDefinition> _fallbackFactory;
    private readonly object _gate = new();
    private BuilderLoadDiagnostics _diagnostics;

    public StoreBackedBuilderDefinitionSource(
        IBuilderDefinitionValidator validator,
        IBuilderDefinitionStore? store = null,
        Func<BuilderDefinition>? fallbackFactory = null)
    {
        _validator = validator ?? throw new ArgumentNullException(nameof(validator));
        _store = store;
        _fallbackFactory = fallbackFactory ?? DefaultBuilderDefinitionFactory.Create;
        _diagnostics = CreateFallbackDiagnostics(
            BuilderDefinitionStoreLoadStatus.NotFound,
            storeExists: false,
            reason: "Source not loaded yet.",
            storePath: store?.FilePath);
    }

    public BuilderLoadDiagnostics Current
    {
        get
        {
            lock (_gate)
            {
                return _diagnostics;
            }
        }
    }

    public BuilderDefinition Load()
    {
        if (_store is null)
        {
            var embedded = _fallbackFactory();
            SetDiagnostics(
                BuilderDefinitionSourceKind.EmbeddedFallback,
                embedded,
                BuilderDefinitionStoreLoadStatus.NotFound,
                storeExists: false,
                reason: "No Builder definition store registered; using embedded catalogue.",
                storePath: null);
            return embedded;
        }

        BuilderDefinitionStoreLoadResult load;
        try
        {
            load = _store.LoadAsync().GetAwaiter().GetResult();
        }
        catch (Exception ex)
        {
            var embedded = _fallbackFactory();
            SetDiagnostics(
                BuilderDefinitionSourceKind.EmbeddedFallback,
                embedded,
                BuilderDefinitionStoreLoadStatus.Corrupted,
                storeExists: _store.Exists(),
                reason: $"Store load threw: {ex.Message}",
                storePath: _store.FilePath);
            return embedded;
        }

        if (load.Status == BuilderDefinitionStoreLoadStatus.Loaded && load.Definition is not null)
        {
            var candidate = HudFlirBindings.Upgrade(
                EngineBindings.Upgrade(MFDConnect.Core.Layout.RadarProfiles.Upgrade(load.Definition)));
            var validation = _validator.Validate(candidate);
            if (validation.IsValid)
            {
                SetDiagnostics(
                    BuilderDefinitionSourceKind.Persisted,
                    candidate,
                    BuilderDefinitionStoreLoadStatus.Loaded,
                    storeExists: true,
                    reason: null,
                    storePath: _store.FilePath,
                    validationErrorCount: validation.ErrorCount,
                    report: validation.Report);
                return candidate;
            }

            var fallbackInvalid = _fallbackFactory();
            var fallbackValidation = _validator.Validate(fallbackInvalid);
            SetDiagnostics(
                BuilderDefinitionSourceKind.EmbeddedFallback,
                fallbackInvalid,
                BuilderDefinitionStoreLoadStatus.Invalid,
                storeExists: true,
                reason: $"Persisted Builder failed validation ({validation.ErrorCount} error(s)).",
                storePath: _store.FilePath,
                validationErrorCount: validation.ErrorCount,
                report: fallbackValidation.Report);
            return fallbackInvalid;
        }

        var fallback = _fallbackFactory();
        var reason = load.Status switch
        {
            BuilderDefinitionStoreLoadStatus.NotFound =>
                load.Message ?? "Builder definition file absent; using embedded catalogue.",
            BuilderDefinitionStoreLoadStatus.Corrupted =>
                load.Message ?? "Builder definition file corrupted; using embedded catalogue.",
            BuilderDefinitionStoreLoadStatus.UnknownVersion =>
                load.Message ?? "Builder documentVersion incompatible; using embedded catalogue.",
            BuilderDefinitionStoreLoadStatus.Invalid =>
                load.Message ?? "Builder definition invalid; using embedded catalogue.",
            _ => load.Message ?? $"Builder store status {load.Status}; using embedded catalogue.",
        };

        SetDiagnostics(
            BuilderDefinitionSourceKind.EmbeddedFallback,
            fallback,
            load.Status,
            storeExists: _store.Exists(),
            reason: reason,
            storePath: _store.FilePath,
            documentVersionOverride: load.DocumentVersion);
        return fallback;
    }

    private void SetDiagnostics(
        BuilderDefinitionSourceKind source,
        BuilderDefinition definition,
        BuilderDefinitionStoreLoadStatus storeStatus,
        bool storeExists,
        string? reason,
        string? storePath,
        int? validationErrorCount = null,
        int? documentVersionOverride = null,
        BuilderValidationReport? report = null)
    {
        var snapshot = BuilderDiagnosticsFactory.Create(
            source,
            definition,
            storeStatus,
            storeExists,
            storePath,
            validationErrorCount ?? 0,
            source == BuilderDefinitionSourceKind.EmbeddedFallback ? reason : null,
            documentVersionOverride,
            report);

        lock (_gate)
        {
            _diagnostics = snapshot;
        }
    }

    private static BuilderLoadDiagnostics CreateFallbackDiagnostics(
        BuilderDefinitionStoreLoadStatus status,
        bool storeExists,
        string reason,
        string? storePath) =>
        BuilderDiagnosticsFactory.Create(
            BuilderDefinitionSourceKind.EmbeddedFallback,
            definition: null,
            status,
            storeExists,
            storePath,
            validationErrorCount: 0,
            fallbackReason: reason);
}
