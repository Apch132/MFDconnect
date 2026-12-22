using MFDConnect.Core.Builder;
using MFDConnect.Core.Keymap;
using MFDConnect.Core.Navigation;
using MFDConnect.Shared.Contracts;
using MFDConnect.Shared.Models.Builder;
using MFDConnect.Shared.Models.Configuration;
using MFDConnect.Shared.Models.Hardware;
using MFDConnect.Shared.Models.Keymap;
using MFDConnect.Shared.Models.Mfd;
using MFDConnect.Shared.Models.Session;

namespace MFDConnect.Core.Hardware;

/// <summary>
/// HID → PhysicalInputId → Keymap → FunctionId → Builder dispatcher (013.2).
/// Single Runtime dispatcher entry — no second dispatcher.
/// Press/release policy: buttons dispatch on Press only; Release is observed.
/// Axis / switch events update diagnostics and dispatch only when Keymap-bound.
/// An unbound peripheral OSB on HOME stays empty, including after a move.
/// </summary>
public sealed class MfdOsbNavigationBridge : IKeymapRuntimeInputBridge, IDisposable
{
    private readonly IHardwareInputBus _bus;
    private readonly IPhysicalInputAdapter _physicalAdapter;
    private readonly IKeymapRuntimeCatalog _keymapCatalog;
    private readonly IFunctionBindingResolver _bindings;
    private readonly ILauncherConfigurationService _configuration;
    private readonly IMfdNavigationEndpointRegistry _registry;
    private readonly IUiThreadMarshaler _ui;
    private readonly KeymapRuntimeBridgeDiagnosticsTracker _diagnostics;
    private readonly IMfdPageActionCatalog? _pageActions;
    private readonly IBuilderNavigationService? _builderNavigation;
    private readonly IBuilderRuntimeCatalog? _builderCatalog;
    private readonly ILauncherSessionOrchestrator? _session;
    private readonly IKeymapRuntimeProfileManager? _profiles;
    private readonly IRuntimeDiagnosticLog? _runtimeLog;
    private readonly object _dispatchGate = new();
    private long? _lastDispatchedSequence;
    private string? _lastDispatchedPhysicalId;
    private bool _disposed;
    private bool _armed = true;

    public MfdOsbNavigationBridge(
        IHardwareInputBus bus,
        IPhysicalInputAdapter physicalAdapter,
        IKeymapRuntimeCatalog keymapCatalog,
        IFunctionBindingResolver bindings,
        ILauncherConfigurationService configuration,
        IMfdNavigationEndpointRegistry registry,
        IUiThreadMarshaler ui,
        KeymapRuntimeBridgeDiagnosticsTracker? diagnostics = null,
        IMfdPageActionCatalog? pageActions = null,
        IBuilderNavigationService? builderNavigation = null,
        IBuilderRuntimeCatalog? builderCatalog = null,
        ILauncherSessionOrchestrator? session = null,
        IKeymapRuntimeProfileManager? profiles = null,
        IRuntimeDiagnosticLog? runtimeLog = null)
    {
        _bus = bus ?? throw new ArgumentNullException(nameof(bus));
        _physicalAdapter = physicalAdapter ?? throw new ArgumentNullException(nameof(physicalAdapter));
        _keymapCatalog = keymapCatalog ?? throw new ArgumentNullException(nameof(keymapCatalog));
        _bindings = bindings ?? throw new ArgumentNullException(nameof(bindings));
        _configuration = configuration ?? throw new ArgumentNullException(nameof(configuration));
        _registry = registry ?? throw new ArgumentNullException(nameof(registry));
        _ui = ui ?? throw new ArgumentNullException(nameof(ui));
        _diagnostics = diagnostics ?? new KeymapRuntimeBridgeDiagnosticsTracker();
        _pageActions = pageActions;
        _builderNavigation = builderNavigation;
        _builderCatalog = builderCatalog;
        _session = session;
        _profiles = profiles;
        _runtimeLog = runtimeLog;

        _diagnostics.SetActiveProfile(_keymapCatalog.IsReady ? _keymapCatalog.ActiveProfileId : null);
        _diagnostics.SetArmed(_armed);
        _diagnostics.Changed += OnDiagnosticsChanged;

        if (_profiles is not null)
        {
            _profiles.ProfileChanged += OnProfileLifecycle;
            _profiles.ProfileReloaded += OnProfileLifecycle;
            _profiles.FallbackActivated += OnProfileLifecycle;
        }

        if (_session is not null)
        {
            _session.StateChanged += OnSessionStateChanged;
            ApplySessionState(_session.State);
        }

        _bus.InputReceived += OnBusInput;
    }

