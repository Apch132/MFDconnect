using MFDConnect.Shared.Contracts;
using MFDConnect.Shared.Models.Keymap;

namespace MFDConnect.Core.Keymap;

/// <summary>
/// Loads Keymap definitions from an optional store with deterministic embedded fallback.
/// Persistence DTOs never leave the store adapter; Runtime never reads the JSON file directly.
/// </summary>
public sealed class StoreBackedKeymapDefinitionSource : IKeymapDefinitionSource, IKeymapLoadDiagnostics
{
    private readonly IKeymapDefinitionStore? _store;
    private readonly IKeymapDefinitionValidator _validator;
    private readonly Func<KeymapDefinition> _fallbackFactory;
    private readonly object _gate = new();
    private KeymapLoadDiagnostics _diagnostics;

    public StoreBackedKeymapDefinitionSource(
        IKeymapDefinitionValidator validator,
        IKeymapDefinitionStore? store = null,
        Func<KeymapDefinition>? fallbackFactory = null)
    {
        _validator = validator ?? throw new ArgumentNullException(nameof(validator));
        _store = store;
        _fallbackFactory = fallbackFactory ?? DefaultKeymapDefinitionFactory.Create;
        _diagnostics = CreateBootstrapDiagnostics(store?.FilePath);
    }

    public KeymapLoadDiagnostics Current
    {
        get
        {
            lock (_gate)
            {
                return _diagnostics;
            }
        }
    }

    public KeymapDefinition Load()
    {
        if (_store is null)
        {
            var embedded = _fallbackFactory();
            SetDiagnostics(
                KeymapDefinitionSourceKind.EmbeddedFallback,
                embedded,
                KeymapDefinitionStoreLoadStatus.NotFound,
                storeExists: false,
                reason: "No Keymap definition store registered; using embedded default.",
                storePath: null);
            return embedded;
        }

        KeymapDefinitionStoreLoadResult load;
        try
        {
            load = _store.LoadAsync().GetAwaiter().GetResult();
        }
        catch (Exception ex)
        {
            var embedded = _fallbackFactory();
            SetDiagnostics(
                KeymapDefinitionSourceKind.Recovery,
                embedded,
                KeymapDefinitionStoreLoadStatus.Corrupted,
                storeExists: _store.Exists(),
                reason: $"Store load threw: {ex.Message}",
                storePath: _store.FilePath,
                recoveryTriggered: true,
                recoveryReason: ex.Message);
            return embedded;
        }

        if (load.Status == KeymapDefinitionStoreLoadStatus.Loaded && load.Definition is not null)
        {
            var validation = _validator.Validate(load.Definition);
            if (validation.IsValid)
            {
                SetDiagnostics(
                    KeymapDefinitionSourceKind.Persisted,
                    load.Definition,
                    KeymapDefinitionStoreLoadStatus.Loaded,
                    storeExists: true,
                    reason: null,
                    storePath: _store.FilePath,
                    validation: validation);
                return load.Definition;
            }

            var fallbackInvalid = _fallbackFactory();
            SetDiagnostics(
                KeymapDefinitionSourceKind.Recovery,
                fallbackInvalid,
                KeymapDefinitionStoreLoadStatus.Invalid,
                storeExists: true,
                reason: $"Persisted Keymap failed validation ({validation.ErrorCount} error(s)).",
                storePath: _store.FilePath,
                validation: _validator.Validate(fallbackInvalid),
                recoveryTriggered: true,
                recoveryReason: $"Validation rejected persisted document ({validation.ErrorCount} error(s)).",
                backupPath: load.BackupPath);
            return fallbackInvalid;
        }

        var fallback = _fallbackFactory();
        var isRecovery = load.Status is KeymapDefinitionStoreLoadStatus.Corrupted
            or KeymapDefinitionStoreLoadStatus.Invalid
            || load.RecoveryTriggered;
        var source = isRecovery
            ? KeymapDefinitionSourceKind.Recovery
            : KeymapDefinitionSourceKind.EmbeddedFallback;

        var reason = load.Status switch
        {
            KeymapDefinitionStoreLoadStatus.NotFound =>
                load.Message ?? "Keymap definition file absent; using embedded default.",
            KeymapDefinitionStoreLoadStatus.Corrupted =>
                load.Message ?? "Keymap definition file corrupted; using embedded default.",
            KeymapDefinitionStoreLoadStatus.UnknownVersion =>
                load.Message ?? "Keymap schemaVersion incompatible; using embedded default.",
            KeymapDefinitionStoreLoadStatus.Invalid =>
                load.Message ?? "Keymap definition invalid; using embedded default.",
            _ => load.Message ?? $"Keymap store status {load.Status}; using embedded default.",
        };

        SetDiagnostics(
            source,
            fallback,
            load.Status,
            storeExists: _store.Exists(),
            reason: reason,
            storePath: _store.FilePath,
            documentVersionOverride: load.DocumentVersion,
            recoveryTriggered: isRecovery,
            recoveryReason: isRecovery ? reason : null,
            backupPath: load.BackupPath);
        return fallback;
    }

    internal void PublishOperationDiagnostics(
        KeymapLoadDiagnostics snapshot)
    {
        lock (_gate)
        {
            _diagnostics = snapshot;
        }
    }

    private void SetDiagnostics(
        KeymapDefinitionSourceKind source,
        KeymapDefinition definition,
        KeymapDefinitionStoreLoadStatus storeStatus,
        bool storeExists,
        string? reason,
        string? storePath,
        KeymapValidationResult? validation = null,
        int? documentVersionOverride = null,
        bool recoveryTriggered = false,
        string? recoveryReason = null,
        string? backupPath = null,
        KeymapDefinitionStoreSaveStatus saveStatus = KeymapDefinitionStoreSaveStatus.NotAttempted,
        KeymapDefinitionStoreResetStatus resetStatus = KeymapDefinitionStoreResetStatus.NotAttempted)
    {
        var resolvedValidation = validation ?? _validator.Validate(definition);
        var snapshot = KeymapDiagnosticsFactory.Create(
            source,
            definition,
            storeStatus,
            storeExists,
            storePath,
            resolvedValidation,
            source is KeymapDefinitionSourceKind.EmbeddedFallback or KeymapDefinitionSourceKind.Recovery
                ? reason
                : null,
            documentVersionOverride,
            recoveryTriggered,
            recoveryReason,
            backupPath,
            saveStatus,
            resetStatus);

        lock (_gate)
        {
            _diagnostics = snapshot;
        }
    }

    private static KeymapLoadDiagnostics CreateBootstrapDiagnostics(string? storePath) =>
        KeymapDiagnosticsFactory.Create(
            KeymapDefinitionSourceKind.EmbeddedFallback,
            definition: null,
            KeymapDefinitionStoreLoadStatus.NotFound,
            storeExists: false,
            storePath,
            validation: KeymapValidationResult.Valid,
            fallbackReason: "Source not loaded yet.");
}
