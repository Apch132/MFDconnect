using MFDConnect.Shared.Contracts;
using MFDConnect.Shared.Models.Hardware;
using MFDConnect.Shared.Models.Keymap;

namespace MFDConnect.Core.Keymap;

/// <summary>
/// Keymap assignment engine (013.4): function → physical input.
/// Learn-by-press captures the target key after a FunctionId is selected.
/// Persists via 013.1 and reloads Runtime via 013.3 — never mutates the embedded fallback factory.
/// </summary>
public sealed class KeymapAssignmentService : IKeymapAssignmentService, IDisposable
{
    public const string UserProfileStableId = "keymap.profile.user";
    public const string UserProfileName = "User";
    public static readonly TimeSpan DefaultCaptureTimeout = TimeSpan.FromSeconds(30);
    public static readonly TimeSpan CaptureDebounce = TimeSpan.FromMilliseconds(40);

    private readonly IKeymapRuntimeService _runtime;
    private readonly IKeymapRuntimeProfileManager _profiles;
    private readonly IKeymapDefinitionPersistence _persistence;
    private readonly IKeymapDefinitionValidator _validator;
    private readonly IPhysicalInputAdapter _adapter;
    private readonly IHardwareInputBus? _bus;
    private readonly IKeymapRuntimeInputBridge? _bridge;
    private readonly Func<KeymapDefinition> _embeddedFactory;
    private readonly object _gate = new();

    private KeymapAssignmentDiagnostics _diagnostics = KeymapAssignmentDiagnostics.Empty;
    private Session? _session;
    private bool _disposed;

    public KeymapAssignmentService(
        IKeymapRuntimeService runtime,
        IKeymapRuntimeProfileManager profiles,
        IKeymapDefinitionPersistence persistence,
        IKeymapDefinitionValidator validator,
        IPhysicalInputAdapter adapter,
        IHardwareInputBus? bus = null,
        IKeymapRuntimeInputBridge? bridge = null,
        Func<KeymapDefinition>? embeddedFactory = null)
    {
        _runtime = runtime ?? throw new ArgumentNullException(nameof(runtime));
        _profiles = profiles ?? throw new ArgumentNullException(nameof(profiles));
        _persistence = persistence ?? throw new ArgumentNullException(nameof(persistence));
        _validator = validator ?? throw new ArgumentNullException(nameof(validator));
        _adapter = adapter ?? throw new ArgumentNullException(nameof(adapter));
        _bus = bus;
        _bridge = bridge;
        _embeddedFactory = embeddedFactory ?? DefaultKeymapDefinitionFactory.Create;
    }

    public KeymapAssignmentDiagnostics Diagnostics
    {
        get
        {
            lock (_gate)
            {
                return _diagnostics;
            }
        }
    }

    public KeymapAssignmentSessionState? ActiveSession
    {
        get
        {
            lock (_gate)
            {
                return _session?.ToPublicState();
            }
        }
    }

    public bool IsSessionActive
    {
        get
        {
            lock (_gate)
            {
                return _session is { Phase: KeymapAssignmentSessionPhase.WaitingForInput
                    or KeymapAssignmentSessionPhase.CandidateReady };
            }
        }
    }

    public event EventHandler<KeymapAssignmentEventArgs>? AssignmentStarted;
    public event EventHandler<KeymapAssignmentEventArgs>? InputCaptured;
    public event EventHandler<KeymapAssignmentEventArgs>? CandidateReady;
    public event EventHandler<KeymapAssignmentEventArgs>? ConflictDetected;
    public event EventHandler<KeymapAssignmentEventArgs>? AssignmentCommitted;
    public event EventHandler<KeymapAssignmentEventArgs>? AssignmentCancelled;
    public event EventHandler<KeymapAssignmentEventArgs>? AssignmentTimedOut;
    public event EventHandler<KeymapAssignmentEventArgs>? AssignmentFailed;
    public event EventHandler? DiagnosticsChanged;

    public async Task<KeymapAssignmentResult> AssignFunctionToPhysicalInputAsync(
        string functionId,
        PhysicalInputId physicalInputId,
        KeymapBindingContext? context = null,
        KeymapAssignmentReplaceStrategy strategy = KeymapAssignmentReplaceStrategy.ReplaceExistingBinding,
        int priority = 0,
        IReadOnlyDictionary<string, string>? parameters = null,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var ctx = context ?? KeymapBindingContext.Global;

        if (strategy == KeymapAssignmentReplaceStrategy.Cancel)
        {
            return KeymapAssignmentResult.Reject("Assignment cancelled by strategy.", functionId, physicalInputId);
        }

        KeymapAssignmentCandidate candidate;
        lock (_gate)
        {
            if (_session is not null
                && _session.Phase is KeymapAssignmentSessionPhase.WaitingForInput
                    or KeymapAssignmentSessionPhase.CandidateReady)
            {
                return KeymapAssignmentResult.Reject(
                    "An assignment session is already active. Confirm or cancel it first.",
                    functionId,
                    physicalInputId);
            }

            candidate = BuildCandidate(
                _runtime.Definition,
                functionId,
                physicalInputId,
                ctx,
                priority,
                parameters);
        }

        if (candidate.HasBlockingConflicts)
        {
            PublishDiagnostics(d => d with
            {
                SelectedFunctionId = functionId,
                CapturedPhysicalInputId = physicalInputId,
                CandidateStatus = KeymapAssignmentCandidateStatus.Conflicted,
                ConflictCount = candidate.Conflicts.Count,
                LastAssignmentResult = KeymapAssignmentStatus.Rejected,
                LastAssignmentError = "Blocking assignment conflicts.",
            });
            Raise(ConflictDetected, new KeymapAssignmentEventArgs(
                KeymapAssignmentEventKind.ConflictDetected,
                functionId: functionId,
                physicalInputId: physicalInputId,
                candidate: candidate,
                conflicts: candidate.Conflicts,
                message: "Blocking conflicts prevent assignment."));
            return KeymapAssignmentResult.Reject(
                "Blocking conflicts prevent assignment.",
                functionId,
                physicalInputId,
                candidate,
                candidate.Conflicts);
        }

        if (strategy == KeymapAssignmentReplaceStrategy.Reject
            && (candidate.HasReplaceableConflicts || candidate.Conflicts.Count > 0))
        {
            return KeymapAssignmentResult.Reject(
                "Assignment rejected by ReplaceStrategy.Reject.",
                functionId,
                physicalInputId,
                candidate,
                candidate.Conflicts);
        }

        return await CommitCandidateAsync(candidate, strategy, sessionId: null, cancellationToken)
            .ConfigureAwait(false);
    }