    public bool IsArmed => _armed;

    public KeymapRuntimeBridgeDiagnostics Diagnostics => _diagnostics.Current;

    public event EventHandler? DiagnosticsChanged;

    public void Arm()
    {
        if (_disposed)
        {
            return;
        }

        _armed = true;
        _diagnostics.ResetCounters();
        _diagnostics.SetArmed(true);
        _diagnostics.SetActiveProfile(_keymapCatalog.IsReady ? _keymapCatalog.ActiveProfileId : null);
    }

    public void Disarm()
    {
        _armed = false;
        _diagnostics.SetArmed(false);
        lock (_dispatchGate)
        {
            _lastDispatchedSequence = null;
            _lastDispatchedPhysicalId = null;
        }
    }

    public void Handle(HardwareInputEvent inputEvent)
    {
        ArgumentNullException.ThrowIfNull(inputEvent);

        if (_disposed)
        {
            return;
        }

        try
        {
            HandleCore(inputEvent);
        }
        catch (Exception ex)
        {
            _diagnostics.RecordDispatch(
                KeymapDispatchStatus.Failed,
                error: Truncate(ex.Message));
        }
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _armed = false;
        _bus.InputReceived -= OnBusInput;
        _diagnostics.Changed -= OnDiagnosticsChanged;
        if (_profiles is not null)
        {
            _profiles.ProfileChanged -= OnProfileLifecycle;
            _profiles.ProfileReloaded -= OnProfileLifecycle;
            _profiles.FallbackActivated -= OnProfileLifecycle;
        }

        if (_session is not null)
        {
            _session.StateChanged -= OnSessionStateChanged;
        }

        _diagnostics.SetArmed(false);
    }

    private void OnBusInput(object? sender, HardwareInputEvent e) => Handle(e);

    private void OnProfileLifecycle(object? sender, KeymapProfileLifecycleEventArgs e) =>
        _diagnostics.SetActiveProfile(e.ActiveProfileId ?? (_keymapCatalog.IsReady ? _keymapCatalog.ActiveProfileId : null));

    private void OnSessionStateChanged(object? sender, EventArgs e)
    {
        if (_session is not null)
        {
            ApplySessionState(_session.State);
        }
    }

    private void ApplySessionState(SessionState state)
    {
        switch (state)
        {
            case SessionState.Running:
            case SessionState.Starting:
                Arm();
                break;
            case SessionState.Stopping:
            case SessionState.Stopped:
            case SessionState.Faulted:
                Disarm();
                break;
            case SessionState.Idle:
                // Keep armed for unit tests that register endpoints without starting a session.
                // Production Idle has no registered navigation endpoints → no dispatch.
                if (!_armed)
                {
                    Arm();
                }

                break;
        }
    }

    private void OnDiagnosticsChanged(object? sender, EventArgs e) =>
        DiagnosticsChanged?.Invoke(this, EventArgs.Empty);

