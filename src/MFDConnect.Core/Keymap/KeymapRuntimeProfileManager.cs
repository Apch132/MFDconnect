using MFDConnect.Shared.Contracts;
using MFDConnect.Shared.Models.Keymap;

namespace MFDConnect.Core.Keymap;

/// <summary>
/// Runtime Profile Manager (013.3): load · activate · replace · reload · rollback.
/// Launcher selects; Runtime applies. No UI · no Learn-by-Press · no binding editor.
/// </summary>
public sealed class KeymapRuntimeProfileManager : IKeymapRuntimeProfileManager
{
    private readonly IKeymapRuntimeService _runtime;
    private readonly IKeymapDefinitionValidator _validator;
    private readonly object _gate = new();

    private KeymapDefinition? _rollbackSnapshot;
    private KeymapRuntimeProfileDiagnostics _diagnostics = KeymapRuntimeProfileDiagnostics.Empty;
    private bool _shutdown;

    public KeymapRuntimeProfileManager(
        IKeymapRuntimeService runtime,
        IKeymapDefinitionValidator validator)
    {
        _runtime = runtime ?? throw new ArgumentNullException(nameof(runtime));
        _validator = validator ?? throw new ArgumentNullException(nameof(validator));
        InitializeFromRuntime();
    }

    public bool IsReady
    {
        get
        {
            lock (_gate)
            {
                return !_shutdown && _runtime.IsLoaded && _runtime.Validation.IsValid;
            }
        }
    }

    public bool IsShutdown
    {
        get
        {
            lock (_gate)
            {
                return _shutdown;
            }
        }
    }

    public KeymapProfileId ActiveProfileId
    {
        get
        {
            lock (_gate)
            {
                EnsureNotShutdown();
                return _runtime.Definition.ActiveProfileId;
            }
        }
    }

    public KeymapProfile ActiveProfile
    {
        get
        {
            lock (_gate)
            {
                EnsureNotShutdown();
                return _runtime.ActiveProfile;
            }
        }
    }

    public KeymapRuntimeProfileDiagnostics Diagnostics
    {
        get
        {
            lock (_gate)
            {
                return _diagnostics;
            }
        }
    }

    public event EventHandler<KeymapProfileLifecycleEventArgs>? ProfileChanged;

    public event EventHandler<KeymapProfileLifecycleEventArgs>? ProfileReloaded;

    public event EventHandler<KeymapProfileLifecycleEventArgs>? ReloadFailed;

    public event EventHandler<KeymapProfileLifecycleEventArgs>? FallbackActivated;

    public IReadOnlyList<KeymapProfile> ListProfiles()
    {
        lock (_gate)
        {
            EnsureNotShutdown();
            return _runtime.Definition.Profiles;
        }
    }

    public KeymapProfileActivationResult ActivateProfile(KeymapProfileId profileId)
    {
        if (string.IsNullOrWhiteSpace(profileId.Value))
        {
            return RejectLocked(
                KeymapProfileActivationStatus.RejectedAbsent,
                "Profile id is empty.");
        }

        lock (_gate)
        {
            if (_shutdown)
            {
                return RejectShutdown();
            }

            var previousId = _runtime.Definition.ActiveProfileId.Value;
            if (string.Equals(previousId, profileId.Value, StringComparison.OrdinalIgnoreCase))
            {
                var noop = KeymapProfileActivationResult.Ok(previousId, "Profile already active.");
                RefreshDiagnostics(
                    KeymapProfileCacheState.Ready,
                    noop.Status,
                    error: null,
                    fallbackActive: _diagnostics.FallbackActive);
                return noop;
            }

            KeymapProfile? target = null;
            foreach (var candidate in _runtime.Definition.Profiles)
            {
                if (candidate.Id.Equals(profileId))
                {
                    target = candidate;
                    break;
                }
            }

            if (target is null)
            {
                return RejectLocked(
                    KeymapProfileActivationStatus.RejectedAbsent,
                    $"Profile '{profileId.Value}' was not found in the loaded definition.",
                    previousId);
            }

            if (target.SchemaVersion != KeymapDefinition.CurrentSchemaVersion
                && target.SchemaVersion != _runtime.Definition.SchemaVersion)
            {
                return RejectLocked(
                    KeymapProfileActivationStatus.RejectedUnsupportedSchema,
                    $"Profile schema version {target.SchemaVersion} is not supported.",
                    previousId);
            }

            var candidateDefinition = _runtime.Definition with { ActiveProfileId = profileId };
            var preValidation = _validator.Validate(candidateDefinition);
            if (!preValidation.IsValid)
            {
                var status = ClassifyRejection(preValidation);
                return RejectLocked(
                    status,
                    $"Profile '{profileId.Value}' failed validation ({preValidation.ErrorCount} error(s)).",
                    previousId,
                    preValidation);
            }

            CaptureRollbackSnapshot();
            SetCacheState(KeymapProfileCacheState.Rebuilding);

            if (!_runtime.TryApplyDefinition(candidateDefinition, out var appliedValidation))
            {
                RollbackUnlocked("ActivateProfile validation rejected at apply.");
                var fail = KeymapProfileActivationResult.Rejected(
                    KeymapProfileActivationStatus.RolledBack,
                    $"Failed to activate profile '{profileId.Value}'; rolled back.",
                    _runtime.Definition.ActiveProfileId.Value,
                    appliedValidation,
                    rolledBack: true);
                Raise(ReloadFailed, KeymapProfileLifecycleKind.ReloadFailed, previousId, fail);
                return fail;
            }

            var ok = KeymapProfileActivationResult.Ok(profileId.Value, $"Active profile set to '{profileId.Value}'.");
            RefreshDiagnostics(KeymapProfileCacheState.Ready, ok.Status, error: null, fallbackActive: false);
            Raise(ProfileChanged, KeymapProfileLifecycleKind.ProfileChanged, previousId, ok);
            return ok;
        }
    }

