using MFDConnect.Shared.Models.Keymap;

namespace MFDConnect.Shared.Contracts;

/// <summary>Loads a Keymap definition document (embedded default or store-backed).</summary>
public interface IKeymapDefinitionSource
{
    KeymapDefinition Load();
}

/// <summary>Structural validation for Keymap definitions.</summary>
public interface IKeymapDefinitionValidator
{
    KeymapValidationResult Validate(KeymapDefinition definition);
}

/// <summary>
/// Persistence adapter for Keymap definitions.
/// Owns disk I/O only — never resolves Runtime bindings or dispatches actions.
/// </summary>
public interface IKeymapDefinitionStore
{
    /// <summary>Documented on-disk path (typically under LocalAppData\MFDConnect).</summary>
    string FilePath { get; }

    bool Exists();

    Task<KeymapDefinitionStoreLoadResult> LoadAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// Atomically persists a domain definition. No secrets permitted in the document.
    /// Does not validate domain rules — callers should validate first.
    /// </summary>
    Task<KeymapDefinitionStoreSaveResult> SaveAsync(
        KeymapDefinition definition,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Archives (when present) and removes the persisted document.
    /// Does not write the embedded default — use <see cref="IKeymapDefinitionPersistence"/>.
    /// </summary>
    Task<KeymapDefinitionStoreResetResult> ResetAsync(CancellationToken cancellationToken = default);
}

/// <summary>
/// Validated Keymap persistence operations (save · reset-to-embedded).
/// After 013.6 freeze, product writes go through <see cref="IMfdLayoutService"/> projection;
/// this API remains the Runtime artefact sink (and residual 013.4 assignment path).
/// Runtime consumers still load exclusively via <see cref="IKeymapDefinitionSource"/>.
/// </summary>
public interface IKeymapDefinitionPersistence
{
    Task<KeymapDefinitionStoreSaveResult> SaveAsync(
        KeymapDefinition definition,
        CancellationToken cancellationToken = default);

    /// <summary>Archives the user file (if any) and restores the official embedded default on disk.</summary>
    Task<KeymapDefinitionStoreResetResult> ResetAsync(CancellationToken cancellationToken = default);

    KeymapLoadDiagnostics Diagnostics { get; }
}

/// <summary>
/// Resolves a physical input to a Builder FunctionId.
/// Does not invoke pages, UI components, or Hardware SDK types.
/// </summary>
public interface IKeymapResolver
{
    KeymapResolutionResult Resolve(
        PhysicalInputId physicalInputId,
        string? activePageId = null,
        string? activeSubPageId = null);

    KeymapResolutionResult Resolve(
        KeymapDefinition definition,
        PhysicalInputId physicalInputId,
        string? activePageId = null,
        string? activeSubPageId = null);
}

/// <summary>
/// Runtime Keymap service: load · validate · expose the active profile.
/// Never exposes an invalid definition to consumers — falls back to the embedded catalogue.
/// </summary>
public interface IKeymapRuntimeService
{
    bool IsLoaded { get; }

    KeymapDefinition Definition { get; }

    KeymapValidationResult Validation { get; }

    KeymapLoadDiagnostics Diagnostics { get; }

    KeymapProfile ActiveProfile { get; }

    /// <summary>Reload from the configured source and re-validate (with embedded fallback).</summary>
    KeymapValidationResult Reload();

    /// <summary>
    /// Apply a validated in-memory definition without reading the store.
    /// Used by the Runtime Profile Manager for controlled replace / profile switch.
    /// Rejects invalid definitions — previous state is left unchanged.
    /// </summary>
    bool TryApplyDefinition(KeymapDefinition definition, out KeymapValidationResult validation);
}

/// <summary>
/// Runtime Profile Manager: activate · replace · reload the active Keymap profile.
/// Launcher orchestrates selection; Runtime applies. No UI · no Learn-by-Press.
/// </summary>
public interface IKeymapRuntimeProfileManager
{
    bool IsReady { get; }

    bool IsShutdown { get; }

    KeymapProfileId ActiveProfileId { get; }

    KeymapProfile ActiveProfile { get; }

    KeymapRuntimeProfileDiagnostics Diagnostics { get; }

    event EventHandler<KeymapProfileLifecycleEventArgs>? ProfileChanged;

    event EventHandler<KeymapProfileLifecycleEventArgs>? ProfileReloaded;

    event EventHandler<KeymapProfileLifecycleEventArgs>? ReloadFailed;

    event EventHandler<KeymapProfileLifecycleEventArgs>? FallbackActivated;

    IReadOnlyList<KeymapProfile> ListProfiles();

    /// <summary>Activate a profile already present in the loaded definition. Rolls back on failure.</summary>
    KeymapProfileActivationResult ActivateProfile(KeymapProfileId profileId);

    /// <summary>Replace the in-memory definition after validation. Rolls back on failure.</summary>
    KeymapProfileActivationResult ReplaceDefinition(KeymapDefinition definition);

    /// <summary>Reload from the definition source and rebuild caches. Rolls back on hard failure.</summary>
    KeymapProfileActivationResult ReloadActiveProfile();

    /// <summary>Invalidate caches and stop accepting profile changes until a successful reload.</summary>
    void Shutdown();
}

/// <summary>
/// Runtime catalogue projected exclusively from a validated Keymap definition.
/// Consumers obtain FunctionIds only — never page or UI wiring.
/// </summary>
public interface IKeymapRuntimeCatalog
{
    bool IsReady { get; }

    string ActiveProfileId { get; }

    IReadOnlyList<PhysicalInputDescriptor> PhysicalInputs { get; }

    IReadOnlyList<KeymapBinding> Bindings { get; }

    KeymapLoadDiagnostics Diagnostics { get; }

    bool TryGetBinding(PhysicalInputId physicalInputId, out KeymapBinding binding);

    KeymapResolutionResult Resolve(
        PhysicalInputId physicalInputId,
        string? activePageId = null,
        string? activeSubPageId = null);
}

/// <summary>Optional diagnostics surface exposed by store-backed Keymap sources.</summary>
public interface IKeymapLoadDiagnostics
{
    KeymapLoadDiagnostics Current { get; }
}