    private void HandleCore(HardwareInputEvent inputEvent)
    {
        switch (inputEvent)
        {
            case DeviceConnectedEvent:
                _diagnostics.SetHidConnected(true);
                return;
            case DeviceDisconnectedEvent:
                _diagnostics.SetHidConnected(false, "Device disconnected.");
                _diagnostics.RecordDispatch(KeymapDispatchStatus.DeviceDisconnected);
                return;
            case DeviceFaultedEvent fault:
                _diagnostics.SetHidError(Truncate(fault.Error));
                return;
        }

        // The maintained selector is reserved. Neutral/invalid reports never reach Keymap.
        if (inputEvent is SwitchPositionChangedEvent selector
            && selector.ControlId == CarrierAceControlIds.SideSwitch)
        {
            if (CanDispatchRuntime() && ResolveInstanceId(selector.DeviceId) is { } id)
                CivilSettings.Current.Observe(id, selector.Position,
                    selector.Source.EndsWith(":baseline", StringComparison.Ordinal), _registry);

            // Reserved selector stays observe-only: diagnostics keep the unbound-switch
            // contract, and Keymap never receives the side switch.
            if (_physicalAdapter.TryNormalize(inputEvent, out var reserved))
            {
                _diagnostics.RecordInput(
                    reserved.PhysicalInputId.Value,
                    reserved.InputKind.ToString(),
                    FormatInputValue(reserved),
                    reserved.TimestampUtc);
                _diagnostics.SetHidConnected(true);
                _diagnostics.RecordDispatch(KeymapDispatchStatus.ObservedOnly);
            }

            return;
        }

        if (!_physicalAdapter.TryNormalize(inputEvent, out var normalized))
        {
            if (!string.IsNullOrWhiteSpace(inputEvent.ControlId))
            {
                _diagnostics.RecordInput(
                    inputEvent.ControlId,
                    inputEvent.GetType().Name,
                    inputValue: null,
                    inputEvent.TimestampUtc);
                _diagnostics.RecordDispatch(
                    KeymapDispatchStatus.SkippedUnknownPhysical,
                    incrementUnresolved: true,
                    error: "Unknown PhysicalInputId.");
            }

            return;
        }

        var inputValue = FormatInputValue(normalized);
        _diagnostics.RecordInput(
            normalized.PhysicalInputId.Value,
            normalized.InputKind.ToString(),
            inputValue,
            normalized.TimestampUtc);
        _diagnostics.SetHidConnected(true);
        _diagnostics.SetActiveProfile(_keymapCatalog.IsReady ? _keymapCatalog.ActiveProfileId : null);

        if (!IsDispatchEligible(normalized))
        {
            var status = normalized.Trigger == FunctionTriggerKind.Release
                ? KeymapDispatchStatus.SkippedRelease
                : KeymapDispatchStatus.ObservedOnly;
            _diagnostics.RecordDispatch(status);
            return;
        }

        if (IsDuplicateDispatch(normalized))
        {
            return;
        }

        // Resolve Keymap before session gating so unbound axis/switch stay observe-only.
        var pageHint = _builderNavigation?.Current.PageId;
        var subPageHint = _builderNavigation?.Current.SubPageId;
        var resolution = _keymapCatalog.Resolve(normalized.PhysicalInputId, pageHint, subPageHint);

        if (resolution.Status is KeymapResolutionStatus.Unbound
            && normalized.Trigger is FunctionTriggerKind.Axis or FunctionTriggerKind.SwitchPosition)
        {
            _diagnostics.RecordDispatch(KeymapDispatchStatus.ObservedOnly, incrementUnresolved: true);
            return;
        }

        if (!CanDispatchRuntime())
        {
            TraceDedicated(normalized, "Warning", "No active/armed runtime session");
            _diagnostics.RecordDispatch(KeymapDispatchStatus.SkippedNoSession);
            return;
        }

        var instanceId = ResolveInstanceId(normalized.DeviceId);
        if (instanceId is null || !_registry.TryGet(instanceId, out var navigation))
        {
            TraceDedicated(normalized, "Warning", "No registered MFD endpoint");
            _diagnostics.RecordDispatch(KeymapDispatchStatus.SkippedNoSession);
            return;
        }

        // Re-resolve with Runtime page context when navigation is available.
        var civil = navigation is ICivilEndpoint { Civil:true };
        var pageId = civil ? MfdOsbRoutes.CivilId(navigation.CurrentPage) : ResolveActivePageId(navigation) ?? pageHint;
        var subPageId = MfdOsbRoutes.Scope(navigation.CurrentPage, navigation.ContextualActions.OsbContextId,
            pageId == pageHint ? subPageHint : null);
        if (!string.Equals(pageId, pageHint, StringComparison.Ordinal)
            || !string.Equals(subPageId, subPageHint, StringComparison.Ordinal))
        {
            resolution = _keymapCatalog.Resolve(normalized.PhysicalInputId, pageId, subPageId);
        }

        TraceDedicated(normalized, resolution.IsResolved ? "Info" : "Warning",
            $"{resolution.Status} / {resolution.FunctionId ?? "no function"} / page={navigation.CurrentPage}");
        switch (resolution.Status)
        {
            case KeymapResolutionStatus.Resolved:
            case KeymapResolutionStatus.Fallback:
            {
                var functionId = resolution.FunctionId!;
                if (civil && functionId == MfdOsbRoutes.EmptyFunction) return;
                if (!TryAuthorizeOrRemapFunction(
                        navigation,
                        normalized.PhysicalInputId,
                        ref functionId))
                {
                    _diagnostics.RecordDispatch(
                        KeymapDispatchStatus.Unresolved,
                        functionId: resolution.FunctionId,
                        incrementUnresolved: true,
                        error: "Module open blocked off HOME (016.4A).");
                    return;
                }

                MarkDispatched(normalized);
                if (MfdDisplayControls.IsControl(functionId))
                {
                    // Same resolved Keymap and endpoint; no parallel HID subscriber.
                    _ui.Post(() =>
                    {
                        try
                        {
                            var display = navigation as IMfdDisplayControlEndpoint;
                            var applied = display?.TryInvokeDisplayControl(functionId) == true;
                            var state = display?.DisplayState;
                            TraceDedicated(normalized, applied ? "Info" : "Warning", applied && state is not null
                                ? $"Applied {functionId}: BRT={state.Brightness}, CONT={state.Contrast}, SYM={state.SymbolIntensity}, night={state.IsNight}, on={state.IsPowered}"
                                : display is null ? "Display endpoint unavailable" : $"{functionId} unavailable in this context");
                            _diagnostics.RecordDispatch(applied ? KeymapDispatchStatus.Dispatched : KeymapDispatchStatus.ObservedOnly,
                                functionId: functionId, incrementResolved: applied,
                                error: applied ? null : "Display control has no applicable implementation.");
                        }
                        catch (Exception ex)
                        {
                            _diagnostics.RecordDispatch(KeymapDispatchStatus.Failed, functionId: functionId,
                                error: Truncate(ex.Message));
                        }
                    });
                    return;
                }
                var explicitBinding = functionId == resolution.FunctionId;
                if (resolution.MatchedSubPageId is null && navigation.CurrentPage == MfdPageKey.Map
                    && functionId.StartsWith("mfd.map.", StringComparison.OrdinalIgnoreCase)
                    && MfdModuleNavigationRules.TryMapPhysicalToOsb(normalized.PhysicalInputId, out var edge, out var index)
                    && navigation.ContextualActions.ActiveActions.Any(a =>
                        a.Edge == edge && a.Index == index && MapOsbMenus.IsMenuLink(a.ActionId)))
                {
                    // A legacy binding beneath a moved menu link must not fire behind a blank flag.
                    if (!TryResolvePageLocalFunction(navigation, normalized.PhysicalInputId, out var link))
                    {
                        _diagnostics.RecordDispatch(KeymapDispatchStatus.Unresolved, incrementUnresolved: true);
                        return;
                    }
                    functionId = link;
                    explicitBinding = false;
                }
                Dispatch(navigation, functionId, explicitBinding);
                _diagnostics.RecordDispatch(
                    KeymapDispatchStatus.Dispatched,
                    functionId: functionId,
                    incrementResolved: true,
                    incrementFallback: resolution.Status == KeymapResolutionStatus.Fallback);
                return;
            }

            case KeymapResolutionStatus.Disabled:
                _diagnostics.RecordDispatch(
                    KeymapDispatchStatus.Disabled,
                    incrementDisabled: true);
                return;

            case KeymapResolutionStatus.Conflict:
                _diagnostics.RecordDispatch(
                    KeymapDispatchStatus.Conflict,
                    incrementConflict: true,
                    error: resolution.RejectionReason);
                return;

            case KeymapResolutionStatus.Invalid:
                _diagnostics.RecordDispatch(
                    KeymapDispatchStatus.Failed,
                    incrementUnresolved: true,
                    error: resolution.RejectionReason);
                return;

            case KeymapResolutionStatus.Unbound:
            default:
            {
                // 016.4A — off HOME, prefer Builder page-local OSB; never legacy module hops.
                if (TryResolvePageLocalFunction(
                        navigation,
                        normalized.PhysicalInputId,
                        out var localFunctionId))
                {
                    MarkDispatched(normalized);
                    Dispatch(navigation, localFunctionId);
                    _diagnostics.RecordDispatch(
                        KeymapDispatchStatus.Dispatched,
                        functionId: localFunctionId,
                        incrementResolved: true);
                    return;
                }

                if (navigation.CurrentPage != MfdContextualNavigationRules.GlobalHomePage
                    || MfdModuleNavigationRules.TryMapPhysicalToOsb(normalized.PhysicalInputId, out _, out _))
                {
                    _diagnostics.RecordDispatch(
                        KeymapDispatchStatus.Unresolved,
                        incrementUnresolved: true,
                        error: "No local OSB function (016.4A).");
                    return;
                }

                TryLegacyFallback(navigation, inputEvent, instanceId, normalized);
                return;
            }
        }
    }