    public KeymapAssignmentResult BeginAssignment(
        string functionId,
        KeymapBindingContext? context = null,
        TimeSpan? timeout = null,
        KeymapAssignmentReplaceStrategy preferredStrategy = KeymapAssignmentReplaceStrategy.ReplaceExistingBinding,
        bool replaceExistingSession = false,
        int priority = 0,
        IReadOnlyDictionary<string, string>? parameters = null)
    {
        if (string.IsNullOrWhiteSpace(functionId))
        {
            return KeymapAssignmentResult.Reject("FunctionId is required before learn-by-press capture.");
        }

        if (!DefaultKeymapDefinitionFactory.KnownFunctionIds.Contains(functionId))
        {
            var unknown = new KeymapAssignmentConflict(
                "KMP_ASSIGN_FUNCTION_UNKNOWN",
                $"FunctionId '{functionId}' is not a known Builder function.",
                KeymapAssignmentConflictSeverity.Blocking,
                functionId);
            return KeymapAssignmentResult.Reject(
                unknown.Message,
                functionId,
                conflicts: [unknown]);
        }

        if (preferredStrategy == KeymapAssignmentReplaceStrategy.Cancel)
        {
            return KeymapAssignmentResult.Reject("BeginAssignment cancelled by strategy.", functionId);
        }

        var ctx = context ?? KeymapBindingContext.Global;
        if (!ctx.IsGlobal && string.IsNullOrWhiteSpace(ctx.PageId))
        {
            var invalid = new KeymapAssignmentConflict(
                "KMP_ASSIGN_CONTEXT_INVALID",
                "Contextual assignment requires a page id.",
                KeymapAssignmentConflictSeverity.Blocking);
            return KeymapAssignmentResult.Reject(invalid.Message, functionId, conflicts: [invalid]);
        }

        Session started;
        lock (_gate)
        {
            if (_session is { Phase: KeymapAssignmentSessionPhase.WaitingForInput
                    or KeymapAssignmentSessionPhase.CandidateReady })
            {
                if (!replaceExistingSession)
                {
                    return new KeymapAssignmentResult(
                        KeymapAssignmentStatus.SessionBusy,
                        "An assignment session is already active.",
                        functionId,
                        SessionId: _session.Id);
                }

                EndSessionLocked(KeymapAssignmentSessionPhase.Cancelled, "Replaced by a new session.", raiseCancelled: true);
            }

            var bridgeWasArmed = _bridge?.IsArmed == true;
            if (bridgeWasArmed)
            {
                _bridge!.Disarm();
            }

            if (_bus is not null)
            {
                _bus.InputReceived -= OnBusInput;
                _bus.InputReceived += OnBusInput;
            }

            var sessionTimeout = timeout ?? DefaultCaptureTimeout;
            var expires = DateTimeOffset.UtcNow.Add(sessionTimeout);
            started = new Session(
                Guid.NewGuid(),
                functionId,
                ctx,
                preferredStrategy,
                priority,
                parameters,
                bridgeWasArmed,
                expires);

            _session = started;
            ScheduleTimeout(started, sessionTimeout);

            PublishDiagnosticsLocked(d => d with
            {
                AssignmentSessionActive = true,
                ActiveSessionId = started.Id,
                SessionPhase = KeymapAssignmentSessionPhase.WaitingForInput,
                SelectedFunctionId = functionId,
                CapturedPhysicalInputId = null,
                CandidateStatus = KeymapAssignmentCandidateStatus.PendingCapture,
                ConflictCount = 0,
                LastAssignmentError = null,
                LastAssignmentResult = KeymapAssignmentStatus.WaitingForInput,
                SaveStatus = KeymapAssignmentPersistenceStatus.NotAttempted,
                ReloadStatus = KeymapAssignmentPersistenceStatus.NotAttempted,
                RollbackTriggered = false,
            });
        }

        Raise(AssignmentStarted, new KeymapAssignmentEventArgs(
            KeymapAssignmentEventKind.AssignmentStarted,
            started.Id,
            functionId,
            message: "Assignment session started — waiting for physical input."));

        return new KeymapAssignmentResult(
            KeymapAssignmentStatus.WaitingForInput,
            "Assignment session started. Press the target physical input.",
            functionId,
            SessionId: started.Id);
    }

    public KeymapAssignmentResult CapturePhysicalInput(PhysicalInputId physicalInputId)
    {
        if (physicalInputId.IsEmpty)
        {
            return KeymapAssignmentResult.Reject("Physical input id is empty.");
        }

        lock (_gate)
        {
            return CaptureLocked(physicalInputId, fromBus: false);
        }
    }

    public async Task<KeymapAssignmentResult> ConfirmAssignmentAsync(
        KeymapAssignmentReplaceStrategy? strategy = null,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        KeymapAssignmentCandidate candidate;
        KeymapAssignmentReplaceStrategy resolvedStrategy;
        Guid sessionId;
        string functionId;
        PhysicalInputId physicalInputId;

        lock (_gate)
        {
            if (_session is null || _session.Phase != KeymapAssignmentSessionPhase.CandidateReady
                || _session.Candidate is null)
            {
                return KeymapAssignmentResult.Reject(
                    "No assignment candidate is ready to confirm.",
                    _session?.FunctionId,
                    _session?.CapturedPhysicalInputId,
                    sessionId: _session?.Id);
            }

            if (strategy == KeymapAssignmentReplaceStrategy.Cancel)
            {
                return CancelAssignmentLocked("Confirm cancelled by strategy.");
            }

            candidate = _session.Candidate;
            resolvedStrategy = strategy ?? _session.PreferredStrategy;
            sessionId = _session.Id;
            functionId = _session.FunctionId;
            physicalInputId = candidate.PhysicalInputId;
            _session.Phase = KeymapAssignmentSessionPhase.Committing;
            PublishDiagnosticsLocked(d => d with
            {
                SessionPhase = KeymapAssignmentSessionPhase.Committing,
                LastAssignmentResult = KeymapAssignmentStatus.CandidateReady,
            });
        }

        if (resolvedStrategy == KeymapAssignmentReplaceStrategy.Reject
            && (candidate.HasReplaceableConflicts || candidate.Conflicts.Count > 0))
        {
            lock (_gate)
            {
                if (_session?.Id == sessionId)
                {
                    _session.Phase = KeymapAssignmentSessionPhase.CandidateReady;
                }
            }

            return KeymapAssignmentResult.Reject(
                "Confirmation rejected by ReplaceStrategy.Reject.",
                functionId,
                physicalInputId,
                candidate,
                candidate.Conflicts,
                sessionId);
        }

        if (candidate.HasBlockingConflicts)
        {
            return KeymapAssignmentResult.Reject(
                "Blocking conflicts prevent confirmation.",
                functionId,
                physicalInputId,
                candidate,
                candidate.Conflicts,
                sessionId);
        }

        var result = await CommitCandidateAsync(candidate, resolvedStrategy, sessionId, cancellationToken)
            .ConfigureAwait(false);

        lock (_gate)
        {
            if (_session?.Id == sessionId)
            {
                EndSessionLocked(
                    result.Succeeded
                        ? KeymapAssignmentSessionPhase.Completed
                        : KeymapAssignmentSessionPhase.Failed,
                    result.Message,
                    raiseCancelled: false,
                    restoreBridge: true);
            }
        }

        return result;
    }

