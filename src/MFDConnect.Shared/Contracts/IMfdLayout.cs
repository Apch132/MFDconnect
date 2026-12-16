using MFDConnect.Shared.Models.Keymap;
using MFDConnect.Shared.Models.Layout;

namespace MFDConnect.Shared.Contracts;

/// <summary>Loads an MFD layout definition (embedded default or store-backed).</summary>
public interface IMfdLayoutDefinitionSource
{
    MfdLayoutDefinition Load();
}

/// <summary>Structural validation for MFD layout definitions.</summary>
public interface IMfdLayoutDefinitionValidator
{
    MfdLayoutValidationResult Validate(MfdLayoutDefinition definition);
}

/// <summary>
/// Persistence adapter for MFD layout definitions.
/// Owns disk I/O only — never projects Runtime Keymaps.
/// </summary>
public interface IMfdLayoutDefinitionStore
{
    string FilePath { get; }

    bool Exists();

    Task<MfdLayoutStoreLoadResult> LoadAsync(CancellationToken cancellationToken = default);

    Task<MfdLayoutStoreSaveResult> SaveAsync(
        MfdLayoutDefinition definition,
        CancellationToken cancellationToken = default);

    Task<MfdLayoutStoreResetResult> ResetAsync(CancellationToken cancellationToken = default);
}

/// <summary>Validated layout persistence operations (save · reset-to-embedded).</summary>
public interface IMfdLayoutDefinitionPersistence
{
    Task<MfdLayoutStoreSaveResult> SaveAsync(
        MfdLayoutDefinition definition,
        CancellationToken cancellationToken = default);

    Task<MfdLayoutStoreResetResult> ResetAsync(CancellationToken cancellationToken = default);

    MfdLayoutDiagnostics Diagnostics { get; }
}

/// <summary>Optional diagnostics surface exposed by store-backed layout sources.</summary>
public interface IMfdLayoutLoadDiagnostics
{
    MfdLayoutDiagnostics Current { get; }
}

/// <summary>Official page → sub-page → function catalogue.</summary>
public interface IMfdLayoutPageCatalog
{
    MfdLayoutPageCatalog Catalog { get; }

    IReadOnlyList<MfdLayoutFunctionCatalogEntry> GetFunctionsForPage(
        string pageId,
        string? subPageId = null);

    bool IsFunctionAllowed(string pageId, string functionId, string? subPageId = null);
}

/// <summary>
/// Projects an official <see cref="MfdLayoutDefinition"/> into a Runtime <see cref="KeymapDefinition"/>.
/// Runtime consumers remain unaware of the layout origin.
/// </summary>
public interface IMfdLayoutProjector
{
    KeymapDefinition Project(MfdLayoutDefinition layout);
}

/// <summary>Migrates a 013.4 Keymap profile document into an MFD layout (best-effort, no loss when possible).</summary>
public interface IMfdLayoutKeymapMigrator
{
    MfdLayoutMigrationResult Migrate(KeymapDefinition keymap);
}

/// <summary>
/// Official Launcher layout service: page/function placement · learn-by-press location ·
/// persist layout · project Keymap Runtime · migrate 013.4 profiles.
/// Does not edit Keymap as the user model — Keymap is a projection.
/// </summary>
public interface IMfdLayoutService
{
    MfdLayoutDefinition Current { get; }

    MfdLayoutDiagnostics Diagnostics { get; }

    MfdLayoutCaptureSessionState? ActiveSession { get; }

    bool IsSessionActive { get; }

    event EventHandler? DiagnosticsChanged;

    /// <summary>Functions allowed for the selected page (never a global dump).</summary>
    IReadOnlyList<MfdLayoutFunctionCatalogEntry> GetFunctionsForPage(
        string pageId,
        string? subPageId = null);

    /// <summary>Level 1 — assign one main page to a physical input.</summary>
    Task<MfdLayoutResult> AssignPageToPhysicalInputAsync(
        string pageId,
        PhysicalInputId physicalInputId,
        CancellationToken cancellationToken = default);

    /// <summary>Level 2 — assign a page-scoped function to a physical input.</summary>
    Task<MfdLayoutResult> AssignFunctionToPhysicalInputAsync(
        string pageId,
        string functionId,
        PhysicalInputId physicalInputId,
        string? subPageId = null,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Learn-by-press: function/page already known — capture only selects the physical location.
    /// Virtual MFD click and hardware press resolve to the same <see cref="PhysicalInputId"/>.
    /// </summary>
    MfdLayoutResult BeginLocationCapture(
        MfdLayoutCaptureTargetKind targetKind,
        string? pageId = null,
        string? functionId = null,
        string? subPageId = null,
        TimeSpan? timeout = null,
        bool replaceExistingSession = false);

    MfdLayoutResult CapturePhysicalInput(PhysicalInputId physicalInputId);

    Task<MfdLayoutResult> ConfirmCaptureAsync(CancellationToken cancellationToken = default);

    MfdLayoutResult CancelCapture(string? reason = null);

    Task<MfdLayoutResult> UnassignPhysicalInputAsync(
        PhysicalInputId physicalInputId,
        MfdLayoutAssignmentKind? kind = null,
        string? pageId = null,
        CancellationToken cancellationToken = default);

    /// <summary>Persist current layout, project Keymap, reload Runtime.</summary>
    Task<MfdLayoutResult> ApplyAsync(CancellationToken cancellationToken = default);

    Task<MfdLayoutResult> ResetToDefaultAsync(CancellationToken cancellationToken = default);

    /// <summary>Convert a 013.4 Keymap into layout, persist, project, reload.</summary>
    Task<MfdLayoutResult> MigrateFromKeymapAsync(
        KeymapDefinition? keymap = null,
        CancellationToken cancellationToken = default);

    /// <summary>Reload layout from store (with embedded / migration fallback).</summary>
    MfdLayoutResult Reload();
}

/// <summary>Outcome of a Keymap → Layout migration.</summary>
public sealed record MfdLayoutMigrationResult(
    bool Succeeded,
    MfdLayoutDefinition? Layout,
    string Summary,
    int NavigationMigrated,
    int PagesMigrated,
    int FunctionsMigrated,
    int Skipped,
    IReadOnlyList<string> Warnings)
{
    public IReadOnlyList<string> EffectiveWarnings =>
        Warnings ?? Array.Empty<string>();
}
