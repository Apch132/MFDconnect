using MFDConnect.Shared.Contracts;
using MFDConnect.Shared.Models.Keymap;

namespace MFDConnect.Core.Keymap;

/// <summary>
/// Validated Keymap persistence: refuse invalid documents, reset to the official embedded default.
/// Does not mutate the embedded factory catalogue itself.
/// </summary>
public sealed class KeymapDefinitionPersistenceService : IKeymapDefinitionPersistence
{
    private readonly IKeymapDefinitionStore? _store;
    private readonly IKeymapDefinitionValidator _validator;
    private readonly Func<KeymapDefinition> _fallbackFactory;
    private readonly StoreBackedKeymapDefinitionSource? _source;
    private readonly object _gate = new();
    private KeymapLoadDiagnostics _diagnostics;

    public KeymapDefinitionPersistenceService(
        IKeymapDefinitionValidator validator,
        IKeymapDefinitionStore? store = null,
        StoreBackedKeymapDefinitionSource? source = null,
        Func<KeymapDefinition>? fallbackFactory = null)
    {
        _validator = validator ?? throw new ArgumentNullException(nameof(validator));
        _store = store;
        _source = source;
        _fallbackFactory = fallbackFactory ?? DefaultKeymapDefinitionFactory.Create;
        _diagnostics = _source?.Current
            ?? KeymapDiagnosticsFactory.Create(
                KeymapDefinitionSourceKind.EmbeddedFallback,
                definition: null,
                KeymapDefinitionStoreLoadStatus.NotFound,
                storeExists: store?.Exists() ?? false,
                storePath: store?.FilePath,
                validation: KeymapValidationResult.Valid,
                fallbackReason: store is null
                    ? "No Keymap store registered."
                    : "Persistence service ready.");
    }

    public KeymapLoadDiagnostics Diagnostics
    {
        get
        {
            lock (_gate)
            {
                return _diagnostics;
            }
        }
    }

    public async Task<KeymapDefinitionStoreSaveResult> SaveAsync(
        KeymapDefinition definition,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(definition);
        cancellationToken.ThrowIfCancellationRequested();

        if (_store is null)
        {
            return KeymapDefinitionStoreSaveResult.Failed("No Keymap definition store registered.");
        }

        var validation = _validator.Validate(definition);
        if (!validation.IsValid)
        {
            var rejected = KeymapDefinitionStoreSaveResult.RejectedInvalid(
                $"Keymap definition rejected ({validation.ErrorCount} blocking error(s)).",
                validation.ErrorCount,
                validation.WarningCount);
            Publish(
                KeymapDiagnosticsFactory.Create(
                    KeymapDefinitionSourceKind.Persisted,
                    definition,
                    KeymapDefinitionStoreLoadStatus.Invalid,
                    storeExists: _store.Exists(),
                    storePath: _store.FilePath,
                    validation: validation,
                    fallbackReason: rejected.Message,
                    saveStatus: KeymapDefinitionStoreSaveStatus.RejectedInvalid));
            return rejected;
        }

        KeymapDefinitionStoreSaveResult result;
        try
        {
            result = await _store.SaveAsync(definition, cancellationToken).ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            result = KeymapDefinitionStoreSaveResult.Failed($"Unable to save Keymap definition: {ex.Message}");
        }

        Publish(
            KeymapDiagnosticsFactory.Create(
                result.Succeeded
                    ? KeymapDefinitionSourceKind.Persisted
                    : KeymapDefinitionSourceKind.EmbeddedFallback,
                definition,
                result.Succeeded
                    ? KeymapDefinitionStoreLoadStatus.Loaded
                    : KeymapDefinitionStoreLoadStatus.Invalid,
                storeExists: _store.Exists(),
                storePath: _store.FilePath,
                validation: validation,
                fallbackReason: result.Succeeded ? null : result.Message,
                saveStatus: result.Status,
                backupPath: result.BackupPath));

        return result;
    }

