using MFDConnect.Shared.Contracts;
using MFDConnect.Shared.Models.Keymap;

namespace MFDConnect.Core.Keymap;

/// <summary>
/// Runtime Keymap service: load · validate · expose the active profile.
/// Invalid definitions fall back to the embedded catalogue.
/// </summary>
public sealed class KeymapRuntimeService : IKeymapRuntimeService
{
    private readonly IKeymapDefinitionSource _source;
    private readonly IKeymapDefinitionValidator _validator;
    private readonly IKeymapLoadDiagnostics? _sourceDiagnostics;
    private readonly object _gate = new();

    private KeymapDefinition _definition = null!;
    private KeymapValidationResult _validation = KeymapValidationResult.Valid;
    private KeymapLoadDiagnostics _diagnostics = null!;
    private bool _isLoaded;

    public KeymapRuntimeService(
        IKeymapDefinitionSource source,
        IKeymapDefinitionValidator validator)
    {
        _source = source ?? throw new ArgumentNullException(nameof(source));
        _validator = validator ?? throw new ArgumentNullException(nameof(validator));
        _sourceDiagnostics = source as IKeymapLoadDiagnostics;
        Reload();
    }

    public bool IsLoaded
    {
        get
        {
            lock (_gate)
            {
                return _isLoaded;
            }
        }
    }

    public KeymapDefinition Definition
    {
        get
        {
            lock (_gate)
            {
                return _definition;
            }
        }
    }

    public KeymapValidationResult Validation
    {
        get
        {
            lock (_gate)
            {
                return _validation;
            }
        }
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

    public KeymapProfile ActiveProfile
    {
        get
        {
            lock (_gate)
            {
                return _definition.RequireActiveProfile();
            }
        }
    }

    public KeymapValidationResult Reload()
    {
        lock (_gate)
        {
            KeymapDefinition loaded;
            string? fallbackReason = null;
            var sourceKind = KeymapDefinitionSourceKind.Persisted;

            try
            {
                loaded = _source.Load();
            }
            catch (Exception ex)
            {
                loaded = DefaultKeymapDefinitionFactory.Create();
                fallbackReason = $"Source load failed: {ex.Message}";
                sourceKind = KeymapDefinitionSourceKind.EmbeddedFallback;
            }

            var validation = _validator.Validate(loaded);
            if (!validation.IsValid)
            {
                loaded = DefaultKeymapDefinitionFactory.Create();
                validation = _validator.Validate(loaded);
                fallbackReason ??= "Definition failed validation.";
                sourceKind = KeymapDefinitionSourceKind.EmbeddedFallback;
            }

            CommitLoaded(loaded, validation, fallbackReason, sourceKind);
            return validation;
        }
    }

    public bool TryApplyDefinition(KeymapDefinition definition, out KeymapValidationResult validation)
    {
        ArgumentNullException.ThrowIfNull(definition);

        lock (_gate)
        {
            validation = _validator.Validate(definition);
            if (!validation.IsValid)
            {
                return false;
            }

            var previous = _diagnostics;
            _definition = definition;
            _validation = validation;
            _isLoaded = true;
            _diagnostics = KeymapDiagnosticsFactory.Create(
                previous?.ActiveSource ?? KeymapDefinitionSourceKind.EmbeddedFallback,
                definition,
                previous?.StoreStatus ?? KeymapDefinitionStoreLoadStatus.NotFound,
                previous?.StoreExists ?? false,
                previous?.StorePath,
                validation,
                fallbackReason: null,
                recoveryTriggered: previous?.RecoveryTriggered ?? false,
                recoveryReason: previous?.RecoveryReason,
                backupPath: previous?.BackupPath,
                saveStatus: previous?.SaveStatus ?? KeymapDefinitionStoreSaveStatus.NotAttempted,
                resetStatus: previous?.ResetStatus ?? KeymapDefinitionStoreResetStatus.NotAttempted);
            return true;
        }
    }

    private void CommitLoaded(
        KeymapDefinition loaded,
        KeymapValidationResult validation,
        string? fallbackReason,
        KeymapDefinitionSourceKind sourceKind)
    {
        var sourceDiagnostics = _sourceDiagnostics?.Current;
        if (sourceDiagnostics is not null && fallbackReason is null)
        {
            _definition = loaded;
            _validation = validation;
            _isLoaded = true;
            _diagnostics = EnrichFromSource(sourceDiagnostics, loaded, validation);
            return;
        }

        if (_source is InMemoryKeymapDefinitionSource && fallbackReason is null)
        {
            sourceKind = KeymapDefinitionSourceKind.EmbeddedFallback;
        }

        _definition = loaded;
        _validation = validation;
        _isLoaded = true;
        _diagnostics = KeymapDiagnosticsFactory.Create(
            sourceKind,
            loaded,
            sourceDiagnostics?.StoreStatus ?? KeymapDefinitionStoreLoadStatus.NotFound,
            sourceDiagnostics?.StoreExists ?? false,
            sourceDiagnostics?.StorePath,
            validation,
            fallbackReason,
            recoveryTriggered: sourceDiagnostics?.RecoveryTriggered ?? false,
            recoveryReason: sourceDiagnostics?.RecoveryReason,
            backupPath: sourceDiagnostics?.BackupPath,
            saveStatus: sourceDiagnostics?.SaveStatus ?? KeymapDefinitionStoreSaveStatus.NotAttempted,
            resetStatus: sourceDiagnostics?.ResetStatus ?? KeymapDefinitionStoreResetStatus.NotAttempted);
    }

    private static KeymapLoadDiagnostics EnrichFromSource(
        KeymapLoadDiagnostics sourceDiagnostics,
        KeymapDefinition definition,
        KeymapValidationResult validation)
    {
        var profile = definition.TryGetActiveProfile(out var active) ? active : null;
        var bindingCount = profile?.Bindings.Count ?? 0;
        var enabled = profile?.Bindings.Count(b => b.IsEnabled) ?? 0;
        var unresolved = bindingCount - enabled;
        var conflicts = validation.Issues.Count(i => i.Code is "KMP_BINDING_DUP" or "KMP_PRIORITY_CONFLICT");
        var fallbacks = profile?.Bindings.Count(b =>
            b.Origin is KeymapBindingOrigin.Fallback or KeymapBindingOrigin.Migration) ?? 0;
        if (!string.IsNullOrWhiteSpace(sourceDiagnostics.LastFallbackReason)
            || sourceDiagnostics.RecoveryTriggered)
        {
            fallbacks++;
        }

        return sourceDiagnostics with
        {
            ActiveProfileId = profile?.Id.Value ?? sourceDiagnostics.ActiveProfileId,
            BindingCount = bindingCount,
            ResolvedBindingCount = enabled,
            UnresolvedBindingCount = Math.Max(0, unresolved),
            ConflictCount = conflicts,
            FallbackCount = fallbacks,
            SchemaVersion = definition.SchemaVersion,
            ValidationStatus = validation.Status,
            ErrorCount = validation.ErrorCount,
            WarningCount = validation.WarningCount,
            LoadedAtUtc = DateTimeOffset.UtcNow,
        };
    }
}