    public KeymapProfileActivationResult ReplaceDefinition(KeymapDefinition definition)
    {
        ArgumentNullException.ThrowIfNull(definition);

        lock (_gate)
        {
            if (_shutdown)
            {
                return RejectShutdown();
            }

            var previousId = _runtime.IsLoaded ? _runtime.Definition.ActiveProfileId.Value : null;
            var preValidation = _validator.Validate(definition);
            if (!preValidation.IsValid)
            {
                var status = ClassifyRejection(preValidation);
                return RejectLocked(
                    status,
                    $"Replacement definition rejected ({preValidation.ErrorCount} error(s)).",
                    previousId,
                    preValidation);
            }

            CaptureRollbackSnapshot();
            SetCacheState(KeymapProfileCacheState.Rebuilding);

            if (!_runtime.TryApplyDefinition(definition, out var appliedValidation))
            {
                RollbackUnlocked("ReplaceDefinition apply failed.");
                var fail = KeymapProfileActivationResult.Rejected(
                    KeymapProfileActivationStatus.RolledBack,
                    "Replacement definition apply failed; rolled back.",
                    _runtime.Definition.ActiveProfileId.Value,
                    appliedValidation,
                    rolledBack: true);
                Raise(ReloadFailed, KeymapProfileLifecycleKind.ReloadFailed, previousId, fail);
                return fail;
            }

            var activeId = definition.ActiveProfileId.Value;
            var ok = KeymapProfileActivationResult.Ok(activeId, "Keymap definition replaced.");
            RefreshDiagnostics(
                KeymapProfileCacheState.Ready,
                ok.Status,
                error: null,
                fallbackActive: false,
                sourceOverride: InferSourceAfterReplace());
            Raise(ProfileChanged, KeymapProfileLifecycleKind.ProfileChanged, previousId, ok);
            return ok;
        }
    }