    public KeymapAssignmentResult CancelAssignment(string? reason = null)
    {
        lock (_gate)
        {
            return CancelAssignmentLocked(reason ?? "Assignment cancelled.");
        }
    }

    public Task<KeymapAssignmentResult> UnassignFunctionFromPhysicalInputAsync(
        string functionId,
        PhysicalInputId physicalInputId,
        KeymapBindingContext? context = null,
        CancellationToken cancellationToken = default) =>
        MutateActiveProfileAsync(
            functionId,
            physicalInputId,
            context ?? KeymapBindingContext.Global,
            (definition, profile, ctx) =>
            {
                var remaining = profile.Bindings
                    .Where(b => !(
                        b.PhysicalInputId.Equals(physicalInputId)
                        && string.Equals(b.FunctionId, functionId, StringComparison.OrdinalIgnoreCase)
                        && string.Equals(b.Context.StableKey, ctx.StableKey, StringComparison.OrdinalIgnoreCase)))
                    .ToList();

                if (remaining.Count == profile.Bindings.Count)
                {
                    return (definition, null, KeymapAssignmentResult.Reject(
                        "No matching binding found to unassign.",
                        functionId,
                        physicalInputId));
                }

                return (WithProfileBindings(definition, profile.Id, remaining), null, null);
            },
            successMessage: "Function unassigned from physical input.",
            cancellationToken);

    public Task<KeymapAssignmentResult> RestoreDefaultBindingAsync(
        PhysicalInputId physicalInputId,
        KeymapBindingContext? context = null,
        CancellationToken cancellationToken = default)
    {
        var ctx = context ?? KeymapBindingContext.Global;
        var embedded = _embeddedFactory();
        var defaultProfile = embedded.Profiles.FirstOrDefault(p =>
            string.Equals(p.Id.Value, DefaultKeymapDefinitionFactory.ProfileStableId, StringComparison.OrdinalIgnoreCase))
            ?? embedded.Profiles[0];
        var defaultBinding = defaultProfile.Bindings.FirstOrDefault(b =>
            b.PhysicalInputId.Equals(physicalInputId)
            && string.Equals(b.Context.StableKey, ctx.StableKey, StringComparison.OrdinalIgnoreCase));

        return MutateActiveProfileAsync(
            defaultBinding?.FunctionId ?? string.Empty,
            physicalInputId,
            ctx,
            (definition, profile, bindingContext) =>
            {
                var without = profile.Bindings
                    .Where(b => !(
                        b.PhysicalInputId.Equals(physicalInputId)
                        && string.Equals(b.Context.StableKey, bindingContext.StableKey, StringComparison.OrdinalIgnoreCase)))
                    .ToList();

                if (defaultBinding is null)
                {
                    return (WithProfileBindings(definition, profile.Id, without), null, null);
                }

                var restored = defaultBinding with
                {
                    Id = KeymapBindingId.CreateNew(),
                    Origin = KeymapBindingOrigin.Default,
                };
                without.Add(restored);
                return (WithProfileBindings(definition, profile.Id, without), restored, null);
            },
            successMessage: "Default binding restored.",
            cancellationToken);
    }

    public async Task<KeymapAssignmentResult> RestoreDefaultProfileAsync(
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var previous = _runtime.Definition;

        var reset = await _persistence.ResetAsync(cancellationToken).ConfigureAwait(false);
        if (!reset.Succeeded)
        {
            PublishDiagnostics(d => d with
            {
                LastAssignmentResult = KeymapAssignmentStatus.Failed,
                LastAssignmentError = reset.Message,
                SaveStatus = KeymapAssignmentPersistenceStatus.Failed,
            });
            return KeymapAssignmentResult.Fail(
                reset.Message ?? "Failed to reset Keymap store to embedded default.",
                saveStatus: KeymapDefinitionStoreSaveStatus.Failed);
        }

        var reload = _profiles.ReloadActiveProfile();
        if (!reload.Succeeded)
        {
            _profiles.ReplaceDefinition(previous);
            PublishDiagnostics(d => d with
            {
                LastAssignmentResult = KeymapAssignmentStatus.RolledBack,
                LastAssignmentError = reload.Message,
                ReloadStatus = KeymapAssignmentPersistenceStatus.RolledBack,
                RollbackTriggered = true,
            });
            return KeymapAssignmentResult.Fail(
                reload.Message ?? "Reload after default-profile restore failed.",
                rolledBack: true,
                saveStatus: KeymapDefinitionStoreSaveStatus.Succeeded,
                reloadStatus: KeymapAssignmentPersistenceStatus.RolledBack);
        }

        PublishDiagnostics(d => d with
        {
            LastAssignmentResult = KeymapAssignmentStatus.Succeeded,
            LastAssignmentError = null,
            SaveStatus = KeymapAssignmentPersistenceStatus.Succeeded,
            ReloadStatus = KeymapAssignmentPersistenceStatus.Succeeded,
            RollbackTriggered = false,
            AssignmentCount = d.AssignmentCount + 1,
        });

        return KeymapAssignmentResult.Ok(
            functionId: string.Empty,
            message: "Default Keymap profile restored from embedded catalogue.");
    }

    public Task<KeymapAssignmentResult> ResetSingleFunctionAsync(
        string functionId,
        KeymapBindingContext? context = null,
        CancellationToken cancellationToken = default)
    {
        var ctx = context ?? KeymapBindingContext.Global;
        var embedded = _embeddedFactory();
        var defaultProfile = embedded.Profiles.FirstOrDefault(p =>
            string.Equals(p.Id.Value, DefaultKeymapDefinitionFactory.ProfileStableId, StringComparison.OrdinalIgnoreCase))
            ?? embedded.Profiles[0];
        var defaultsForFunction = defaultProfile.Bindings
            .Where(b =>
                string.Equals(b.FunctionId, functionId, StringComparison.OrdinalIgnoreCase)
                && string.Equals(b.Context.StableKey, ctx.StableKey, StringComparison.OrdinalIgnoreCase))
            .ToList();

        return MutateActiveProfileAsync(
            functionId,
            physicalInputId: default,
            ctx,
            (definition, profile, bindingContext) =>
            {
                var remaining = profile.Bindings
                    .Where(b => !(
                        string.Equals(b.FunctionId, functionId, StringComparison.OrdinalIgnoreCase)
                        && string.Equals(b.Context.StableKey, bindingContext.StableKey, StringComparison.OrdinalIgnoreCase)))
                    .ToList();

                foreach (var restored in defaultsForFunction)
                {
                    // Avoid duplicate physical+context after restore.
                    remaining.RemoveAll(b =>
                        b.PhysicalInputId.Equals(restored.PhysicalInputId)
                        && string.Equals(b.Context.StableKey, restored.Context.StableKey, StringComparison.OrdinalIgnoreCase));
                    remaining.Add(restored with
                    {
                        Id = KeymapBindingId.CreateNew(),
                        Origin = KeymapBindingOrigin.Default,
                    });
                }

                return (WithProfileBindings(definition, profile.Id, remaining), null, null);
            },
            successMessage: "Function bindings reset to embedded defaults.",
            cancellationToken);
    }

