using MFDConnect.Shared.Contracts;
using MFDConnect.Shared.Models.Layout;

namespace MFDConnect.Core.Layout;

/// <summary>
/// Validated layout persistence: refuse invalid documents, reset to embedded default.
/// </summary>
public sealed class MfdLayoutDefinitionPersistenceService : IMfdLayoutDefinitionPersistence
{
    private readonly IMfdLayoutDefinitionStore? _store;
    private readonly IMfdLayoutDefinitionValidator _validator;
    private readonly Func<MfdLayoutDefinition> _fallbackFactory;
    private readonly StoreBackedMfdLayoutDefinitionSource? _source;
    private readonly object _gate = new();
    private MfdLayoutDiagnostics _diagnostics;

    public MfdLayoutDefinitionPersistenceService(
        IMfdLayoutDefinitionValidator validator,
        IMfdLayoutDefinitionStore? store = null,
        StoreBackedMfdLayoutDefinitionSource? source = null,
        Func<MfdLayoutDefinition>? fallbackFactory = null)
    {
        _validator = validator ?? throw new ArgumentNullException(nameof(validator));
        _store = store;
        _source = source;
        _fallbackFactory = fallbackFactory ?? DefaultMfdLayoutDefinitionFactory.Create;
        _diagnostics = _source?.Current
            ?? MfdLayoutDiagnosticsFactory.Create(
                MfdLayoutSourceKind.EmbeddedFallback,
                definition: null,
                MfdLayoutStoreLoadStatus.NotFound,
                storeExists: store?.Exists() ?? false,
                storePath: store?.FilePath,
                validation: MfdLayoutValidationResult.Valid,
                fallbackReason: store is null
                    ? "No MFD layout store registered."
                    : "Layout persistence service ready.");
    }

    public MfdLayoutDiagnostics Diagnostics
    {
        get
        {
            lock (_gate)
            {
                return _diagnostics;
            }
        }
    }

    public async Task<MfdLayoutStoreSaveResult> SaveAsync(
        MfdLayoutDefinition definition,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(definition);
        cancellationToken.ThrowIfCancellationRequested();

        if (_store is null)
        {
            return MfdLayoutStoreSaveResult.Failed("No MFD layout definition store registered.");
        }

        var validation = _validator.Validate(definition);
        if (!validation.IsValid)
        {
            var rejected = MfdLayoutStoreSaveResult.RejectedInvalid(
                $"MFD layout rejected ({validation.ErrorCount} blocking error(s)).",
                validation.ErrorCount,
                validation.WarningCount);
            Publish(
                MfdLayoutDiagnosticsFactory.Create(
                    MfdLayoutSourceKind.Persisted,
                    definition,
                    MfdLayoutStoreLoadStatus.Invalid,
                    storeExists: _store.Exists(),
                    storePath: _store.FilePath,
                    validation: validation,
                    fallbackReason: rejected.Message,
                    saveStatus: MfdLayoutStoreSaveStatus.RejectedInvalid));
            return rejected;
        }

        MfdLayoutStoreSaveResult result;
        try
        {
            result = await _store.SaveAsync(definition, cancellationToken).ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            result = MfdLayoutStoreSaveResult.Failed($"Unable to save MFD layout: {ex.Message}");
        }

        Publish(
            MfdLayoutDiagnosticsFactory.Create(
                result.Succeeded
                    ? MfdLayoutSourceKind.Persisted
                    : MfdLayoutSourceKind.EmbeddedFallback,
                definition,
                result.Succeeded
                    ? MfdLayoutStoreLoadStatus.Loaded
                    : MfdLayoutStoreLoadStatus.Invalid,
                storeExists: _store.Exists(),
                storePath: _store.FilePath,
                validation: validation,
                fallbackReason: result.Succeeded ? null : result.Message,
                saveStatus: result.Status,
                backupPath: result.BackupPath));

        return result;
    }

    public async Task<MfdLayoutStoreResetResult> ResetAsync(
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        if (_store is null)
        {
            return MfdLayoutStoreResetResult.Failed("No MFD layout definition store registered.");
        }

        MfdLayoutStoreResetResult clearResult;
        try
        {
            clearResult = await _store.ResetAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            return MfdLayoutStoreResetResult.Failed($"Unable to reset MFD layout store: {ex.Message}");
        }

        if (!clearResult.Succeeded)
        {
            return clearResult;
        }

        var embedded = _fallbackFactory();
        var save = await SaveAsync(embedded, cancellationToken).ConfigureAwait(false);
        if (!save.Succeeded)
        {
            return MfdLayoutStoreResetResult.Failed(save.Message ?? "Unable to write embedded layout.");
        }

        Publish(
            MfdLayoutDiagnosticsFactory.Create(
                MfdLayoutSourceKind.EmbeddedFallback,
                embedded,
                MfdLayoutStoreLoadStatus.Loaded,
                storeExists: true,
                storePath: _store.FilePath,
                validation: _validator.Validate(embedded),
                resetStatus: MfdLayoutStoreResetStatus.Succeeded,
                saveStatus: save.Status,
                backupPath: clearResult.BackupPath));

        return MfdLayoutStoreResetResult.Ok(embedded, backupPath: clearResult.BackupPath);
    }

    private void Publish(MfdLayoutDiagnostics diagnostics)
    {
        lock (_gate)
        {
            _diagnostics = diagnostics;
        }

        _source?.Publish(diagnostics);
    }
}
