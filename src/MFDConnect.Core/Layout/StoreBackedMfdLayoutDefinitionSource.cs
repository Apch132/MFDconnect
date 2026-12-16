using MFDConnect.Core.Keymap;
using MFDConnect.Shared.Contracts;
using MFDConnect.Shared.Models.Keymap;
using MFDConnect.Shared.Models.Layout;

namespace MFDConnect.Core.Layout;

/// <summary>
/// Loads layout from the user store with embedded fallback (and optional Keymap migration hook).
/// </summary>
public sealed class StoreBackedMfdLayoutDefinitionSource : IMfdLayoutDefinitionSource, IMfdLayoutLoadDiagnostics
{
    private readonly IMfdLayoutDefinitionValidator _validator;
    private readonly IMfdLayoutDefinitionStore? _store;
    private readonly Func<MfdLayoutDefinition> _fallbackFactory;
    private readonly IMfdLayoutKeymapMigrator? _migrator;
    private readonly Func<KeymapDefinition?>? _legacyKeymapLoader;
    private readonly object _gate = new();
    private MfdLayoutDiagnostics _current;

    public StoreBackedMfdLayoutDefinitionSource(
        IMfdLayoutDefinitionValidator validator,
        IMfdLayoutDefinitionStore? store = null,
        Func<MfdLayoutDefinition>? fallbackFactory = null,
        IMfdLayoutKeymapMigrator? migrator = null,
        Func<KeymapDefinition?>? legacyKeymapLoader = null)
    {
        _validator = validator ?? throw new ArgumentNullException(nameof(validator));
        _store = store;
        _fallbackFactory = fallbackFactory ?? DefaultMfdLayoutDefinitionFactory.Create;
        _migrator = migrator;
        _legacyKeymapLoader = legacyKeymapLoader;
        _current = MfdLayoutDiagnosticsFactory.Create(
            MfdLayoutSourceKind.EmbeddedFallback,
            definition: null,
            MfdLayoutStoreLoadStatus.NotFound,
            storeExists: store?.Exists() ?? false,
            storePath: store?.FilePath,
            validation: MfdLayoutValidationResult.Valid,
            fallbackReason: "Layout source not loaded yet.");
    }

    public MfdLayoutDiagnostics Current
    {
        get
        {
            lock (_gate)
            {
                return _current;
            }
        }
    }

    public void Publish(MfdLayoutDiagnostics diagnostics)
    {
        lock (_gate)
        {
            _current = diagnostics;
        }
    }