    public KeymapProfileActivationResult ReloadActiveProfile()
    {
        lock (_gate)
        {
            if (_shutdown)
            {
                // Reload clears shutdown — controlled recovery path.
                _shutdown = false;
            }

            var previousId = _runtime.IsLoaded ? _runtime.Definition.ActiveProfileId.Value : null;
            var preferredId = previousId;
            CaptureRollbackSnapshot();
            SetCacheState(KeymapProfileCacheState.Rebuilding);

            KeymapValidationResult validation;
            try
            {
                validation = _runtime.Reload();
            }
            catch (Exception ex)
            {
                var rolledBack = RollbackUnlocked($"Reload threw: {ex.Message}");
                var fail = KeymapProfileActivationResult.FailReload(
                    $"Reload failed: {ex.Message}",
                    rolledBack ? _runtime.Definition.ActiveProfileId.Value : preferredId,
                    rolledBack: rolledBack);
                IncrementReloadFailure(fail);
                Raise(ReloadFailed, KeymapProfileLifecycleKind.ReloadFailed, previousId, fail);
                return fail;
            }

            var loadDiagnostics = _runtime.Diagnostics;
            var fallbackActive =
                loadDiagnostics.ActiveSource is KeymapDefinitionSourceKind.EmbeddedFallback
                    or KeymapDefinitionSourceKind.Recovery
                || !string.IsNullOrWhiteSpace(loadDiagnostics.LastFallbackReason)
                || loadDiagnostics.RecoveryTriggered;

            if (!_runtime.IsLoaded || !validation.IsValid)
            {
                var rolledBack = RollbackUnlocked("Reload produced an unloaded or invalid definition.");
                var fail = KeymapProfileActivationResult.FailReload(
                    "Reload did not produce a valid Keymap definition.",
                    rolledBack ? _runtime.Definition.ActiveProfileId.Value : preferredId,
                    rolledBack: rolledBack,
                    fallbackActivated: fallbackActive);
                IncrementReloadFailure(fail);
                Raise(ReloadFailed, KeymapProfileLifecycleKind.ReloadFailed, previousId, fail);
                if (fallbackActive)
                {
                    Raise(FallbackActivated, KeymapProfileLifecycleKind.FallbackActivated, previousId, fail);
                }

                return fail;
            }

            // Prefer the previously active profile when still present after reload.
            if (!string.IsNullOrWhiteSpace(preferredId)
                && !_runtime.Definition.ActiveProfileId.Value.Equals(preferredId, StringComparison.OrdinalIgnoreCase))
            {
                var preferred = new KeymapProfileId(preferredId);
                var found = false;
                foreach (var profile in _runtime.Definition.Profiles)
                {
                    if (profile.Id.Equals(preferred))
                    {
                        found = true;
                        break;
                    }
                }

                if (found)
                {
                    var restored = _runtime.Definition with { ActiveProfileId = preferred };
                    if (_runtime.TryApplyDefinition(restored, out _))
                    {
                        // Restored preferred active profile after source reload.
                    }
                }
            }

            var activeId = _runtime.Definition.ActiveProfileId.Value;
            var ok = KeymapProfileActivationResult.Ok(
                activeId,
                "Active Keymap profile reloaded.",
                fallbackActivated: fallbackActive);
            _diagnostics = _diagnostics with
            {
                ActiveProfileId = activeId,
                ProfileSource = loadDiagnostics.ActiveSource,
                LastReloadUtc = DateTimeOffset.UtcNow,
                ReloadCount = _diagnostics.ReloadCount + 1,
                FallbackActive = fallbackActive,
                CacheState = KeymapProfileCacheState.Ready,
                LastActivationStatus = KeymapProfileActivationStatus.Succeeded,
                LastError = fallbackActive ? loadDiagnostics.LastFallbackReason : null,
                IsShutdown = false,
            };

            Raise(ProfileReloaded, KeymapProfileLifecycleKind.ProfileReloaded, previousId, ok);
            if (fallbackActive)
            {
                Raise(FallbackActivated, KeymapProfileLifecycleKind.FallbackActivated, previousId, ok);
            }

            if (!string.Equals(previousId, activeId, StringComparison.OrdinalIgnoreCase))
            {
                Raise(ProfileChanged, KeymapProfileLifecycleKind.ProfileChanged, previousId, ok);
            }

            return ok;
        }
    }

    public void Shutdown()
    {
        lock (_gate)
        {
            _shutdown = true;
            _diagnostics = _diagnostics with
            {
                CacheState = KeymapProfileCacheState.Shutdown,
                IsShutdown = true,
                LastActivationStatus = KeymapProfileActivationStatus.Shutdown,
            };
        }
    }

    private void InitializeFromRuntime()
    {
        lock (_gate)
        {
            var load = _runtime.Diagnostics;
            var activeId = _runtime.IsLoaded ? _runtime.Definition.ActiveProfileId.Value : null;
            var fallback =
                load.ActiveSource is KeymapDefinitionSourceKind.EmbeddedFallback
                    or KeymapDefinitionSourceKind.Recovery
                || load.RecoveryTriggered;
            _diagnostics = new KeymapRuntimeProfileDiagnostics(
                ActiveProfileId: activeId,
                ProfileSource: load.ActiveSource,
                LastReloadUtc: load.LoadedAtUtc ?? DateTimeOffset.UtcNow,
                ReloadCount: 1,
                ReloadFailures: 0,
                RollbackCount: 0,
                FallbackActive: fallback,
                CacheState: _runtime.IsLoaded ? KeymapProfileCacheState.Ready : KeymapProfileCacheState.Empty,
                LastActivationStatus: KeymapProfileActivationStatus.Succeeded,
                LastError: load.LastFallbackReason,
                IsShutdown: false);
            if (_runtime.IsLoaded)
            {
                _rollbackSnapshot = _runtime.Definition;
            }
        }
    }

    private void CaptureRollbackSnapshot()
    {
        if (_runtime.IsLoaded)
        {
            _rollbackSnapshot = _runtime.Definition;
        }
    }