    public void Dispose()
    {
        lock (_gate)
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;
            if (_session is not null)
            {
                EndSessionLocked(
                    KeymapAssignmentSessionPhase.Cancelled,
                    "Assignment service disposed.",
                    raiseCancelled: true,
                    restoreBridge: true);
            }
            else
            {
                UnsubscribeBusLocked();
            }
        }
    }

    private void OnBusInput(object? sender, HardwareInputEvent e)
    {
        if (!_adapter.TryNormalize(e, out var normalized))
        {
            return;
        }

        if (!IsCapturableTrigger(normalized))
        {
            return;
        }

        lock (_gate)
        {
            CaptureLocked(normalized.PhysicalInputId, fromBus: true);
        }
    }

    private KeymapAssignmentResult CaptureLocked(PhysicalInputId physicalInputId, bool fromBus)
    {
        if (_session is null
            || _session.Phase != KeymapAssignmentSessionPhase.WaitingForInput)
        {
            return KeymapAssignmentResult.Reject(
                "No assignment session is waiting for input.",
                _session?.FunctionId,
                physicalInputId,
                sessionId: _session?.Id);
        }

        if (_session.CapturedPhysicalInputId is not null)
        {
            return KeymapAssignmentResult.Reject(
                "A physical input was already captured for this session.",
                _session.FunctionId,
                _session.CapturedPhysicalInputId,
                _session.Candidate,
                sessionId: _session.Id);
        }

        var now = DateTimeOffset.UtcNow;
        if (_session.LastCaptureAttemptUtc is { } last
            && physicalInputId.Equals(_session.LastCaptureAttemptId)
            && now - last < CaptureDebounce)
        {
            return KeymapAssignmentResult.Reject(
                "Capture debounced (anti-rebond).",
                _session.FunctionId,
                physicalInputId,
                sessionId: _session.Id);
        }

        _session.LastCaptureAttemptUtc = now;
        _session.LastCaptureAttemptId = physicalInputId;

        var candidate = BuildCandidate(
            _runtime.Definition,
            _session.FunctionId,
            physicalInputId,
            _session.Context,
            _session.Priority,
            _session.Parameters);

        _session.CapturedPhysicalInputId = physicalInputId;
        _session.Candidate = candidate;
        _session.Phase = KeymapAssignmentSessionPhase.CandidateReady;
        // Captured input is consumed: bridge stays disarmed until session ends.
        _session.ConsumedCapture = fromBus;

        PublishDiagnosticsLocked(d => d with
        {
            CapturedPhysicalInputId = physicalInputId,
            CandidateStatus = candidate.HasBlockingConflicts
                ? KeymapAssignmentCandidateStatus.Conflicted
                : candidate.Conflicts.Count > 0
                    ? KeymapAssignmentCandidateStatus.Conflicted
                    : KeymapAssignmentCandidateStatus.Ready,
            ConflictCount = candidate.Conflicts.Count,
            SessionPhase = KeymapAssignmentSessionPhase.CandidateReady,
            LastAssignmentResult = KeymapAssignmentStatus.CandidateReady,
        });

        Raise(InputCaptured, new KeymapAssignmentEventArgs(
            KeymapAssignmentEventKind.InputCaptured,
            _session.Id,
            _session.FunctionId,
            physicalInputId,
            candidate,
            candidate.Conflicts,
            "Physical input captured."));

        Raise(CandidateReady, new KeymapAssignmentEventArgs(
            KeymapAssignmentEventKind.CandidateReady,
            _session.Id,
            _session.FunctionId,
            physicalInputId,
            candidate,
            candidate.Conflicts,
            "Assignment candidate ready."));

        if (candidate.Conflicts.Count > 0)
        {
            Raise(ConflictDetected, new KeymapAssignmentEventArgs(
                KeymapAssignmentEventKind.ConflictDetected,
                _session.Id,
                _session.FunctionId,
                physicalInputId,
                candidate,
                candidate.Conflicts,
                "Conflicts detected for candidate."));
        }

        return new KeymapAssignmentResult(
            KeymapAssignmentStatus.CandidateReady,
            "Candidate ready.",
            _session.FunctionId,
            physicalInputId,
            candidate,
            candidate.Conflicts,
            SessionId: _session.Id);
    }

    private async Task<KeymapAssignmentResult> CommitCandidateAsync(
        KeymapAssignmentCandidate candidate,
        KeymapAssignmentReplaceStrategy strategy,
        Guid? sessionId,
        CancellationToken cancellationToken)
    {
        var previous = _runtime.Definition;
        KeymapDefinition mutated;
        bool materialized;

        try
        {
            (mutated, materialized) = ApplyCandidateToDefinition(previous, candidate, strategy);
        }
        catch (InvalidOperationException ex)
        {
            PublishDiagnostics(d => d with
            {
                LastAssignmentResult = KeymapAssignmentStatus.Rejected,
                LastAssignmentError = ex.Message,
                ConflictCount = candidate.Conflicts.Count,
            });
            return KeymapAssignmentResult.Reject(
                ex.Message,
                candidate.FunctionId,
                candidate.PhysicalInputId,
                candidate,
                candidate.Conflicts,
                sessionId);
        }

        var validation = _validator.Validate(mutated);
        if (!validation.IsValid)
        {
            var msg = $"Mutated Keymap definition is invalid ({validation.ErrorCount} error(s)).";
            PublishDiagnostics(d => d with
            {
                LastAssignmentResult = KeymapAssignmentStatus.Rejected,
                LastAssignmentError = msg,
            });
            return KeymapAssignmentResult.Reject(
                msg,
                candidate.FunctionId,
                candidate.PhysicalInputId,
                candidate,
                sessionId: sessionId);
        }

        var save = await _persistence.SaveAsync(mutated, cancellationToken).ConfigureAwait(false);
        if (!save.Succeeded)
        {
            PublishDiagnostics(d => d with
            {
                LastAssignmentResult = KeymapAssignmentStatus.Failed,
                LastAssignmentError = save.Message,
                SaveStatus = KeymapAssignmentPersistenceStatus.Failed,
                RollbackTriggered = false,
            });
            Raise(AssignmentFailed, new KeymapAssignmentEventArgs(
                KeymapAssignmentEventKind.AssignmentFailed,
                sessionId,
                candidate.FunctionId,
                candidate.PhysicalInputId,
                candidate,
                message: save.Message));
            return KeymapAssignmentResult.Fail(
                save.Message ?? "Keymap save failed.",
                candidate.FunctionId,
                candidate.PhysicalInputId,
                saveStatus: save.Status,
                sessionId: sessionId);
        }

        var replace = _profiles.ReplaceDefinition(mutated);
        if (!replace.Succeeded)
        {
            // Attempt to restore previous Runtime snapshot; disk already has the new doc —
            // re-save previous so persistence and Runtime stay aligned.
            try
            {
                await _persistence.SaveAsync(previous, cancellationToken).ConfigureAwait(false);
            }
            catch
            {
                // Best-effort rollback of disk; Runtime rollback still applied below.
            }

            _profiles.ReplaceDefinition(previous);
            PublishDiagnostics(d => d with
            {
                LastAssignmentResult = KeymapAssignmentStatus.RolledBack,
                LastAssignmentError = replace.Message,
                SaveStatus = KeymapAssignmentPersistenceStatus.Succeeded,
                ReloadStatus = KeymapAssignmentPersistenceStatus.RolledBack,
                RollbackTriggered = true,
            });
            Raise(AssignmentFailed, new KeymapAssignmentEventArgs(
                KeymapAssignmentEventKind.AssignmentFailed,
                sessionId,
                candidate.FunctionId,
                candidate.PhysicalInputId,
                candidate,
                message: replace.Message));
            return KeymapAssignmentResult.Fail(
                replace.Message ?? "Runtime reload failed after save.",
                candidate.FunctionId,
                candidate.PhysicalInputId,
                rolledBack: true,
                saveStatus: KeymapDefinitionStoreSaveStatus.Succeeded,
                reloadStatus: KeymapAssignmentPersistenceStatus.RolledBack,
                sessionId: sessionId);
        }

        var ok = KeymapAssignmentResult.Ok(
            candidate.FunctionId,
            candidate.PhysicalInputId,
            "Function assigned to physical input.",
            candidate,
            materialized,
            KeymapDefinitionStoreSaveStatus.Succeeded,
            KeymapAssignmentPersistenceStatus.Succeeded,
            sessionId);

        PublishDiagnostics(d => d with
        {
            LastAssignmentResult = KeymapAssignmentStatus.Succeeded,
            LastAssignmentError = null,
            SaveStatus = KeymapAssignmentPersistenceStatus.Succeeded,
            ReloadStatus = KeymapAssignmentPersistenceStatus.Succeeded,
            RollbackTriggered = false,
            AssignmentCount = d.AssignmentCount + 1,
            CandidateStatus = KeymapAssignmentCandidateStatus.Confirmed,
            ConflictCount = candidate.Conflicts.Count,
            SelectedFunctionId = candidate.FunctionId,
            CapturedPhysicalInputId = candidate.PhysicalInputId,
        });

        Raise(AssignmentCommitted, new KeymapAssignmentEventArgs(
            KeymapAssignmentEventKind.AssignmentCommitted,
            sessionId,
            candidate.FunctionId,
            candidate.PhysicalInputId,
            candidate,
            candidate.Conflicts,
            ok.Message,
            ok));

        return ok;
    }

    private async Task<KeymapAssignmentResult> MutateActiveProfileAsync(
        string functionId,
        PhysicalInputId physicalInputId,
        KeymapBindingContext context,
        Func<KeymapDefinition, KeymapProfile, KeymapBindingContext, (KeymapDefinition Definition, KeymapBinding? Binding, KeymapAssignmentResult? Early)> mutate,
        string successMessage,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var previous = _runtime.Definition;
        var (working, materialized) = MaterializeUserProfile(previous);
        var profile = working.RequireActiveProfile();
        var (mutated, _, early) = mutate(working, profile, context);
        if (early is not null)
        {
            return early;
        }

        var validation = _validator.Validate(mutated);
        if (!validation.IsValid)
        {
            return KeymapAssignmentResult.Reject(
                $"Mutation rejected ({validation.ErrorCount} error(s)).",
                functionId,
                physicalInputId.IsEmpty ? null : physicalInputId);
        }

        var save = await _persistence.SaveAsync(mutated, cancellationToken).ConfigureAwait(false);
        if (!save.Succeeded)
        {
            return KeymapAssignmentResult.Fail(
                save.Message ?? "Save failed.",
                functionId,
                physicalInputId.IsEmpty ? null : physicalInputId,
                saveStatus: save.Status);
        }

        var replace = _profiles.ReplaceDefinition(mutated);
        if (!replace.Succeeded)
        {
            try
            {
                await _persistence.SaveAsync(previous, cancellationToken).ConfigureAwait(false);
            }
            catch
            {
                // best-effort
            }

            _profiles.ReplaceDefinition(previous);
            return KeymapAssignmentResult.Fail(
                replace.Message ?? "Runtime reload failed.",
                functionId,
                physicalInputId.IsEmpty ? null : physicalInputId,
                rolledBack: true,
                saveStatus: KeymapDefinitionStoreSaveStatus.Succeeded,
                reloadStatus: KeymapAssignmentPersistenceStatus.RolledBack);
        }

        PublishDiagnostics(d => d with
        {
            AssignmentCount = d.AssignmentCount + 1,
            LastAssignmentResult = KeymapAssignmentStatus.Succeeded,
            LastAssignmentError = null,
            SaveStatus = KeymapAssignmentPersistenceStatus.Succeeded,
            ReloadStatus = KeymapAssignmentPersistenceStatus.Succeeded,
            RollbackTriggered = false,
            SelectedFunctionId = string.IsNullOrWhiteSpace(functionId) ? d.SelectedFunctionId : functionId,
            CapturedPhysicalInputId = physicalInputId.IsEmpty ? d.CapturedPhysicalInputId : physicalInputId,
        });

        return KeymapAssignmentResult.Ok(
            functionId,
            physicalInputId.IsEmpty ? null : physicalInputId,
            successMessage,
            userProfileMaterialized: materialized);
    }

    private (KeymapDefinition Definition, bool Materialized) ApplyCandidateToDefinition(
        KeymapDefinition source,
        KeymapAssignmentCandidate candidate,
        KeymapAssignmentReplaceStrategy strategy)
    {
        var (working, materialized) = MaterializeUserProfile(source);
        var profile = working.RequireActiveProfile();
        var bindings = profile.Bindings.ToList();

        var samePhysical = bindings
            .Where(b =>
                b.PhysicalInputId.Equals(candidate.PhysicalInputId)
                && string.Equals(b.Context.StableKey, candidate.Context.StableKey, StringComparison.OrdinalIgnoreCase))
            .ToList();

        var sameFunction = bindings
            .Where(b =>
                string.Equals(b.FunctionId, candidate.FunctionId, StringComparison.OrdinalIgnoreCase)
                && string.Equals(b.Context.StableKey, candidate.Context.StableKey, StringComparison.OrdinalIgnoreCase)
                && !b.PhysicalInputId.Equals(candidate.PhysicalInputId))
            .ToList();

        switch (strategy)
        {
            case KeymapAssignmentReplaceStrategy.Reject:
                if (samePhysical.Count > 0 || sameFunction.Count > 0)
                {
                    throw new InvalidOperationException("ReplaceStrategy.Reject refuses conflicting bindings.");
                }

                break;

            case KeymapAssignmentReplaceStrategy.ReplaceExistingBinding:
                bindings.RemoveAll(b =>
                    b.PhysicalInputId.Equals(candidate.PhysicalInputId)
                    && string.Equals(b.Context.StableKey, candidate.Context.StableKey, StringComparison.OrdinalIgnoreCase));
                break;

            case KeymapAssignmentReplaceStrategy.MoveFunction:
                bindings.RemoveAll(b =>
                    string.Equals(b.FunctionId, candidate.FunctionId, StringComparison.OrdinalIgnoreCase)
                    && string.Equals(b.Context.StableKey, candidate.Context.StableKey, StringComparison.OrdinalIgnoreCase));
                bindings.RemoveAll(b =>
                    b.PhysicalInputId.Equals(candidate.PhysicalInputId)
                    && string.Equals(b.Context.StableKey, candidate.Context.StableKey, StringComparison.OrdinalIgnoreCase));
                break;

            case KeymapAssignmentReplaceStrategy.AllowMultiple:
                // Keep other function bindings; still replace the same physical+context slot
                // because the validator forbids duplicates for that key.
                bindings.RemoveAll(b =>
                    b.PhysicalInputId.Equals(candidate.PhysicalInputId)
                    && string.Equals(b.Context.StableKey, candidate.Context.StableKey, StringComparison.OrdinalIgnoreCase));
                break;

            case KeymapAssignmentReplaceStrategy.Cancel:
                throw new InvalidOperationException("ReplaceStrategy.Cancel cannot commit.");

            default:
                throw new InvalidOperationException($"Unknown replace strategy '{strategy}'.");
        }

        bindings.Add(candidate.ProposedBinding);
        return (WithProfileBindings(working, profile.Id, bindings), materialized);
    }

    /// <summary>
    /// User-profile strategy: never mutate the embedded factory.
    /// When the active profile is the official default, clone it into
    /// <c>keymap.profile.user</c>, keep the default profile intact in the document,
    /// and activate the user profile before applying customizations.
    /// </summary>
    private static (KeymapDefinition Definition, bool Materialized) MaterializeUserProfile(KeymapDefinition source)
    {
        if (!string.Equals(
                source.ActiveProfileId.Value,
                DefaultKeymapDefinitionFactory.ProfileStableId,
                StringComparison.OrdinalIgnoreCase))
        {
            return (source, false);
        }

        var defaultProfile = source.RequireActiveProfile();
        var existingUser = source.Profiles.FirstOrDefault(p =>
            string.Equals(p.Id.Value, UserProfileStableId, StringComparison.OrdinalIgnoreCase));

        if (existingUser is not null)
        {
            return (source with { ActiveProfileId = existingUser.Id }, false);
        }

        var userProfile = new KeymapProfile(
            Id: new KeymapProfileId(UserProfileStableId),
            Name: UserProfileName,
            SchemaVersion: defaultProfile.SchemaVersion,
            Bindings: defaultProfile.Bindings
                .Select(b => b with
                {
                    Id = KeymapBindingId.CreateNew(),
                    Origin = b.Origin == KeymapBindingOrigin.Default
                        ? KeymapBindingOrigin.Default
                        : b.Origin,
                })
                .ToList(),
            DisplayName: "MFDConnect user Keymap profile",
            CreatedAtUtc: DateTimeOffset.UtcNow,
            UpdatedAtUtc: DateTimeOffset.UtcNow,
            Metadata: new Dictionary<string, string>(StringComparer.Ordinal)
            {
                ["catalogue"] = "user-profile-v1",
                ["module"] = "013.4",
                ["basedOn"] = DefaultKeymapDefinitionFactory.ProfileStableId,
            });

        var profiles = source.Profiles.ToList();
        profiles.Add(userProfile);

        var metadata = new Dictionary<string, string>(source.EffectiveMetadata, StringComparer.Ordinal)
        {
            ["module"] = "013.4",
            ["userProfile"] = UserProfileStableId,
        };

        return (source with
        {
            ActiveProfileId = userProfile.Id,
            Profiles = profiles,
            Metadata = metadata,
            DisplayName = string.IsNullOrWhiteSpace(source.DisplayName)
                ? "MFDConnect user Keymap"
                : source.DisplayName,
        }, true);
    }

    private KeymapAssignmentCandidate BuildCandidate(
        KeymapDefinition definition,
        string functionId,
        PhysicalInputId physicalInputId,
        KeymapBindingContext context,
        int priority,
        IReadOnlyDictionary<string, string>? parameters)
    {
        var conflicts = new List<KeymapAssignmentConflict>();
        PhysicalInputKind inputKind = PhysicalInputKind.MainButton;
        KeymapBinding? replaced = null;

        if (string.IsNullOrWhiteSpace(functionId))
        {
            conflicts.Add(new(
                "KMP_ASSIGN_FUNCTION_EMPTY",
                "FunctionId is empty.",
                KeymapAssignmentConflictSeverity.Blocking));
        }
        else if (!DefaultKeymapDefinitionFactory.KnownFunctionIds.Contains(functionId))
        {
            conflicts.Add(new(
                "KMP_ASSIGN_FUNCTION_UNKNOWN",
                $"FunctionId '{functionId}' is not a known Builder function.",
                KeymapAssignmentConflictSeverity.Blocking,
                functionId));
        }

        if (physicalInputId.IsEmpty)
        {
            conflicts.Add(new(
                "KMP_ASSIGN_PHYSICAL_EMPTY",
                "Physical input id is empty.",
                KeymapAssignmentConflictSeverity.Blocking));
        }
        else if (!CarrierAcePhysicalInputCatalog.TryGet(physicalInputId, out var descriptor))
        {
            conflicts.Add(new(
                "KMP_ASSIGN_PHYSICAL_UNKNOWN",
                $"Physical input '{physicalInputId}' is not in the catalogue.",
                KeymapAssignmentConflictSeverity.Blocking,
                physicalInputId.Value));
        }
        else
        {
            inputKind = descriptor.Kind;
            if (!IsInputKindCompatible(inputKind, functionId))
            {
                conflicts.Add(new(
                    "KMP_ASSIGN_INPUT_KIND_INCOMPATIBLE",
                    $"Input kind {inputKind} is incompatible with function '{functionId}'.",
                    KeymapAssignmentConflictSeverity.Blocking,
                    physicalInputId.Value));
            }
        }

        if (!context.IsGlobal && string.IsNullOrWhiteSpace(context.PageId))
        {
            conflicts.Add(new(
                "KMP_ASSIGN_CONTEXT_INVALID",
                "Contextual assignment requires a page id.",
                KeymapAssignmentConflictSeverity.Blocking));
        }

        if (!_profiles.IsReady || _profiles.IsShutdown)
        {
            conflicts.Add(new(
                "KMP_ASSIGN_PROFILE_NOT_MODIFIABLE",
                "Active Keymap profile is not modifiable (Runtime not ready or shutdown).",
                KeymapAssignmentConflictSeverity.Blocking));
        }

        var profile = definition.RequireActiveProfile();
        foreach (var binding in profile.Bindings)
        {
            var samePhysicalContext =
                binding.PhysicalInputId.Equals(physicalInputId)
                && string.Equals(binding.Context.StableKey, context.StableKey, StringComparison.OrdinalIgnoreCase);

            if (samePhysicalContext)
            {
                replaced = binding;
                if (IsReserved(binding))
                {
                    conflicts.Add(new(
                        "KMP_ASSIGN_BINDING_RESERVED",
                        $"Binding '{binding.Id}' is reserved and cannot be replaced.",
                        KeymapAssignmentConflictSeverity.Blocking,
                        binding.Id.Value,
                        binding));
                }
                else
                {
                    conflicts.Add(new(
                        "KMP_ASSIGN_PHYSICAL_IN_USE",
                        $"Physical input '{physicalInputId}' is already bound in context '{context.StableKey}'.",
                        KeymapAssignmentConflictSeverity.Replaceable,
                        binding.Id.Value,
                        binding));
                }

                if (binding.Priority == priority
                    && !string.Equals(binding.FunctionId, functionId, StringComparison.OrdinalIgnoreCase))
                {
                    conflicts.Add(new(
                        "KMP_ASSIGN_PRIORITY_CONFLICT",
                        $"Priority {priority} already used for '{physicalInputId}' in '{context.StableKey}'.",
                        KeymapAssignmentConflictSeverity.Replaceable,
                        binding.Id.Value,
                        binding));
                }
            }

            if (string.Equals(binding.FunctionId, functionId, StringComparison.OrdinalIgnoreCase)
                && string.Equals(binding.Context.StableKey, context.StableKey, StringComparison.OrdinalIgnoreCase)
                && !binding.PhysicalInputId.Equals(physicalInputId))
            {
                conflicts.Add(new(
                    "KMP_ASSIGN_FUNCTION_ALREADY_BOUND",
                    $"Function '{functionId}' is already assigned to '{binding.PhysicalInputId}'.",
                    KeymapAssignmentConflictSeverity.Warning,
                    binding.Id.Value,
                    binding));
            }
        }

        var proposed = new KeymapBinding(
            Id: KeymapBindingId.CreateNew(),
            PhysicalInputId: physicalInputId,
            InputKind: inputKind,
            FunctionId: functionId ?? string.Empty,
            Context: context,
            IsEnabled: true,
            Priority: priority,
            Origin: KeymapBindingOrigin.UserProfile,
            Parameters: parameters);

        var status = conflicts.Any(c => c.Severity == KeymapAssignmentConflictSeverity.Blocking)
            ? KeymapAssignmentCandidateStatus.Invalid
            : conflicts.Count > 0
                ? KeymapAssignmentCandidateStatus.Conflicted
                : KeymapAssignmentCandidateStatus.Ready;

        return new KeymapAssignmentCandidate(
            FunctionId: functionId ?? string.Empty,
            PhysicalInputId: physicalInputId,
            InputKind: inputKind,
            Context: context,
            Priority: priority,
            Parameters: parameters,
            Origin: KeymapBindingOrigin.UserProfile,
            ReplacedBinding: replaced,
            Conflicts: conflicts,
            Status: status,
            ProposedBinding: proposed);
    }

    private static bool IsInputKindCompatible(PhysicalInputKind kind, string? functionId)
    {
        if (string.IsNullOrWhiteSpace(functionId))
        {
            return false;
        }

        if (kind is PhysicalInputKind.Axis or PhysicalInputKind.Switch3Position)
        {
            return functionId.StartsWith("mfd.hw.", StringComparison.OrdinalIgnoreCase)
                || functionId.StartsWith("mfd.axis.", StringComparison.OrdinalIgnoreCase)
                || functionId.StartsWith("mfd.switch.", StringComparison.OrdinalIgnoreCase);
        }

        return true;
    }

    private static bool IsCapturableTrigger(NormalizedPhysicalInputEvent normalized) =>
        normalized.Trigger switch
        {
            FunctionTriggerKind.Press => true,
            FunctionTriggerKind.EncoderStep => true,
            FunctionTriggerKind.SwitchPosition => true,
            FunctionTriggerKind.Axis => true,
            FunctionTriggerKind.Release => false,
            FunctionTriggerKind.Hold => false,
            _ => false,
        };

    private static bool IsReserved(KeymapBinding binding) =>
        binding.EffectiveParameters.TryGetValue("reserved", out var value)
        && string.Equals(value, "true", StringComparison.OrdinalIgnoreCase);

    private static KeymapDefinition WithProfileBindings(
        KeymapDefinition definition,
        KeymapProfileId profileId,
        IReadOnlyList<KeymapBinding> bindings)
    {
        var profiles = definition.Profiles
            .Select(p => p.Id.Equals(profileId)
                ? p with
                {
                    Bindings = bindings,
                    UpdatedAtUtc = DateTimeOffset.UtcNow,
                }
                : p)
            .ToList();

        return definition with { Profiles = profiles };
    }

    private KeymapAssignmentResult CancelAssignmentLocked(string reason)
    {
        if (_session is null
            || _session.Phase is KeymapAssignmentSessionPhase.None
                or KeymapAssignmentSessionPhase.Completed
                or KeymapAssignmentSessionPhase.Cancelled
                or KeymapAssignmentSessionPhase.TimedOut)
        {
            return KeymapAssignmentResult.Reject("No active assignment session to cancel.");
        }

        var functionId = _session.FunctionId;
        var sessionId = _session.Id;
        var physical = _session.CapturedPhysicalInputId;
        EndSessionLocked(KeymapAssignmentSessionPhase.Cancelled, reason, raiseCancelled: true, restoreBridge: true);
        PublishDiagnosticsLocked(d => d with
        {
            CancelCount = d.CancelCount + 1,
            LastAssignmentResult = KeymapAssignmentStatus.Cancelled,
            LastAssignmentError = reason,
            CandidateStatus = KeymapAssignmentCandidateStatus.Discarded,
        });

        return new KeymapAssignmentResult(
            KeymapAssignmentStatus.Cancelled,
            reason,
            functionId,
            physical,
            SessionId: sessionId);
    }

    private void EndSessionLocked(
        KeymapAssignmentSessionPhase phase,
        string? message,
        bool raiseCancelled,
        bool restoreBridge = true)
    {
        var ending = _session;
        if (ending is null)
        {
            return;
        }

        ending.CancelTimeout();
        UnsubscribeBusLocked();

        if (restoreBridge && ending.BridgeWasArmed && _bridge is not null && !_bridge.IsArmed)
        {
            _bridge.Arm();
        }

        _session = null;
        PublishDiagnosticsLocked(d => d with
        {
            AssignmentSessionActive = false,
            ActiveSessionId = null,
            SessionPhase = phase,
            CandidateStatus = phase is KeymapAssignmentSessionPhase.Completed
                ? KeymapAssignmentCandidateStatus.Confirmed
                : KeymapAssignmentCandidateStatus.Discarded,
        });

        if (raiseCancelled && ending is not null)
        {
            Raise(AssignmentCancelled, new KeymapAssignmentEventArgs(
                KeymapAssignmentEventKind.AssignmentCancelled,
                ending.Id,
                ending.FunctionId,
                ending.CapturedPhysicalInputId,
                ending.Candidate,
                message: message));
        }
    }

    private void UnsubscribeBusLocked()
    {
        if (_bus is not null)
        {
            _bus.InputReceived -= OnBusInput;
        }
    }

    private void ScheduleTimeout(Session session, TimeSpan timeout)
    {
        if (timeout <= TimeSpan.Zero)
        {
            return;
        }

        session.TimeoutCts = new CancellationTokenSource();
        var token = session.TimeoutCts.Token;
        _ = Task.Run(async () =>
        {
            try
            {
                await Task.Delay(timeout, token).ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
                return;
            }

            lock (_gate)
            {
                if (_session?.Id != session.Id)
                {
                    return;
                }

                if (_session.Phase is not (KeymapAssignmentSessionPhase.WaitingForInput
                    or KeymapAssignmentSessionPhase.CandidateReady))
                {
                    return;
                }

                var functionId = _session.FunctionId;
                var sessionId = _session.Id;
                var physical = _session.CapturedPhysicalInputId;
                EndSessionLocked(
                    KeymapAssignmentSessionPhase.TimedOut,
                    "Assignment session timed out.",
                    raiseCancelled: false,
                    restoreBridge: true);
                PublishDiagnosticsLocked(d => d with
                {
                    TimeoutCount = d.TimeoutCount + 1,
                    LastAssignmentResult = KeymapAssignmentStatus.TimedOut,
                    LastAssignmentError = "Assignment session timed out.",
                    CandidateStatus = KeymapAssignmentCandidateStatus.Discarded,
                });

                Raise(AssignmentTimedOut, new KeymapAssignmentEventArgs(
                    KeymapAssignmentEventKind.AssignmentTimedOut,
                    sessionId,
                    functionId,
                    physical,
                    message: "Assignment session timed out."));
            }
        }, CancellationToken.None);
    }

    private void PublishDiagnostics(Func<KeymapAssignmentDiagnostics, KeymapAssignmentDiagnostics> update)
    {
        lock (_gate)
        {
            PublishDiagnosticsLocked(update);
        }
    }

    private void PublishDiagnosticsLocked(Func<KeymapAssignmentDiagnostics, KeymapAssignmentDiagnostics> update)
    {
        _diagnostics = update(_diagnostics);
        DiagnosticsChanged?.Invoke(this, EventArgs.Empty);
    }

    private void Raise(EventHandler<KeymapAssignmentEventArgs>? handler, KeymapAssignmentEventArgs args)
    {
        try
        {
            handler?.Invoke(this, args);
        }
        catch
        {
            // Never let subscribers fault the assignment path.
        }
    }

    private sealed class Session
    {
        public Session(
            Guid id,
            string functionId,
            KeymapBindingContext context,
            KeymapAssignmentReplaceStrategy preferredStrategy,
            int priority,
            IReadOnlyDictionary<string, string>? parameters,
            bool bridgeWasArmed,
            DateTimeOffset expiresUtc)
        {
            Id = id;
            FunctionId = functionId;
            Context = context;
            PreferredStrategy = preferredStrategy;
            Priority = priority;
            Parameters = parameters;
            BridgeWasArmed = bridgeWasArmed;
            ExpiresUtc = expiresUtc;
            Phase = KeymapAssignmentSessionPhase.WaitingForInput;
            StartedUtc = DateTimeOffset.UtcNow;
        }

        public Guid Id { get; }
        public string FunctionId { get; }
        public KeymapBindingContext Context { get; }
        public KeymapAssignmentReplaceStrategy PreferredStrategy { get; }
        public int Priority { get; }
        public IReadOnlyDictionary<string, string>? Parameters { get; }
        public bool BridgeWasArmed { get; }
        public DateTimeOffset StartedUtc { get; }
        public DateTimeOffset ExpiresUtc { get; }
        public KeymapAssignmentSessionPhase Phase { get; set; }
        public PhysicalInputId? CapturedPhysicalInputId { get; set; }
        public KeymapAssignmentCandidate? Candidate { get; set; }
        public PhysicalInputId? LastCaptureAttemptId { get; set; }
        public DateTimeOffset? LastCaptureAttemptUtc { get; set; }
        public bool ConsumedCapture { get; set; }
        public CancellationTokenSource? TimeoutCts { get; set; }

        public void CancelTimeout()
        {
            try
            {
                TimeoutCts?.Cancel();
                TimeoutCts?.Dispose();
            }
            catch
            {
                // ignore
            }

            TimeoutCts = null;
        }

        public KeymapAssignmentSessionState ToPublicState() =>
            new(
                Id,
                FunctionId,
                Context,
                Phase,
                StartedUtc,
                ExpiresUtc,
                PreferredStrategy,
                CapturedPhysicalInputId,
                Candidate);
    }
}
