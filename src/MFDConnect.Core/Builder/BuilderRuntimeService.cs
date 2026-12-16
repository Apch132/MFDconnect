using MFDConnect.Shared.Contracts;
using MFDConnect.Shared.Models.Builder;

namespace MFDConnect.Core.Builder;

/// <summary>
/// Loads · validates · exposes Builder definitions for Runtime consumers.
/// Never surfaces an invalid definition — falls back to the embedded catalogue.
/// </summary>
public sealed class BuilderRuntimeService : IBuilderRuntimeService, IBuilderLoadDiagnostics
{
    private readonly IBuilderDefinitionSource _source;
    private readonly IBuilderDefinitionValidator _validator;
    private readonly IBuilderLoadDiagnostics? _sourceDiagnostics;
    private readonly object _gate = new();

    private BuilderDefinition _definition;
    private BuilderValidationResult _validation;
    private BuilderLoadDiagnostics _diagnostics;
    private Dictionary<string, BuilderPageDefinition> _pagesById;
    private Dictionary<string, BuilderActionDefinition> _actionsById;

    public BuilderRuntimeService(
        IBuilderDefinitionSource source,
        IBuilderDefinitionValidator validator)
    {
        _source = source ?? throw new ArgumentNullException(nameof(source));
        _validator = validator ?? throw new ArgumentNullException(nameof(validator));
        _sourceDiagnostics = source as IBuilderLoadDiagnostics;
        _definition = null!;
        _validation = BuilderValidationResult.Valid;
        _diagnostics = BuilderDiagnosticsFactory.Create(
            BuilderDefinitionSourceKind.EmbeddedFallback,
            definition: null,
            BuilderDefinitionStoreLoadStatus.NotFound,
            storeExists: false,
            storePath: null,
            validationErrorCount: 0,
            fallbackReason: "Not loaded.");
        _pagesById = new Dictionary<string, BuilderPageDefinition>(StringComparer.Ordinal);
        _actionsById = new Dictionary<string, BuilderActionDefinition>(StringComparer.Ordinal);
        Reload();
    }

    public bool IsLoaded => _validation.IsValid && _pagesById.Count > 0;

    public BuilderDefinition Definition
    {
        get
        {
            lock (_gate)
            {
                return _definition;
            }
        }
    }

    public BuilderValidationResult Validation
    {
        get
        {
            lock (_gate)
            {
                return _validation;
            }
        }
    }

    public BuilderLoadDiagnostics Diagnostics
    {
        get
        {
            lock (_gate)
            {
                return _diagnostics;
            }
        }
    }

    BuilderLoadDiagnostics IBuilderLoadDiagnostics.Current => Diagnostics;

    public IReadOnlyList<BuilderPageDefinition> Pages => Definition.Pages;

    public IReadOnlyList<BuilderActionDefinition> Actions => Definition.Actions;

    public bool TryGetPage(string pageId, out BuilderPageDefinition page)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(pageId);
        lock (_gate)
        {
            return _pagesById.TryGetValue(pageId, out page!);
        }
    }

    public bool TryGetAction(string actionId, out BuilderActionDefinition action)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(actionId);
        lock (_gate)
        {
            return _actionsById.TryGetValue(actionId, out action!);
        }
    }

    public bool TryGetSubPage(string pageId, string subPageId, out BuilderSubPageDefinition subPage)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(pageId);
        ArgumentException.ThrowIfNullOrWhiteSpace(subPageId);

        if (!TryGetPage(pageId, out var page))
        {
            subPage = null!;
            return false;
        }

        var match = page.EffectiveSubPages.FirstOrDefault(s =>
            string.Equals(s.Id.Value, subPageId, StringComparison.Ordinal));
        if (match is null)
        {
            subPage = null!;
            return false;
        }

        subPage = match;
        return true;
    }

    public IReadOnlyList<BuilderOsbSlotDefinition> GetOsbSlots(string pageId, string? subPageId = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(pageId);

        if (!TryGetPage(pageId, out var page))
        {
            return Array.Empty<BuilderOsbSlotDefinition>();
        }

        if (string.IsNullOrWhiteSpace(subPageId))
        {
            return page.EffectiveOsbSlots;
        }

        return TryGetSubPage(pageId, subPageId, out var sub)
            ? sub.EffectiveOsbSlots
            : Array.Empty<BuilderOsbSlotDefinition>();
    }

    public BuilderValidationResult Reload()
    {
        var loaded = _source.Load();
        var validation = _validator.Validate(loaded);
        var diagnostics = _sourceDiagnostics?.Current;

        if (!validation.IsValid)
        {
            var fallback = DefaultBuilderDefinitionFactory.Create();
            var fallbackValidation = _validator.Validate(fallback);
            var reason =
                diagnostics?.LastFallbackReason
                ?? $"Loaded Builder failed validation ({validation.ErrorCount} error(s)).";

            Commit(
                fallback,
                fallbackValidation,
                BuilderDiagnosticsFactory.Create(
                    BuilderDefinitionSourceKind.EmbeddedFallback,
                    fallback,
                    diagnostics?.StoreStatus ?? BuilderDefinitionStoreLoadStatus.Invalid,
                    diagnostics?.StoreExists ?? false,
                    diagnostics?.StorePath,
                    validation.ErrorCount,
                    reason,
                    report: fallbackValidation.Report));

            return fallbackValidation;
        }

        Commit(
            loaded,
            validation,
            diagnostics is null
                ? BuilderDiagnosticsFactory.Create(
                    BuilderDefinitionSourceKind.EmbeddedFallback,
                    loaded,
                    BuilderDefinitionStoreLoadStatus.NotFound,
                    storeExists: false,
                    storePath: null,
                    validationErrorCount: validation.ErrorCount,
                    fallbackReason: null,
                    report: validation.Report)
                : EnrichDiagnostics(diagnostics, loaded, validation));

        return validation;
    }

    private static BuilderLoadDiagnostics EnrichDiagnostics(
        BuilderLoadDiagnostics diagnostics,
        BuilderDefinition loaded,
        BuilderValidationResult validation) =>
        BuilderDiagnosticsFactory.Create(
            diagnostics.ActiveSource,
            loaded,
            diagnostics.StoreStatus,
            diagnostics.StoreExists,
            diagnostics.StorePath,
            validation.ErrorCount,
            diagnostics.LastFallbackReason,
            diagnostics.DocumentVersion,
            validation.Report);

    private void Commit(
        BuilderDefinition definition,
        BuilderValidationResult validation,
        BuilderLoadDiagnostics diagnostics)
    {
        var pages = definition.Pages.ToDictionary(p => p.Id.Value, StringComparer.Ordinal);
        var actions = definition.Actions.ToDictionary(a => a.Id.Value, StringComparer.Ordinal);

        lock (_gate)
        {
            _definition = definition;
            _validation = validation;
            _diagnostics = diagnostics;
            _pagesById = pages;
            _actionsById = actions;
        }
    }
}