    public async Task<KeymapDefinitionStoreResetResult> ResetAsync(
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        if (_store is null)
        {
            return KeymapDefinitionStoreResetResult.Failed("No Keymap definition store registered.");
        }

        try
        {
            var clear = await _store.ResetAsync(cancellationToken).ConfigureAwait(false);
            if (!clear.Succeeded)
            {
                Publish(
                    KeymapDiagnosticsFactory.Create(
                        KeymapDefinitionSourceKind.EmbeddedFallback,
                        definition: null,
                        KeymapDefinitionStoreLoadStatus.Corrupted,
                        storeExists: _store.Exists(),
                        storePath: _store.FilePath,
                        validation: KeymapValidationResult.Valid,
                        fallbackReason: clear.Message,
                        resetStatus: KeymapDefinitionStoreResetStatus.Failed,
                        backupPath: clear.BackupPath));
                return clear;
            }

            var embedded = _fallbackFactory();
            // Ensure reset always reactivates the official default profile.
            embedded = embedded with
            {
                ActiveProfileId = new KeymapProfileId(DefaultKeymapDefinitionFactory.ProfileStableId),
            };

            var validation = _validator.Validate(embedded);
            if (!validation.IsValid)
            {
                var failed = KeymapDefinitionStoreResetResult.Failed(
                    "Embedded Keymap default failed validation; user file was archived but default was not written.");
                Publish(
                    KeymapDiagnosticsFactory.Create(
                        KeymapDefinitionSourceKind.EmbeddedFallback,
                        embedded,
                        KeymapDefinitionStoreLoadStatus.Invalid,
                        storeExists: false,
                        storePath: _store.FilePath,
                        validation: validation,
                        fallbackReason: failed.Message,
                        resetStatus: KeymapDefinitionStoreResetStatus.Failed,
                        backupPath: clear.BackupPath));
                return failed;
            }

            var save = await _store.SaveAsync(embedded, cancellationToken).ConfigureAwait(false);
            if (!save.Succeeded)
            {
                var failed = KeymapDefinitionStoreResetResult.Failed(
                    save.Message ?? "Unable to write embedded Keymap default after reset.");
                Publish(
                    KeymapDiagnosticsFactory.Create(
                        KeymapDefinitionSourceKind.EmbeddedFallback,
                        embedded,
                        KeymapDefinitionStoreLoadStatus.Corrupted,
                        storeExists: _store.Exists(),
                        storePath: _store.FilePath,
                        validation: validation,
                        fallbackReason: failed.Message,
                        resetStatus: KeymapDefinitionStoreResetStatus.Failed,
                        backupPath: clear.BackupPath));
                return failed;
            }

            var ok = KeymapDefinitionStoreResetResult.Ok(
                embedded,
                "Keymap definition reset to embedded default.",
                clear.BackupPath);
            Publish(
                KeymapDiagnosticsFactory.Create(
                    KeymapDefinitionSourceKind.Persisted,
                    embedded,
                    KeymapDefinitionStoreLoadStatus.Loaded,
                    storeExists: true,
                    storePath: _store.FilePath,
                    validation: validation,
                    resetStatus: KeymapDefinitionStoreResetStatus.Succeeded,
                    saveStatus: KeymapDefinitionStoreSaveStatus.Succeeded,
                    backupPath: clear.BackupPath));
            return ok;
        }
        catch (Exception ex)
        {
            var failed = KeymapDefinitionStoreResetResult.Failed($"Unable to reset Keymap definition: {ex.Message}");
            Publish(
                KeymapDiagnosticsFactory.Create(
                    KeymapDefinitionSourceKind.EmbeddedFallback,
                    definition: null,
                    KeymapDefinitionStoreLoadStatus.Corrupted,
                    storeExists: _store.Exists(),
                    storePath: _store.FilePath,
                    validation: KeymapValidationResult.Valid,
                    fallbackReason: failed.Message,
                    resetStatus: KeymapDefinitionStoreResetStatus.Failed));
            return failed;
        }
    }

    private void Publish(KeymapLoadDiagnostics snapshot)
    {
        lock (_gate)
        {
            _diagnostics = snapshot;
        }

        _source?.PublishOperationDiagnostics(snapshot);
    }
}