    private bool RollbackUnlocked(string reason)
    {
        if (_rollbackSnapshot is null)
        {
            SetCacheState(KeymapProfileCacheState.Invalidated);
            _diagnostics = _diagnostics with
            {
                ReloadFailures = _diagnostics.ReloadFailures + 1,
                LastActivationStatus = KeymapProfileActivationStatus.ReloadFailed,
                LastError = reason,
            };
            return false;
        }

        if (!_runtime.TryApplyDefinition(_rollbackSnapshot, out _))
        {
            SetCacheState(KeymapProfileCacheState.Invalidated);
            _diagnostics = _diagnostics with
            {
                ReloadFailures = _diagnostics.ReloadFailures + 1,
                LastActivationStatus = KeymapProfileActivationStatus.ReloadFailed,
                LastError = reason + " (rollback apply failed)",
            };
            return false;
        }

        _diagnostics = _diagnostics with
        {
            ActiveProfileId = _rollbackSnapshot.ActiveProfileId.Value,
            RollbackCount = _diagnostics.RollbackCount + 1,
            ReloadFailures = _diagnostics.ReloadFailures + 1,
            CacheState = KeymapProfileCacheState.Ready,
            LastActivationStatus = KeymapProfileActivationStatus.RolledBack,
            LastError = reason,
            IsShutdown = false,
        };
        return true;
    }

    private void IncrementReloadFailure(KeymapProfileActivationResult fail)
    {
        _diagnostics = _diagnostics with
        {
            LastActivationStatus = fail.Status,
            LastError = fail.Message,
            LastReloadUtc = DateTimeOffset.UtcNow,
        };
    }

    private void RefreshDiagnostics(
        KeymapProfileCacheState cacheState,
        KeymapProfileActivationStatus status,
        string? error,
        bool fallbackActive,
        KeymapDefinitionSourceKind? sourceOverride = null)
    {
        _diagnostics = _diagnostics with
        {
            ActiveProfileId = _runtime.IsLoaded ? _runtime.Definition.ActiveProfileId.Value : null,
            ProfileSource = sourceOverride ?? _runtime.Diagnostics.ActiveSource,
            LastReloadUtc = DateTimeOffset.UtcNow,
            FallbackActive = fallbackActive,
            CacheState = cacheState,
            LastActivationStatus = status,
            LastError = error,
            IsShutdown = false,
        };
    }

    private void SetCacheState(KeymapProfileCacheState state)
    {
        _diagnostics = _diagnostics with { CacheState = state };
    }

    private KeymapDefinitionSourceKind InferSourceAfterReplace() =>
        _runtime.Diagnostics.ActiveSource == KeymapDefinitionSourceKind.Persisted
            ? KeymapDefinitionSourceKind.Persisted
            : KeymapDefinitionSourceKind.EmbeddedFallback;

    private KeymapProfileActivationResult RejectLocked(
        KeymapProfileActivationStatus status,
        string message,
        string? activeProfileId = null,
        KeymapValidationResult? validation = null)
    {
        var result = KeymapProfileActivationResult.Rejected(status, message, activeProfileId, validation);
        _diagnostics = _diagnostics with
        {
            LastActivationStatus = status,
            LastError = message,
        };
        return result;
    }

    private KeymapProfileActivationResult RejectShutdown() =>
        RejectLocked(
            KeymapProfileActivationStatus.Shutdown,
            "Keymap Runtime Profile Manager is shut down. Call ReloadActiveProfile to recover.");

    private void EnsureNotShutdown()
    {
        if (_shutdown)
        {
            throw new InvalidOperationException(
                "Keymap Runtime Profile Manager is shut down. Call ReloadActiveProfile to recover.");
        }
    }

    private static KeymapProfileActivationStatus ClassifyRejection(KeymapValidationResult validation)
    {
        foreach (var issue in validation.Issues)
        {
            if (issue.Code is "KMP_SCHEMA_UNSUPPORTED")
            {
                return KeymapProfileActivationStatus.RejectedUnsupportedSchema;
            }

            if (issue.Code is "KMP_ACTIVE_PROFILE_MISSING" or "KMP_PROFILE_NONE")
            {
                return KeymapProfileActivationStatus.RejectedAbsent;
            }
        }

        // Incompatible = structurally valid schema but incompatible with Runtime catalogue rules.
        if (validation.Issues.Any(i =>
                i.Code.StartsWith("KMP_PHYSICAL", StringComparison.Ordinal)
                || i.Code.StartsWith("KMP_FUNCTION", StringComparison.Ordinal)
                || i.Code is "KMP_BINDING_KIND_MISMATCH"))
        {
            return KeymapProfileActivationStatus.RejectedIncompatible;
        }

        return KeymapProfileActivationStatus.RejectedInvalid;
    }

    private void Raise(
        EventHandler<KeymapProfileLifecycleEventArgs>? handlers,
        KeymapProfileLifecycleKind kind,
        string? previousProfileId,
        KeymapProfileActivationResult result)
    {
        var args = new KeymapProfileLifecycleEventArgs(
            kind,
            previousProfileId,
            result.ActiveProfileId ?? _diagnostics.ActiveProfileId,
            result,
            _diagnostics);
        handlers?.Invoke(this, args);
    }
}