    /// <summary>
    /// 016.4A — block module-open FunctionIds off HOME; remap to Builder local OSB when present.
    /// </summary>
    private bool TryAuthorizeOrRemapFunction(
        IMfdNavigationService navigation,
        PhysicalInputId physicalInputId,
        ref string functionId)
    {
        if (MfdContextualNavigationRules.IsGlobalNavigationFunction(functionId))
        {
            return true;
        }

        if (!MfdModuleNavigationRules.IsModuleOpenFunction(functionId))
        {
            return true;
        }

        if (MfdModuleNavigationRules.CanOpenModuleFrom(navigation.CurrentPage))
        {
            return true;
        }

        if (TryResolvePageLocalFunction(navigation, physicalInputId, out var localFunctionId))
        {
            functionId = localFunctionId;
            return true;
        }

        return false;
    }

    private bool TryResolvePageLocalFunction(
        IMfdNavigationService navigation,
        PhysicalInputId physicalInputId,
        out string functionId)
    {
        functionId = string.Empty;
        if (_builderCatalog is null)
        {
            return false;
        }

        if (navigation.CurrentPage == MfdContextualNavigationRules.GlobalHomePage)
        {
            return false;
        }

        if (!_builderCatalog.TryGetOsbSurfaceByRuntimeKey(
                navigation.CurrentPage,
                _builderNavigation?.Current.SubPageId,
                out var surface))
        {
            return false;
        }

        if (!MfdModuleNavigationRules.TryMapPhysicalToOsb(physicalInputId, out var edge, out var index))
        {
            return false;
        }

        var actions = navigation.ContextualActions.ActiveActions;
        if (navigation is ICivilEndpoint { Civil:true })
            surface = MfdOsbRoutes.CivilSurface(_builderCatalog,navigation.CurrentPage,
                MfdOsbRoutes.Scope(navigation.CurrentPage,navigation.ContextualActions.OsbContextId,null));
        var menu = MfdOsbRoutes.OverlayContextualLabels(surface, actions);
        var projected = MfdOsbRoutes.Project(menu, _builderCatalog,
            id => _keymapCatalog.Resolve(id, menu.PageId, MfdOsbRoutes.Scope(menu.RuntimePageKey,
                navigation.ContextualActions.OsbContextId, menu.SubPageId)));
        var slot = projected.Slots.FirstOrDefault(s => s.Edge == edge && s.Index == index);
        if (slot is null || !MfdOsbRoutes.IsLocal(slot)) return false;

        functionId = slot.FunctionId!;
        return true;
    }

