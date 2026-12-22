using MFDConnect.Core.Keymap;
using MFDConnect.Shared.Contracts;
using MFDConnect.Shared.Models.Hardware;
using MFDConnect.Shared.Models.Keymap;
using MFDConnect.Shared.Models.Layout;

namespace MFDConnect.Core.Layout;

/// <summary>
/// Official layout orchestration: edit layout → validate → persist → project Keymap → Runtime reload.
/// Learn-by-press selects physical location only (page/function already known).
/// </summary>
public sealed class MfdLayoutService : IMfdLayoutService
{
    private readonly IMfdLayoutDefinitionSource _source;
    private readonly IMfdLayoutDefinitionValidator _validator;
    private readonly IMfdLayoutDefinitionPersistence _persistence;
    private readonly IMfdLayoutProjector _projector;
    private readonly IMfdLayoutPageCatalog _catalog;
    private readonly IMfdLayoutKeymapMigrator _migrator;
    private readonly IKeymapDefinitionPersistence? _keymapPersistence;
    private readonly IKeymapRuntimeProfileManager? _keymapProfiles;
    private readonly IKeymapRuntimeService? _keymapRuntime;
    private readonly IPhysicalInputAdapter? _adapter;
    private readonly IHardwareInputBus? _bus;
    private readonly IKeymapRuntimeInputBridge? _bridge;
    private readonly object _gate = new();

    private MfdLayoutDefinition _current;
    private MfdLayoutDiagnostics _diagnostics;
    private CaptureSession? _session;
    private bool _bridgeWasArmed;

    public MfdLayoutService(
        IMfdLayoutDefinitionSource source,
        IMfdLayoutDefinitionValidator validator,
        IMfdLayoutDefinitionPersistence persistence,
        IMfdLayoutProjector projector,
        IMfdLayoutPageCatalog catalog,
        IMfdLayoutKeymapMigrator migrator,
        IKeymapDefinitionPersistence? keymapPersistence = null,
        IKeymapRuntimeProfileManager? keymapProfiles = null,
        IKeymapRuntimeService? keymapRuntime = null,
        IPhysicalInputAdapter? adapter = null,
        IHardwareInputBus? bus = null,
        IKeymapRuntimeInputBridge? bridge = null)
    {
        _source = source ?? throw new ArgumentNullException(nameof(source));
        _validator = validator ?? throw new ArgumentNullException(nameof(validator));
        _persistence = persistence ?? throw new ArgumentNullException(nameof(persistence));
        _projector = projector ?? throw new ArgumentNullException(nameof(projector));
        _catalog = catalog ?? throw new ArgumentNullException(nameof(catalog));
        _migrator = migrator ?? throw new ArgumentNullException(nameof(migrator));
        _keymapPersistence = keymapPersistence;
        _keymapProfiles = keymapProfiles;
        _keymapRuntime = keymapRuntime;
        _adapter = adapter;
        _bus = bus;
        _bridge = bridge;

        _current = _source.Load();
        _diagnostics = source is IMfdLayoutLoadDiagnostics loadDiag
            ? loadDiag.Current
            : MfdLayoutDiagnosticsFactory.Create(
                MfdLayoutSourceKind.EmbeddedFallback,
                _current,
                MfdLayoutStoreLoadStatus.NotFound,
                storeExists: false,
                storePath: null,
                validation: _validator.Validate(_current));

        // 013.6 — Layout is authoritative: Runtime Keymap is always aligned from layout on load.
        AlignRuntimeFromCurrentLayout_NoLock(persistArtefact: true);
    }