    public MfdLayoutDefinition Load()
    {
        if (_store is null)
        {
            var embedded = _fallbackFactory();
            var validation = _validator.Validate(embedded);
            Publish(
                MfdLayoutDiagnosticsFactory.Create(
                    MfdLayoutSourceKind.EmbeddedFallback,
                    embedded,
                    MfdLayoutStoreLoadStatus.NotFound,
                    storeExists: false,
                    storePath: null,
                    validation: validation,
                    fallbackReason: "No MFD layout store registered."));
            return embedded;
        }

        MfdLayoutStoreLoadResult load;
        try
        {
            load = _store.LoadAsync().GetAwaiter().GetResult();
        }
        catch (Exception ex)
        {
            return Fallback(
                MfdLayoutSourceKind.Recovery,
                MfdLayoutStoreLoadStatus.Corrupted,
                $"Unable to load MFD layout: {ex.Message}",
                recoveryTriggered: true,
                recoveryReason: ex.Message);
        }

        if (load.Status == MfdLayoutStoreLoadStatus.Loaded && load.Definition is not null)
        {
            var candidate = MFDConnect.Core.Layout.RadarProfiles.Upgrade(load.Definition);
            var validation = _validator.Validate(candidate);
            if (validation.IsValid || candidate.FunctionAssignments.Where(f => f.PageId == "page.weather")
                .GroupBy(f => (f.PhysicalInputId, f.SubPageId)).Any(g => g.Count() > 1) &&
                load.Definition.FunctionAssignments.Any(f => f.PageId == "page.environment") &&
                !ReferenceEquals(candidate, load.Definition))
            {
                Publish(
                    MfdLayoutDiagnosticsFactory.Create(
                        MfdLayoutSourceKind.Persisted,
                        candidate,
                        MfdLayoutStoreLoadStatus.Loaded,
                        storeExists: true,
                        storePath: _store.FilePath,
                        validation: validation, migrationApplied: !ReferenceEquals(candidate, load.Definition),
                        migrationSummary: validation.IsValid ? null : "WX / ENV conflict. Original profile retained. Resolve duplicate OSB before saving."));
                return candidate;
            }

            return Fallback(
                MfdLayoutSourceKind.Recovery,
                MfdLayoutStoreLoadStatus.Invalid,
                $"Persisted layout invalid ({validation.ErrorCount} error(s)).",
                recoveryTriggered: true,
                recoveryReason: validation.Issues.FirstOrDefault()?.Message);
        }

        if (load.Status == MfdLayoutStoreLoadStatus.NotFound)
        {
            var migrated = TryMigrateFromLegacyKeymap();
            if (migrated is not null)
            {
                return migrated;
            }

            return Fallback(
                MfdLayoutSourceKind.EmbeddedFallback,
                MfdLayoutStoreLoadStatus.NotFound,
                "No persisted MFD layout — using embedded default.");
        }

        return Fallback(
            MfdLayoutSourceKind.Recovery,
            load.Status,
            load.Message ?? "Unable to load MFD layout.",
            recoveryTriggered: load.RecoveryTriggered,
            recoveryReason: load.Message,
            backupPath: load.BackupPath);
    }

    private MfdLayoutDefinition? TryMigrateFromLegacyKeymap()
    {
        if (_migrator is null || _legacyKeymapLoader is null)
        {
            return null;
        }

        KeymapDefinition? keymap;
        try
        {
            keymap = _legacyKeymapLoader();
        }
        catch
        {
            return null;
        }

        if (keymap is null)
        {
            return null;
        }

        // Only migrate user profiles — embedded default alone is not a migration source.
        if (!keymap.TryGetActiveProfile(out var profile)
            || string.Equals(profile.Id.Value, DefaultKeymapDefinitionFactory.ProfileStableId, StringComparison.OrdinalIgnoreCase))
        {
            return null;
        }

        var migration = _migrator.Migrate(keymap);
        if (!migration.Succeeded || migration.Layout is null)
        {
            return null;
        }

        var validation = _validator.Validate(migration.Layout);
        if (!validation.IsValid)
        {
            return null;
        }

        try
        {
            _ = _store!.SaveAsync(migration.Layout).GetAwaiter().GetResult();
        }
        catch
        {
            // Still return migrated layout in-memory even if save fails.
        }

        Publish(
            MfdLayoutDiagnosticsFactory.Create(
                MfdLayoutSourceKind.Migrated,
                migration.Layout,
                MfdLayoutStoreLoadStatus.Loaded,
                storeExists: _store!.Exists(),
                storePath: _store.FilePath,
                validation: validation,
                migrationApplied: true,
                migrationSummary: migration.Summary));

        return migration.Layout;
    }

    private MfdLayoutDefinition Fallback(
        MfdLayoutSourceKind source,
        MfdLayoutStoreLoadStatus storeStatus,
        string reason,
        bool recoveryTriggered = false,
        string? recoveryReason = null,
        string? backupPath = null)
    {
        var embedded = _fallbackFactory();
        var validation = _validator.Validate(embedded);
        Publish(
            MfdLayoutDiagnosticsFactory.Create(
                source,
                embedded,
                storeStatus,
                storeExists: _store?.Exists() ?? false,
                storePath: _store?.FilePath,
                validation: validation,
                fallbackReason: reason,
                recoveryTriggered: recoveryTriggered,
                recoveryReason: recoveryReason,
                backupPath: backupPath));
        return embedded;
    }
}