    private void TryLegacyFallback(
        IMfdNavigationService navigation,
        HardwareInputEvent inputEvent,
        string instanceId,
        NormalizedPhysicalInputEvent normalized)
    {
        // Temporary residual path while config FunctionBindings migrate into Keymap.
        if (normalized.Trigger is not FunctionTriggerKind.Press and not FunctionTriggerKind.EncoderStep)
        {
            _diagnostics.RecordDispatch(KeymapDispatchStatus.Unresolved, incrementUnresolved: true);
            return;
        }

        var resolved = _bindings.Resolve(inputEvent, _configuration.Current.FunctionBindings, instanceId);
        if (!resolved.IsValid
            || resolved.Trigger is not (FunctionTriggerKind.Press or FunctionTriggerKind.EncoderStep))
        {
            _diagnostics.RecordDispatch(KeymapDispatchStatus.Unresolved, incrementUnresolved: true);
            return;
        }

        MarkDispatched(normalized);
        Dispatch(navigation, resolved.FunctionId);
        _diagnostics.RecordDispatch(
            KeymapDispatchStatus.Dispatched,
            functionId: resolved.FunctionId,
            incrementResolved: true,
            incrementFallback: true);
    }

    private void Dispatch(IMfdNavigationService navigation, string functionId, bool explicitBinding = false)
    {
        _ui.Post(() =>
        {
            try
            {
                if (functionId.StartsWith(MfdOsbRoutes.CivilPrefix, StringComparison.Ordinal))
                {
                    if (navigation is ICivilEndpoint { Civil:true } &&
                        MfdOsbRoutes.CivilChoices(navigation.CurrentPage).FirstOrDefault(c => c.Function == functionId) is { } option)
                    {
                        if (option.Target is { } target) navigation.Navigate(target);
                        else navigation.InvokePageAction(functionId);
                    }
                    return;
                }
                // Explicit MAP functions are logical commands. Builder page-action tokens
                // represent contextual slots and are interpreted only by the local route.
                if (explicitBinding && navigation.CurrentPage == MfdPageKey.Map
                    && functionId.StartsWith("mfd.map.", StringComparison.OrdinalIgnoreCase)
                    && navigation.ContextualActions.TryInvoke(functionId))
                {
                    return;
                }

                if (TryDispatchBuilder(navigation, functionId))
                {
                    return;
                }

                if (_pageActions is not null
                    && _pageActions.TryResolveFunction(functionId, out var intent)
                    && intent.Kind is not MfdNavigationIntentKind.None)
                {
                    MfdContextualNavigationDispatcher.Dispatch(navigation, intent);
                    return;
                }

                if (string.Equals(functionId, MfdNavigationFunctionIds.PageDiagnostics, StringComparison.OrdinalIgnoreCase))
                {
                    return;
                }

                _diagnostics.RecordDispatch(
                    KeymapDispatchStatus.UnknownFunction,
                    functionId: functionId,
                    error: "FunctionId unknown to Builder dispatcher.");
            }
            catch (Exception ex)
            {
                _diagnostics.RecordDispatch(
                    KeymapDispatchStatus.Failed,
                    functionId: functionId,
                    error: Truncate(ex.Message));
            }
        });
    }