    public MfdLayoutDefinition Current
    {
        get
        {
            lock (_gate)
            {
                return _current;
            }
        }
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

    public MfdLayoutCaptureSessionState? ActiveSession
    {
        get
        {
            lock (_gate)
            {
                return _session?.ToPublic();
            }
        }
    }

    public bool IsSessionActive
    {
        get
        {
            lock (_gate)
            {
                return _session is not null;
            }
        }
    }

    public event EventHandler? DiagnosticsChanged;

    public IReadOnlyList<MfdLayoutFunctionCatalogEntry> GetFunctionsForPage(
        string pageId,
        string? subPageId = null) =>
        _catalog.GetFunctionsForPage(pageId, subPageId);

    public Task<MfdLayoutResult> AssignPageToPhysicalInputAsync(
        string pageId,
        PhysicalInputId physicalInputId,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        if (string.IsNullOrWhiteSpace(pageId))
        {
            return Task.FromResult(MfdLayoutResult.Reject("Page id is required."));
        }

        if (!_catalog.Catalog.TryGetPage(pageId, out var page) || !page.IsAssignableAsMainPage)
        {
            return Task.FromResult(MfdLayoutResult.Reject($"Page '{pageId}' is absent or not assignable.", pageId));
        }

        if (physicalInputId.IsEmpty)
        {
            return Task.FromResult(MfdLayoutResult.Reject("Physical input id is required.", pageId));
        }

        MfdLayoutDefinition next;
        lock (_gate)
        {
            if (_current.NavigationSlots.Any(n => n.IsEnabled && n.PhysicalInputId.Equals(physicalInputId)))
                return Task.FromResult(MfdLayoutResult.Reject("HOME / BACK reserved.", pageId));

            var pages = _current.PageAssignments
                .Where(p => !p.PhysicalInputId.Equals(physicalInputId)
                    && !string.Equals(p.PageId, pageId, StringComparison.OrdinalIgnoreCase))
                .ToList();
            pages.Add(new MfdLayoutPageAssignment(
                Id: new MfdLayoutSlotId($"layout-page-{pageId}-{physicalInputId.Value}"),
                PhysicalInputId: physicalInputId,
                PageId: page.PageId,
                PageFunctionId: page.PageFunctionId));

            next = _current with
            {
                PageAssignments = pages,
            };
        }

        return CommitLayoutAsync(
            next,
            message: $"Page '{pageId}' assigned to '{physicalInputId}'.",
            pageId: pageId,
            physicalInputId: physicalInputId,
            cancellationToken: cancellationToken);
    }

    public Task<MfdLayoutResult> AssignFunctionToPhysicalInputAsync(
        string pageId,
        string functionId,
        PhysicalInputId physicalInputId,
        string? subPageId = null,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        if (string.IsNullOrWhiteSpace(pageId))
        {
            return Task.FromResult(MfdLayoutResult.Reject("Page id is required."));
        }

        if (string.IsNullOrWhiteSpace(functionId))
        {
            return Task.FromResult(MfdLayoutResult.Reject("Function id is required.", pageId));
        }

        if (!_catalog.IsFunctionAllowed(pageId, functionId, subPageId))
        {
            return Task.FromResult(MfdLayoutResult.Reject(
                $"Function '{functionId}' is not allowed on page '{pageId}'.",
                pageId,
                functionId));
        }

        if (physicalInputId.IsEmpty)
        {
            return Task.FromResult(MfdLayoutResult.Reject("Physical input id is required.", pageId, functionId));
        }

        MfdLayoutDefinition next;
        lock (_gate)
        {
            if (_current.NavigationSlots.Any(n => n.IsEnabled && n.PhysicalInputId.Equals(physicalInputId)))
                return Task.FromResult(MfdLayoutResult.Reject("HOME / BACK reserved.", pageId));

            var functions = _current.FunctionAssignments
                .Where(f => !((f.PhysicalInputId.Equals(physicalInputId)
                              || (functionId != Navigation.MfdOsbRoutes.EmptyFunction && string.Equals(f.FunctionId, functionId, StringComparison.OrdinalIgnoreCase)))
                              && string.Equals(f.PageId, pageId, StringComparison.OrdinalIgnoreCase)
                              && string.Equals(f.SubPageId ?? "", subPageId ?? "", StringComparison.OrdinalIgnoreCase)))
                .ToList();
            functions.Add(new MfdLayoutFunctionAssignment(
                Id: new MfdLayoutSlotId($"layout-fn-{pageId}-{subPageId}-{functionId}-{physicalInputId.Value}"),
                PhysicalInputId: physicalInputId,
                PageId: pageId,
                FunctionId: functionId,
                SubPageId: subPageId));

            next = _current with { FunctionAssignments = functions };
        }

        return CommitLayoutAsync(
            next,
            message: $"Function '{functionId}' assigned on page '{pageId}' to '{physicalInputId}'.",
            pageId: pageId,
            functionId: functionId,
            physicalInputId: physicalInputId,
            cancellationToken: cancellationToken);
    }

    public MfdLayoutResult BeginLocationCapture(
        MfdLayoutCaptureTargetKind targetKind,
        string? pageId = null,
        string? functionId = null,
        string? subPageId = null,
        TimeSpan? timeout = null,
        bool replaceExistingSession = false)
    {
        lock (_gate)
        {
            if (_session is not null && !replaceExistingSession)
            {
                return MfdLayoutResult.Reject(
                    "A location capture session is already active.",
                    pageId,
                    functionId,
                    sessionId: _session.SessionId);
            }

            EndSession_NoLock(cancelBridge: true);

            if (targetKind == MfdLayoutCaptureTargetKind.Page)
            {
                if (string.IsNullOrWhiteSpace(pageId)
                    || !_catalog.Catalog.TryGetPage(pageId, out var page)
                    || !page.IsAssignableAsMainPage)
                {
                    return MfdLayoutResult.Reject($"Page '{pageId}' is absent or not assignable.", pageId);
                }
            }
            else if (targetKind == MfdLayoutCaptureTargetKind.Function)
            {
                if (string.IsNullOrWhiteSpace(pageId) || string.IsNullOrWhiteSpace(functionId))
                {
                    return MfdLayoutResult.Reject("Page id and function id are required for function capture.", pageId, functionId);
                }

                if (!_catalog.IsFunctionAllowed(pageId, functionId, subPageId))
                {
                    return MfdLayoutResult.Reject(
                        $"Function '{functionId}' is not allowed on page '{pageId}'.",
                        pageId,
                        functionId);
                }
            }
            else if (targetKind == MfdLayoutCaptureTargetKind.Navigation)
            {
                if (string.IsNullOrWhiteSpace(functionId)
                    || !_catalog.Catalog.IsNavigationFunction(functionId))
                {
                    return MfdLayoutResult.Reject($"Navigation function '{functionId}' is unknown.", functionId: functionId);
                }
            }

            _bridgeWasArmed = _bridge?.IsArmed == true;
            if (_bridgeWasArmed)
            {
                _bridge!.Disarm();
            }

            if (_bus is not null)
            {
                _bus.InputReceived += OnBusInput;
            }

            var session = new CaptureSession(
                Guid.NewGuid(),
                targetKind,
                pageId,
                functionId,
                subPageId,
                DateTimeOffset.UtcNow,
                timeout ?? TimeSpan.FromSeconds(30));
            _session = session;
            RefreshDiagnostics_NoLock();

            return MfdLayoutResult.Waiting(
                "Waiting for physical input (virtual click or hardware press).",
                pageId,
                functionId,
                session.SessionId);
        }
    }

    public MfdLayoutResult CapturePhysicalInput(PhysicalInputId physicalInputId)
    {
        lock (_gate)
        {
            if (_session is null)
            {
                return MfdLayoutResult.Reject("No active location capture session.");
            }

            if (physicalInputId.IsEmpty)
            {
                return MfdLayoutResult.Reject(
                    "Physical input id is empty.",
                    _session.PageId,
                    _session.FunctionId,
                    sessionId: _session.SessionId);
            }

            if (!_current.PhysicalInputs.Any(p => p.Id.Equals(physicalInputId)))
            {
                return MfdLayoutResult.Reject(
                    $"Physical input '{physicalInputId}' is not in the layout catalogue.",
                    _session.PageId,
                    _session.FunctionId,
                    physicalInputId,
                    sessionId: _session.SessionId);
            }

            _session = _session with
            {
                Phase = MfdLayoutCapturePhase.CandidateReady,
                CapturedPhysicalInputId = physicalInputId,
            };
            RefreshDiagnostics_NoLock();

            return MfdLayoutResult.Candidate(
                $"Captured physical location '{physicalInputId}'.",
                physicalInputId,
                _session.PageId,
                _session.FunctionId,
                _session.SessionId);
        }
    }

    public async Task<MfdLayoutResult> ConfirmCaptureAsync(CancellationToken cancellationToken = default)
    {
        CaptureSession session;
        lock (_gate)
        {
            if (_session is null || _session.CapturedPhysicalInputId is null)
            {
                return MfdLayoutResult.Reject("No capture candidate ready to confirm.");
            }

            session = _session;
            _session = _session with { Phase = MfdLayoutCapturePhase.Committing };
        }

        try
        {
            return session.TargetKind switch
            {
                MfdLayoutCaptureTargetKind.Page =>
                    await AssignPageToPhysicalInputAsync(
                        session.PageId!,
                        session.CapturedPhysicalInputId!.Value,
                        cancellationToken).ConfigureAwait(false),
                MfdLayoutCaptureTargetKind.Function =>
                    await AssignFunctionToPhysicalInputAsync(
                        session.PageId!,
                        session.FunctionId!,
                        session.CapturedPhysicalInputId!.Value,
                        session.SubPageId,
                        cancellationToken).ConfigureAwait(false),
                MfdLayoutCaptureTargetKind.Navigation =>
                    await AssignNavigationAsync(
                        session.FunctionId!,
                        session.CapturedPhysicalInputId!.Value,
                        cancellationToken).ConfigureAwait(false),
                _ => MfdLayoutResult.Reject("Unknown capture target kind."),
            };
        }
        finally
        {
            lock (_gate)
            {
                EndSession_NoLock(cancelBridge: true);
                RefreshDiagnostics_NoLock();
            }
        }
    }

    public MfdLayoutResult CancelCapture(string? reason = null)
    {
        lock (_gate)
        {
            if (_session is null)
            {
                return MfdLayoutResult.Reject("No active location capture session.");
            }

            var sessionId = _session.SessionId;
            EndSession_NoLock(cancelBridge: true);
            RefreshDiagnostics_NoLock();
            return new MfdLayoutResult(
                MfdLayoutOperationStatus.Cancelled,
                reason ?? "Location capture cancelled.",
                SessionId: sessionId);
        }
    }

    public async Task<MfdLayoutResult> UnassignPhysicalInputAsync(
        PhysicalInputId physicalInputId,
        MfdLayoutAssignmentKind? kind = null,
        string? pageId = null,
        CancellationToken cancellationToken = default)
    {
        MfdLayoutDefinition next;
        lock (_gate)
        {
            var nav = _current.NavigationSlots.ToList();
            var pages = _current.PageAssignments.ToList();
            var functions = _current.FunctionAssignments.ToList();

            if (kind is null or MfdLayoutAssignmentKind.Navigation)
            {
                nav = nav.Where(n => !n.PhysicalInputId.Equals(physicalInputId)).ToList();
            }

            if (kind is null or MfdLayoutAssignmentKind.Page)
            {
                pages = pages.Where(p => !p.PhysicalInputId.Equals(physicalInputId)).ToList();
            }

            if (kind is null or MfdLayoutAssignmentKind.Function)
            {
                functions = functions
                    .Where(f => !(f.PhysicalInputId.Equals(physicalInputId)
                                  && (pageId is null
                                      || string.Equals(f.PageId, pageId, StringComparison.OrdinalIgnoreCase))))
                    .ToList();
            }

            next = _current with
            {
                NavigationSlots = nav,
                PageAssignments = pages,
                FunctionAssignments = functions,
            };
        }

        return await CommitLayoutAsync(
            next,
            message: $"Unassigned physical input '{physicalInputId}'.",
            pageId: pageId,
            physicalInputId: physicalInputId,
            cancellationToken: cancellationToken).ConfigureAwait(false);
    }

    internal Task<MfdLayoutResult> SaveCivilAsync(IReadOnlyDictionary<string,string> metadata) =>
        CommitLayoutAsync(Current with { Metadata = metadata }, message: "Civil layout applied.");

    public Task<MfdLayoutResult> ApplyAsync(CancellationToken cancellationToken = default)
    {
        MfdLayoutDefinition current;
        lock (_gate)
        {
            current = _current;
        }

        return CommitLayoutAsync(
            current,
            message: "Layout applied to Runtime Keymap projection.",
            cancellationToken: cancellationToken);
    }

    public async Task<MfdLayoutResult> ResetToDefaultAsync(CancellationToken cancellationToken = default)
    {
        var civil = Current.EffectiveMetadata.Where(x => x.Key.StartsWith("civil.", StringComparison.Ordinal)).ToArray();
        if (civil.Length > 0)
        {
            var defaults = DefaultMfdLayoutDefinitionFactory.Create();
            return await CommitLayoutAsync(defaults with { Metadata = defaults.EffectiveMetadata.Concat(civil)
                .ToDictionary(x => x.Key,x => x.Value) }, cancellationToken:cancellationToken).ConfigureAwait(false);
        }
        var reset = await _persistence.ResetAsync(cancellationToken).ConfigureAwait(false);
        if (!reset.Succeeded || reset.Definition is null)
        {
            return MfdLayoutResult.Fail(reset.Message ?? "Unable to reset layout.", saveStatus: MfdLayoutStoreSaveStatus.Failed);
        }

        return await CommitLayoutAsync(
            reset.Definition,
            message: "Layout reset to embedded default.",
            alreadySaved: true,
            cancellationToken: cancellationToken).ConfigureAwait(false);
    }

    public async Task<MfdLayoutResult> MigrateFromKeymapAsync(
        KeymapDefinition? keymap = null,
        CancellationToken cancellationToken = default)
    {
        keymap ??= _keymapRuntime?.Definition ?? DefaultKeymapDefinitionFactory.Create();
        var migration = _migrator.Migrate(keymap);
        if (!migration.Succeeded || migration.Layout is null)
        {
            return MfdLayoutResult.Fail(migration.Summary);
        }

        var result = await CommitLayoutAsync(
            migration.Layout,
            message: migration.Summary,
            migrationApplied: true,
            cancellationToken: cancellationToken).ConfigureAwait(false);

        return result with { MigrationApplied = true };
    }

    public MfdLayoutResult Reload()
    {
        var loaded = _source.Load();
        MfdLayoutProjectionStatus projectionStatus;
        lock (_gate)
        {
            _current = loaded;
            if (_source is IMfdLayoutLoadDiagnostics loadDiag)
            {
                _diagnostics = loadDiag.Current;
            }

            projectionStatus = AlignRuntimeFromCurrentLayout_NoLock(persistArtefact: true);
            RefreshDiagnostics_NoLock(projectionStatus: projectionStatus);
        }

        DiagnosticsChanged?.Invoke(this, EventArgs.Empty);
        return MfdLayoutResult.Ok(
            "Layout reloaded and Runtime Keymap aligned.",
            layout: loaded,
            validation: _validator.Validate(loaded),
            saveStatus: MfdLayoutStoreSaveStatus.NotAttempted,
            projectionStatus: projectionStatus);
    }

    private async Task<MfdLayoutResult> AssignNavigationAsync(
        string functionId,
        PhysicalInputId physicalInputId,
        CancellationToken cancellationToken)
    {
        MfdLayoutDefinition next;
        lock (_gate)
        {
            var nav = _current.NavigationSlots
                .Where(n => !n.PhysicalInputId.Equals(physicalInputId)
                            && !string.Equals(n.FunctionId, functionId, StringComparison.OrdinalIgnoreCase))
                .ToList();
            var pages = _current.PageAssignments
                .Where(p => !p.PhysicalInputId.Equals(physicalInputId))
                .ToList();
            nav.Add(new MfdLayoutNavigationSlot(
                Id: new MfdLayoutSlotId($"layout-nav-{functionId}-{physicalInputId.Value}"),
                PhysicalInputId: physicalInputId,
                FunctionId: functionId));

            next = _current with
            {
                NavigationSlots = nav,
                PageAssignments = pages,
            };
        }

        return await CommitLayoutAsync(
            next,
            message: $"Navigation '{functionId}' assigned to '{physicalInputId}'.",
            functionId: functionId,
            physicalInputId: physicalInputId,
            cancellationToken: cancellationToken).ConfigureAwait(false);
    }

    private async Task<MfdLayoutResult> CommitLayoutAsync(
        MfdLayoutDefinition layout,
        string? message = null,
        string? pageId = null,
        string? functionId = null,
        PhysicalInputId? physicalInputId = null,
        bool alreadySaved = false,
        bool migrationApplied = false,
        CancellationToken cancellationToken = default)
    {
        var validation = _validator.Validate(layout);
        if (!validation.IsValid)
        {
            return MfdLayoutResult.Reject(
                $"Layout rejected ({validation.ErrorCount} error(s)).",
                pageId,
                functionId,
                physicalInputId,
                validation);
        }

        var snapshot = Current;
        MfdLayoutStoreSaveStatus saveStatus = MfdLayoutStoreSaveStatus.NotAttempted;

        if (!alreadySaved)
        {
            var save = await _persistence.SaveAsync(layout, cancellationToken).ConfigureAwait(false);
            saveStatus = save.Status;
            if (!save.Succeeded)
            {
                return MfdLayoutResult.Fail(
                    save.Message ?? "Unable to persist layout.",
                    pageId,
                    functionId,
                    physicalInputId,
                    saveStatus: save.Status);
            }
        }
        else
        {
            saveStatus = MfdLayoutStoreSaveStatus.Succeeded;
        }

        var projected = _projector.Project(layout);
        var projectionStatus = MfdLayoutProjectionStatus.NotAttempted;

        if (_keymapPersistence is not null)
        {
            var keymapSave = await _keymapPersistence.SaveAsync(projected, cancellationToken).ConfigureAwait(false);
            if (!keymapSave.Succeeded)
            {
                // Roll layout file back to previous snapshot when possible.
                _ = await _persistence.SaveAsync(snapshot, cancellationToken).ConfigureAwait(false);
                return MfdLayoutResult.Fail(
                    keymapSave.Message ?? "Unable to persist projected Keymap.",
                    pageId,
                    functionId,
                    physicalInputId,
                    rolledBack: true,
                    saveStatus: saveStatus,
                    projectionStatus: MfdLayoutProjectionStatus.RolledBack);
            }
        }

        if (_keymapProfiles is not null)
        {
            var activation = _keymapProfiles.ReplaceDefinition(projected);
            if (activation.Status != KeymapProfileActivationStatus.Succeeded)
            {
                if (_keymapPersistence is not null)
                {
                    var previousKeymap = _projector.Project(snapshot);
                    _ = await _keymapPersistence.SaveAsync(previousKeymap, cancellationToken).ConfigureAwait(false);
                    _ = _keymapProfiles.ReplaceDefinition(previousKeymap);
                }

                _ = await _persistence.SaveAsync(snapshot, cancellationToken).ConfigureAwait(false);

                lock (_gate)
                {
                    _current = snapshot;
                    RefreshDiagnostics_NoLock(
                        projectionStatus: MfdLayoutProjectionStatus.RolledBack,
                        migrationApplied: migrationApplied);
                }

                return MfdLayoutResult.Fail(
                    $"Runtime Keymap reload failed: {activation.Status}.",
                    pageId,
                    functionId,
                    physicalInputId,
                    rolledBack: true,
                    saveStatus: saveStatus,
                    projectionStatus: MfdLayoutProjectionStatus.RolledBack);
            }

            projectionStatus = MfdLayoutProjectionStatus.Succeeded;
        }
        else if (_keymapRuntime is not null)
        {
            if (!_keymapRuntime.TryApplyDefinition(projected, out _))
            {
                _ = await _persistence.SaveAsync(snapshot, cancellationToken).ConfigureAwait(false);
                lock (_gate)
                {
                    _current = snapshot;
                    RefreshDiagnostics_NoLock(projectionStatus: MfdLayoutProjectionStatus.RolledBack);
                }

                return MfdLayoutResult.Fail(
                    "Runtime Keymap apply failed.",
                    pageId,
                    functionId,
                    physicalInputId,
                    rolledBack: true,
                    saveStatus: saveStatus,
                    projectionStatus: MfdLayoutProjectionStatus.RolledBack);
            }

            projectionStatus = MfdLayoutProjectionStatus.Succeeded;
        }
        else
        {
            projectionStatus = MfdLayoutProjectionStatus.Succeeded;
        }

        lock (_gate)
        {
            _current = layout;
            RefreshDiagnostics_NoLock(
                projectionStatus: projectionStatus,
                migrationApplied: migrationApplied,
                saveStatus: saveStatus);
        }

        DiagnosticsChanged?.Invoke(this, EventArgs.Empty);

        return MfdLayoutResult.Ok(
            message,
            pageId,
            functionId,
            physicalInputId,
            layout,
            projected,
            validation,
            migrationApplied,
            saveStatus,
            projectionStatus);
    }

    /// <summary>
    /// Makes Runtime Keymap match the current Layout (013.6 authority rule).
    /// Optionally rewrites the projected keymap artefact so disk cannot drift from Layout.
    /// </summary>
    private MfdLayoutProjectionStatus AlignRuntimeFromCurrentLayout_NoLock(bool persistArtefact)
    {
        var validation = _validator.Validate(_current);
        if (!validation.IsValid)
        {
            RefreshDiagnostics_NoLock(projectionStatus: MfdLayoutProjectionStatus.NotAttempted);
            return MfdLayoutProjectionStatus.NotAttempted;
        }

        var projected = _projector.Project(_current);

        if (persistArtefact && _keymapPersistence is not null)
        {
            try
            {
                var save = _keymapPersistence.SaveAsync(projected).GetAwaiter().GetResult();
                if (!save.Succeeded)
                {
                    RefreshDiagnostics_NoLock(projectionStatus: MfdLayoutProjectionStatus.Failed);
                    return MfdLayoutProjectionStatus.Failed;
                }
            }
            catch
            {
                RefreshDiagnostics_NoLock(projectionStatus: MfdLayoutProjectionStatus.Failed);
                return MfdLayoutProjectionStatus.Failed;
            }
        }

        if (_keymapProfiles is not null)
        {
            var activation = _keymapProfiles.ReplaceDefinition(projected);
            var status = activation.Status == KeymapProfileActivationStatus.Succeeded
                ? MfdLayoutProjectionStatus.Succeeded
                : MfdLayoutProjectionStatus.Failed;
            RefreshDiagnostics_NoLock(projectionStatus: status);
            return status;
        }

        if (_keymapRuntime is not null)
        {
            var status = _keymapRuntime.TryApplyDefinition(projected, out _)
                ? MfdLayoutProjectionStatus.Succeeded
                : MfdLayoutProjectionStatus.Failed;
            RefreshDiagnostics_NoLock(projectionStatus: status);
            return status;
        }

        RefreshDiagnostics_NoLock(projectionStatus: MfdLayoutProjectionStatus.Succeeded);
        return MfdLayoutProjectionStatus.Succeeded;
    }

    private void OnBusInput(object? sender, HardwareInputEvent e)
    {
        if (_adapter is null)
        {
            return;
        }

        if (!_adapter.TryNormalize(e, out var normalized))
        {
            return;
        }

        // Capturable: press / encoder / switch / axis — ignore release/hold.
        if (normalized.Trigger is not (
                FunctionTriggerKind.Press
                or FunctionTriggerKind.EncoderStep
                or FunctionTriggerKind.SwitchPosition
                or FunctionTriggerKind.Axis))
        {
            return;
        }

        _ = CapturePhysicalInput(normalized.PhysicalInputId);
    }

    private void EndSession_NoLock(bool cancelBridge)
    {
        if (_bus is not null)
        {
            _bus.InputReceived -= OnBusInput;
        }

        _session = null;

        if (cancelBridge && _bridgeWasArmed && _bridge is not null)
        {
            _bridge.Arm();
            _bridgeWasArmed = false;
        }
    }

    private void RefreshDiagnostics_NoLock(
        MfdLayoutProjectionStatus? projectionStatus = null,
        bool? migrationApplied = null,
        MfdLayoutStoreSaveStatus? saveStatus = null)
    {
        var validation = _validator.Validate(_current);
        var baseDiag = _diagnostics;
        var persistenceDiag = _persistence.Diagnostics;
        _diagnostics = MfdLayoutDiagnosticsFactory.Create(
            baseDiag.ActiveSource == MfdLayoutSourceKind.EmbeddedFallback && baseDiag.StoreExists
                ? MfdLayoutSourceKind.Persisted
                : baseDiag.ActiveSource,
            _current,
            baseDiag.StoreStatus != MfdLayoutStoreLoadStatus.NotFound
                ? baseDiag.StoreStatus
                : persistenceDiag.StoreStatus,
            baseDiag.StoreExists || persistenceDiag.StoreExists,
            baseDiag.StorePath ?? persistenceDiag.StorePath,
            validation,
            fallbackReason: baseDiag.LastFallbackReason ?? persistenceDiag.LastFallbackReason,
            saveStatus: saveStatus ?? persistenceDiag.SaveStatus,
            resetStatus: persistenceDiag.ResetStatus,
            projectionStatus: projectionStatus ?? baseDiag.ProjectionStatus,
            recoveryTriggered: baseDiag.RecoveryTriggered || persistenceDiag.RecoveryTriggered,
            recoveryReason: baseDiag.RecoveryReason ?? persistenceDiag.RecoveryReason,
            backupPath: baseDiag.BackupPath ?? persistenceDiag.BackupPath,
            migrationApplied: migrationApplied ?? baseDiag.MigrationApplied,
            migrationSummary: baseDiag.MigrationSummary ?? persistenceDiag.MigrationSummary,
            sessionActive: _session is not null,
            capturePhase: _session?.Phase ?? MfdLayoutCapturePhase.Idle,
            captureTargetKind: _session?.TargetKind,
            selectedPageId: _session?.PageId,
            selectedFunctionId: _session?.FunctionId,
            capturedPhysicalInputId: _session?.CapturedPhysicalInputId?.Value);
    }

    private sealed record CaptureSession(
        Guid SessionId,
        MfdLayoutCaptureTargetKind TargetKind,
        string? PageId,
        string? FunctionId,
        string? SubPageId,
        DateTimeOffset StartedAtUtc,
        TimeSpan Timeout,
        MfdLayoutCapturePhase Phase = MfdLayoutCapturePhase.WaitingForPhysicalInput,
        PhysicalInputId? CapturedPhysicalInputId = null)
    {
        public DateTimeOffset? ExpiresAtUtc => StartedAtUtc + Timeout;

        public MfdLayoutCaptureSessionState ToPublic() =>
            new(
                SessionId,
                Phase,
                TargetKind,
                PageId,
                FunctionId,
                SubPageId,
                CapturedPhysicalInputId,
                StartedAtUtc,
                ExpiresAtUtc);
    }
}
