using MFDConnect.Shared.Models.Builder;
using MFDConnect.Shared.Models.Mfd;

namespace MFDConnect.Shared.Contracts;

/// <summary>Loads a Builder definition document (embedded default or store-backed).</summary>
public interface IBuilderDefinitionSource
{
    BuilderDefinition Load();
}

/// <summary>Structural + advanced coherence validation for Builder definitions.</summary>
public interface IBuilderDefinitionValidator
{
    BuilderValidationResult Validate(BuilderDefinition definition);
}

/// <summary>
/// Runtime Builder service: load · validate · expose definitions.
/// Runtime consumers must not invent a parallel page catalogue.
/// Never exposes an invalid definition to consumers — falls back to the embedded catalogue.
/// </summary>
public interface IBuilderRuntimeService
{
    bool IsLoaded { get; }

    BuilderDefinition Definition { get; }

    BuilderValidationResult Validation { get; }

    BuilderLoadDiagnostics Diagnostics { get; }

    IReadOnlyList<BuilderPageDefinition> Pages { get; }

    IReadOnlyList<BuilderActionDefinition> Actions { get; }

    bool TryGetPage(string pageId, out BuilderPageDefinition page);

    bool TryGetAction(string actionId, out BuilderActionDefinition action);

    bool TryGetSubPage(string pageId, string subPageId, out BuilderSubPageDefinition subPage);

    IReadOnlyList<BuilderOsbSlotDefinition> GetOsbSlots(string pageId, string? subPageId = null);

    /// <summary>Reload from the configured source / store and re-validate (with embedded fallback).</summary>
    BuilderValidationResult Reload();
}

/// <summary>
/// Runtime catalogue projected exclusively from validated Builder definitions.
/// Exposes OSB labels · actions · availability · visibility · state keys for migrated pages.
/// UI Runtime must consume this catalogue (and projected models) only — never legacy ForPage lists.
/// </summary>
public interface IBuilderRuntimeCatalog
{
    string RootPageId { get; }

    bool IsReady { get; }

    IReadOnlyList<BuilderRuntimePageView> Pages { get; }

    IReadOnlyList<BuilderRuntimeActionView> Actions { get; }

    /// <summary>Projection completeness (fully projected · hybrid · remaining gateways).</summary>
    BuilderRuntimeProjectionStats ProjectionStats { get; }

    bool TryGetPage(string pageId, out BuilderRuntimePageView page);

    bool TryGetPageByRuntimeKey(MfdPageKey runtimeKey, out BuilderRuntimePageView page);

    bool TryGetAction(string actionId, out BuilderRuntimeActionView action);

    bool TryGetActionByFunctionId(string functionId, out BuilderRuntimeActionView action);

    IReadOnlyList<BuilderRuntimeOsbView> GetOsbSlots(string pageId, string? subPageId = null);

    /// <summary>Actions bound to OSB slots on the page / sub-page (labels · availability · visibility).</summary>
    IReadOnlyList<BuilderRuntimeActionView> GetPageActions(string pageId, string? subPageId = null);

    /// <summary>
    /// Complete immutable OSB surface for UI chrome (labels · actions · visibility · availability · state · parameters).
    /// </summary>
    bool TryGetOsbSurface(string pageId, string? subPageId, out BuilderRuntimeOsbSurface surface);

    /// <summary>Same as <see cref="TryGetOsbSurface"/> resolved via Runtime page key.</summary>
    bool TryGetOsbSurfaceByRuntimeKey(MfdPageKey runtimeKey, string? subPageId, out BuilderRuntimeOsbSurface surface);
}