    private bool TryDispatchBuilder(IMfdNavigationService navigation, string functionId)
    {
        if (_builderNavigation is null || _builderCatalog is null)
        {
            _diagnostics.RecordDispatch(
                KeymapDispatchStatus.DispatcherUnavailable,
                functionId: functionId,
                error: "Builder dispatcher unavailable.");
            return false;
        }

        if (!BuilderMigratedNavigationRoutes.IsMigrated(functionId))
        {
            return false;
        }

        SyncBuilderLocation(navigation);

        if (!_builderNavigation.TryResolveFunction(functionId, out var result))
        {
            return false;
        }

        if (result.Kind is BuilderNavigationResultKind.Invalid or BuilderNavigationResultKind.Unavailable)
        {
            return true;
        }

        return BuilderNavigationDispatcher.Dispatch(
            navigation,
            _builderCatalog,
            _builderNavigation,
            result);
    }

    private void SyncBuilderLocation(IMfdNavigationService navigation)
    {
        if (_builderCatalog is null || _builderNavigation is null)
        {
            return;
        }

        if (!_builderCatalog.TryGetPageByRuntimeKey(navigation.CurrentPage, out var page))
        {
            return;
        }

        var desired = new BuilderNavigationLocation(page.PageId, _builderNavigation.Current.SubPageId);
        if (!_builderNavigation.Current.EqualsLocation(desired))
        {
            _builderNavigation.SynchronizeLocation(desired);
        }
    }

    private string? ResolveActivePageId(IMfdNavigationService navigation)
    {
        if (_builderCatalog is not null
            && _builderCatalog.TryGetPageByRuntimeKey(navigation.CurrentPage, out var page))
        {
            return page.PageId;
        }

        return _builderNavigation?.Current.PageId;
    }

    private bool CanDispatchRuntime()
    {
        if (!_armed)
        {
            return false;
        }

        if (_session is null)
        {
            return true;
        }

        // Production: only Running. Tests may register endpoints while Idle —
        // allow when an endpoint is already registered (session windows bind only while Running).
        return _session.State is SessionState.Running or SessionState.Idle or SessionState.Starting;
    }

    private static bool IsDispatchEligible(NormalizedPhysicalInputEvent normalized) =>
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

    private bool IsDuplicateDispatch(NormalizedPhysicalInputEvent normalized)
    {
        lock (_dispatchGate)
        {
            if (normalized.SequenceNumber is { } seq
                && _lastDispatchedSequence == seq
                && string.Equals(_lastDispatchedPhysicalId, normalized.PhysicalInputId.Value, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }

            return false;
        }
    }

    private void MarkDispatched(NormalizedPhysicalInputEvent normalized)
    {
        lock (_dispatchGate)
        {
            _lastDispatchedSequence = normalized.SequenceNumber;
            _lastDispatchedPhysicalId = normalized.PhysicalInputId.Value;
        }
    }

    private string? ResolveInstanceId(string deviceId)
    {
        var cfg = _configuration.Current;
        foreach (var instance in cfg.Instances.Where(i => i.IsEnabled && i.HardwareTargetId is not null))
        {
            var target = cfg.HardwareTargets.FirstOrDefault(t => t.Id == instance.HardwareTargetId);
            if (target is null || string.IsNullOrWhiteSpace(target.ExternalId))
            {
                continue;
            }

            if (string.Equals(target.ExternalId, deviceId, StringComparison.OrdinalIgnoreCase))
            {
                return instance.Id.Value;
            }
        }

        var registered = _registry.RegisteredInstanceIds;
        return registered.Count == 1 ? registered[0] : null;
    }

    private void TraceDedicated(NormalizedPhysicalInputEvent input, string level, string message)
    {
        if (MfdDisplayControlBindings.IsDedicated(input.PhysicalInputId))
            _runtimeLog?.Append("MFD Controls", level, $"{input.PhysicalInputId.Value}: {message}");
    }

    private static string FormatInputValue(NormalizedPhysicalInputEvent normalized) =>
        normalized.Trigger switch
        {
            FunctionTriggerKind.Axis =>
                string.Create(
                    System.Globalization.CultureInfo.InvariantCulture,
                    $"raw={normalized.AxisRawValue};norm={normalized.AxisNormalizedValue}"),
            FunctionTriggerKind.SwitchPosition =>
                normalized.SwitchPosition?.ToString() ?? "-",
            FunctionTriggerKind.EncoderStep =>
                normalized.EncoderDirection?.ToString() ?? "-",
            FunctionTriggerKind.Press => "press",
            FunctionTriggerKind.Release => "release",
            _ => normalized.Trigger.ToString(),
        };

    private static string Truncate(string message) =>
        message.Length <= 240 ? message : message[..240];
}
