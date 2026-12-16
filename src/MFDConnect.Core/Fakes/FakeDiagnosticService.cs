using MFDConnect.Core.Aircraft;
using MFDConnect.Core.Diagnostics;
using MFDConnect.Shared.Contracts;
using MFDConnect.Shared.Models;
using MFDConnect.Shared.Models.Keymap;
using MFDConnect.Shared.Models.Session;
using MFDConnect.Shared.Models.Telemetry;

namespace MFDConnect.Core.Fakes;

/// <summary>
/// Diagnostics backed by live providers when available (hardware discovery, telemetry, session, aircraft state).
/// Connection / session labels are read exclusively from <see cref="IRuntimeStateAuthority"/> when wired (008.6F).
/// Runtime logs come from <see cref="IRuntimeDiagnosticLog"/> — never invented placeholders (010.2D).
/// Must not reference MFDConnect.Hardware types (dependency matrix).
/// Projects Core-only <see cref="AircraftStateDiagnostics"/> into Shared <see cref="ComponentStatus"/> strings.
/// </summary>
public sealed class FakeDiagnosticService : IDiagnosticService
{
    private readonly IHardwareProvider? _hardware;
    private readonly IHardwareDiscoveryDiagnostics? _discovery;
    private readonly ITelemetryProvider? _telemetry;
    private readonly ILauncherSessionOrchestrator? _session;
    private readonly AircraftStateService? _aircraftState;
    private readonly IRuntimeStateAuthority? _runtimeState;
    private readonly IRuntimeDiagnosticLog _log;
    private readonly IDisplayProvider? _display;
    private readonly IProfileService? _profiles;
    private readonly IBuilderLoadDiagnostics? _builder;
    private readonly IKeymapRuntimeInputBridge? _keymapBridge;
    private readonly IKeymapRuntimeProfileManager? _keymapProfiles;
    private readonly IKeymapAssignmentService? _keymapAssignment;
    private readonly IMfdLayoutService? _mfdLayout;

    private string? _lastRuntimeFingerprint;
    private string? _lastTelemetryFingerprint;
    private string? _lastSessionFingerprint;
    private string? _lastAircraftFingerprint;
    private string? _lastCollectorFingerprint;
    private string? _lastExceptionFingerprint;

    public FakeDiagnosticService()
        : this(null, null, null, null, null, null, null, null, null)
    {
    }

    public FakeDiagnosticService(IHardwareProvider? hardware, IHardwareDiscoveryDiagnostics? discovery = null)
        : this(hardware, discovery, telemetry: null, session: null, aircraftState: null, runtimeState: null)
    {
    }

    public FakeDiagnosticService(
        IHardwareProvider? hardware,
        IHardwareDiscoveryDiagnostics? discovery,
        ITelemetryProvider? telemetry)
        : this(hardware, discovery, telemetry, session: null, aircraftState: null, runtimeState: null)
    {
    }

    public FakeDiagnosticService(
        IHardwareProvider? hardware,
        IHardwareDiscoveryDiagnostics? discovery,
        ITelemetryProvider? telemetry,
        ILauncherSessionOrchestrator? session)
        : this(hardware, discovery, telemetry, session, aircraftState: null, runtimeState: null)
    {
    }

    public FakeDiagnosticService(
        IHardwareProvider? hardware,
        IHardwareDiscoveryDiagnostics? discovery,
        ITelemetryProvider? telemetry,
        ILauncherSessionOrchestrator? session,
        AircraftStateService? aircraftState)
        : this(hardware, discovery, telemetry, session, aircraftState, runtimeState: null)
    {
    }

    public FakeDiagnosticService(
        IHardwareProvider? hardware,
        IHardwareDiscoveryDiagnostics? discovery,
        ITelemetryProvider? telemetry,
        ILauncherSessionOrchestrator? session,
        AircraftStateService? aircraftState,
        IRuntimeStateAuthority? runtimeState)
        : this(hardware, discovery, telemetry, session, aircraftState, runtimeState, log: null)
    {
    }

    public FakeDiagnosticService(
        IHardwareProvider? hardware,
        IHardwareDiscoveryDiagnostics? discovery,
        ITelemetryProvider? telemetry,
        ILauncherSessionOrchestrator? session,
        AircraftStateService? aircraftState,
        IRuntimeStateAuthority? runtimeState,
        IRuntimeDiagnosticLog? log,
        IDisplayProvider? display = null,
        IProfileService? profiles = null,
        IBuilderLoadDiagnostics? builder = null,
        IKeymapRuntimeInputBridge? keymapBridge = null,
        IKeymapRuntimeProfileManager? keymapProfiles = null,
        IKeymapAssignmentService? keymapAssignment = null,
        IMfdLayoutService? mfdLayout = null)
    {
        _hardware = hardware;
        _discovery = discovery ?? hardware as IHardwareDiscoveryDiagnostics;
        _telemetry = telemetry;
        _session = session;
        _aircraftState = aircraftState;
        _runtimeState = runtimeState;
        _log = log ?? new RuntimeDiagnosticLogBuffer();
        _display = display;
        _profiles = profiles;
        _builder = builder;
        _keymapBridge = keymapBridge;
        _keymapProfiles = keymapProfiles;
        _keymapAssignment = keymapAssignment;
        _mfdLayout = mfdLayout;

        _log.Changed += OnLogChanged;

        if (_keymapBridge is not null)
        {
            _keymapBridge.DiagnosticsChanged += OnKeymapBridgeChanged;
        }

        if (_keymapProfiles is not null)
        {
            _keymapProfiles.ProfileChanged += OnKeymapProfileChanged;
            _keymapProfiles.ProfileReloaded += OnKeymapProfileChanged;
            _keymapProfiles.ReloadFailed += OnKeymapProfileChanged;
            _keymapProfiles.FallbackActivated += OnKeymapProfileChanged;
        }

        if (_keymapAssignment is not null)
        {
            _keymapAssignment.DiagnosticsChanged += OnKeymapAssignmentChanged;
        }

        if (_mfdLayout is not null)
        {
            _mfdLayout.DiagnosticsChanged += OnMfdLayoutChanged;
        }

        if (_runtimeState is not null)
        {
            _runtimeState.SnapshotChanged += OnRuntimeSnapshotChanged;
        }
        else
        {
            if (_telemetry is not null)
            {
                _telemetry.ConnectionStateChanged += OnTelemetryChanged;
                _telemetry.HealthChanged += OnTelemetryChanged;
            }

            if (_session is not null)
            {
                _session.StateChanged += OnSessionChanged;
            }
        }

        if (_aircraftState is not null)
        {
            _aircraftState.StateChanged += OnAircraftStateChanged;
            _aircraftState.AvailabilityChanged += OnAircraftAvailabilityChanged;
            _aircraftState.DegradationChanged += OnAircraftDegradationChanged;
        }

        SeedLifecycle();
        CaptureInitialSnapshots();
    }

    public event EventHandler? Changed;

    public string ConnectionStatusLabel =>
        _runtimeState?.Current.ConnectionStatusLabel
        ?? FallbackConnectionLabel();

    public IReadOnlyList<ComponentStatus> GetProviderStatuses()
    {
        string hardwareStatus;
        if (_hardware is null)
        {
            hardwareStatus = "Not wired";
        }
        else if (_discovery is not null)
        {
            var refresh = _discovery.LastRefreshUtc?.ToString("HH:mm:ss") ?? "—";
            hardwareStatus =
                $"{_discovery.LibraryName} {_discovery.LibraryVersion} · {_hardware.DeviceCount} device(s) · "
                + $"refresh {refresh} · {_discovery.LastEnumerationDuration.TotalMilliseconds:F0}ms · "
                + $"errors={_discovery.LastErrorCount}"
                + (_discovery.LastGlobalError is null ? string.Empty : " · fault");
        }
        else
        {
            hardwareStatus =
                $"OK · {_hardware.DeviceCount} device(s) · {_hardware.MfdCandidateCount} MFD candidate(s)"
                + (_hardware.HasPendingHardwareChange ? " · hot-plug pending" : string.Empty);
        }

        var telemetryStatus = _runtimeState is not null
            ? BuildTelemetryStatusFromSnapshot(_runtimeState.Current, _telemetry)
            : _telemetry is null
                ? "Disconnected"
                : BuildTelemetryStatus(_telemetry);

        var displayStatus = _display is null
            ? "Not wired"
            : _display is FakeDisplayProvider
                ? "OK · Fake"
                : "OK · Windows";

        var profileStatus = _profiles is null
            ? (_display is null && _hardware is null ? "Fake · OK" : "Not wired")
            : _profiles is FakeProfileService
                ? "Fake · OK"
                : "OK";

        return
        [
            new("DisplayProvider", displayStatus),
            new("HardwareProvider", hardwareStatus),
            new("TelemetryConnection", telemetryStatus),
            new("ProfileService", profileStatus),
            new("D1Classifier", "OK · probable-only without EDID"),
            new("DisplayTargetResolver", "OK"),
            new("HardwareClassifier", "OK · Confirmed never invented"),
            new("HardwareTargetResolver", "OK"),
            new("FunctionBindingResolver", "OK"),
            new("SimVarCatalog", BuildCatalogStatus()),
        ];
    }

    private string BuildCatalogStatus()
    {
        if (_telemetry?.Health.CollectionMetrics is { } metrics
            && metrics.CatalogDefinitionCount > 0)
        {
            return
                $"defs={metrics.CatalogDefinitionCount} · activeGroups={metrics.ActiveGroupCount} · "
                + $"RT/F/N/S={metrics.PlannedByRealtime}/{metrics.PlannedByFast}/{metrics.PlannedByNormal}/{metrics.PlannedBySlow} · "
                + $"cycle={metrics.LastCycleDuration.TotalMilliseconds:F0}ms · "
                + $"ok={metrics.SucceededThisCycle} · to={metrics.TimedOutThisCycle} · "
                + $"eng={metrics.EngineCount?.ToString() ?? "—"} · "
                + $"ac={metrics.AircraftTitle ?? "—"}";
        }

        return "009.5 multi-cadence · idle (no live collection metrics)";
    }

    public IReadOnlyList<ComponentStatus> GetServiceStatuses()
    {
        var snapshot = _runtimeState?.Current;
        var sessionStatus = snapshot is not null
            ? $"{snapshot.SessionState} · {snapshot.SessionStatusLabel}"
            : _session is null
                ? "Idle (orchestrated)"
                : $"{_session.State} · {_session.StatusLabel}";

        var aircraftStatus = _aircraftState is null
            ? "Not wired"
            : BuildAircraftStateStatus(_aircraftState);

        return
        [
            new("SessionOrchestrator", sessionStatus),
            new("AircraftState", aircraftStatus),
            new("RuntimeStateAuthority", snapshot is null ? "Not wired" : $"seq={snapshot.Sequence}"),
            new("RuntimeDiagnosticLog", $"OK · {_log.Count}/{_log.Capacity}"),
            new("Builder", _builder?.Current.Summary ?? "Not wired"),
            new("KeymapBridge", _keymapBridge?.Diagnostics.Summary ?? "Not wired"),
            new("KeymapProfile", _keymapProfiles?.Diagnostics.Summary ?? "Not wired"),
            new("KeymapAssignment", _keymapAssignment?.Diagnostics.Summary ?? "Not wired"),
            new("MfdLayout", _mfdLayout?.Diagnostics.Summary ?? "Not wired"),
            new("NavigationService", "Ready"),
            new("DiagnosticService", "OK"),
        ];
    }

    public IReadOnlyList<DiagnosticLogEntry> GetRecentLogs() => _log.GetRecent();

    private void SeedLifecycle()
    {
        if (_log.Count > 0)
        {
            return;
        }

        _log.Append("Lifecycle", "Info", "Runtime diagnostic log ready (010.2D)");
    }

    private void CaptureInitialSnapshots()
    {
        if (_runtimeState is not null)
        {
            AppendRuntimeSnapshot(_runtimeState.Current, force: true);
        }
        else
        {
            AppendTelemetryStatus(force: true);
            AppendSessionStatus(force: true);
        }

        AppendAircraftStatus(force: true);
        AppendHardwareStatus(force: true);
        AppendCollectorAndExceptions(force: true);
    }

    private string FallbackConnectionLabel()
    {
        if (_telemetry is null)
        {
            return "SimConnect disconnected";
        }

        return _telemetry.ConnectionState switch
        {
            SimulatorConnectionState.Connected => Label("SimConnect connected"),
            SimulatorConnectionState.Degraded => Label("SimConnect degraded"),
            SimulatorConnectionState.WaitingForSimulator => Label("Waiting for simulator"),
            SimulatorConnectionState.Connecting => Label("SimConnect connecting"),
            SimulatorConnectionState.Reconnecting => Label("SimConnect reconnecting"),
            SimulatorConnectionState.Starting => Label("SimConnect starting"),
            SimulatorConnectionState.Stopping => Label("SimConnect stopping"),
            SimulatorConnectionState.Faulted => Label("SimConnect faulted"),
            _ => "SimConnect disconnected",
        };

        string Label(string text) =>
            _telemetry is FakeTelemetryProvider ? $"{text} (fake)" : text;
    }

    private void OnLogChanged(object? sender, EventArgs e) => Changed?.Invoke(this, EventArgs.Empty);

    private void OnRuntimeSnapshotChanged(object? sender, RuntimeStateSnapshot e)
    {
        AppendRuntimeSnapshot(e, force: false);
        AppendCollectorAndExceptions(force: false);
        Changed?.Invoke(this, EventArgs.Empty);
    }

    private void OnTelemetryChanged(object? sender, EventArgs e)
    {
        AppendTelemetryStatus(force: false);
        AppendCollectorAndExceptions(force: false);
        Changed?.Invoke(this, EventArgs.Empty);
    }

    private void OnSessionChanged(object? sender, EventArgs e)
    {
        AppendSessionStatus(force: false);
        Changed?.Invoke(this, EventArgs.Empty);
    }

    private void OnKeymapBridgeChanged(object? sender, EventArgs e) =>
        Changed?.Invoke(this, EventArgs.Empty);

    private void OnKeymapProfileChanged(object? sender, KeymapProfileLifecycleEventArgs e) =>
        Changed?.Invoke(this, EventArgs.Empty);

    private void OnKeymapAssignmentChanged(object? sender, EventArgs e) =>
        Changed?.Invoke(this, EventArgs.Empty);

    private void OnMfdLayoutChanged(object? sender, EventArgs e) =>
        Changed?.Invoke(this, EventArgs.Empty);

    private void OnAircraftStateChanged(object? sender, Shared.Models.AircraftState.AircraftState e)
    {
        AppendAircraftStatus(force: false);
        Changed?.Invoke(this, EventArgs.Empty);
    }

    private void OnAircraftAvailabilityChanged(object? sender, EventArgs e)
    {
        AppendAircraftStatus(force: false);
        Changed?.Invoke(this, EventArgs.Empty);
    }

    private void OnAircraftDegradationChanged(object? sender, EventArgs e)
    {
        AppendAircraftStatus(force: false);
        Changed?.Invoke(this, EventArgs.Empty);
    }

    private void AppendRuntimeSnapshot(RuntimeStateSnapshot snap, bool force)
    {
        var fingerprint =
            $"{snap.Sequence}|{snap.SessionState}|{snap.ConnectionState}|{snap.TelemetryState}|{snap.FaultReason}|{snap.LastError}";
        if (!force && fingerprint == _lastRuntimeFingerprint)
        {
            return;
        }

        _lastRuntimeFingerprint = fingerprint;
        var level = snap.SessionState == SessionState.Faulted
            || snap.ConnectionState == SimulatorConnectionState.Faulted
            || snap.TelemetryState == TelemetryGlobalStatus.Faulted
                ? "Error"
                : "Info";
        _log.Append(
            "Session",
            level,
            $"seq={snap.Sequence} · session={snap.SessionState}/{snap.SessionStatusLabel} · "
            + $"conn={snap.ConnectionState}/{snap.ConnectionStatusLabel} · telemetry={snap.TelemetryState}"
            + (string.IsNullOrWhiteSpace(snap.LastTransition) ? string.Empty : $" · transition={snap.LastTransition}")
            + (string.IsNullOrWhiteSpace(snap.FaultReason) ? string.Empty : $" · fault={snap.FaultReason}"));
    }

    private void AppendTelemetryStatus(bool force)
    {
        if (_telemetry is null)
        {
            return;
        }

        var fingerprint = $"{_telemetry.ConnectionState}|{_telemetry.Health.GlobalStatus}|{_telemetry.Health.LastError}|{_telemetry.Health.FaultReason}";
        if (!force && fingerprint == _lastTelemetryFingerprint)
        {
            return;
        }

        _lastTelemetryFingerprint = fingerprint;
        var level = _telemetry.ConnectionState is SimulatorConnectionState.Faulted
            || _telemetry.Health.GlobalStatus is TelemetryGlobalStatus.Faulted
                ? "Error"
                : _telemetry.ConnectionState is SimulatorConnectionState.Degraded
                    || _telemetry.Health.GlobalStatus is TelemetryGlobalStatus.Degraded
                    ? "Warning"
                    : "Info";
        _log.Append("SimConnect", level, BuildTelemetryStatus(_telemetry));
    }

    private void AppendSessionStatus(bool force)
    {
        if (_session is null)
        {
            return;
        }

        var fingerprint = $"{_session.State}|{_session.StatusLabel}";
        if (!force && fingerprint == _lastSessionFingerprint)
        {
            return;
        }

        _lastSessionFingerprint = fingerprint;
        var level = _session.State == SessionState.Faulted ? "Error" : "Info";
        _log.Append("Session", level, $"Orchestrator · {_session.State} · {_session.StatusLabel}");
    }

    private void AppendAircraftStatus(bool force)
    {
        if (_aircraftState is null)
        {
            return;
        }

        var status = BuildAircraftStateStatus(_aircraftState);
        if (!force && status == _lastAircraftFingerprint)
        {
            return;
        }

        _lastAircraftFingerprint = status;
        _log.Append("Lifecycle", "Info", $"AircraftState · {status}");
    }

    private void AppendHardwareStatus(bool force)
    {
        if (_hardware is null)
        {
            if (force)
            {
                _log.Append("Providers", "Info", "Hardware provider not injected into diagnostics");
            }

            return;
        }

        if (_discovery is not null)
        {
            var level = _discovery.LastGlobalError is null ? "Info" : "Warning";
            _log.Append(
                "Providers",
                level,
                $"HID discovery · {_discovery.LibraryName} {_discovery.LibraryVersion} · "
                + $"{_hardware.DeviceCount} device(s) · changes={_discovery.LastChangeCount} · "
                + $"errors={_discovery.LastErrorCount} · duration={_discovery.LastEnumerationDuration.TotalMilliseconds:F0}ms"
                + (_discovery.LastGlobalError is null ? string.Empty : $" · {_discovery.LastGlobalError}"));
        }
        else if (force)
        {
            _log.Append(
                "Providers",
                "Info",
                $"HID discovery · {_hardware.DeviceCount} device(s) · {_hardware.MfdCandidateCount} MFD candidate(s)");
        }

        if (!force)
        {
            return;
        }

        foreach (var device in _hardware.GetDevices().Take(8))
        {
            _log.Append(
                "Providers",
                device.ReadError is null ? "Info" : "Warning",
                $"{device.Name} · {device.Identity.VidPidLabel} · sn={device.Identity.SerialNumber ?? "—"} · "
                + $"{device.Identity.UsageLabel} · {device.Identity.ReportLengthLabel} · "
                + $"{device.Classification} · {device.ClassificationReason} · path={device.Identity.SystemPath}",
                device.LastObservedUtc);
        }
    }

    private void AppendCollectorAndExceptions(bool force)
    {
        var health = _telemetry?.Health;
        if (health is null)
        {
            return;
        }

        if (health.CollectionMetrics is { } metrics)
        {
            var fingerprint =
                $"{metrics.ActiveGroupCount}|{metrics.SucceededThisCycle}|{metrics.TimedOutThisCycle}|{metrics.FaultedThisCycle}|{metrics.LastNamedError}|{metrics.AircraftTitle}";
            if (force || fingerprint != _lastCollectorFingerprint)
            {
                _lastCollectorFingerprint = fingerprint;
                var level = metrics.FaultedThisCycle > 0 || metrics.TimedOutThisCycle > 0 ? "Warning" : "Info";
                _log.Append(
                    "Collector",
                    level,
                    $"groups={metrics.ActiveGroupCount} · ok={metrics.SucceededThisCycle} · to={metrics.TimedOutThisCycle} · "
                    + $"fault={metrics.FaultedThisCycle} · cycle={metrics.LastCycleDuration.TotalMilliseconds:F0}ms · "
                    + $"ac={metrics.AircraftTitle ?? "—"}");

                if (metrics.GroupStates is { Count: > 0 } groups)
                {
                    var active = groups.Count(g => g.State.ToString().Equals("Active", StringComparison.OrdinalIgnoreCase));
                    _log.Append(
                        "Groups",
                        "Info",
                        $"tracked={groups.Count} · active={active} · gen={metrics.ConnectionGeneration}");
                }
            }
        }

        var exceptionText = FirstNonEmpty(
            health.CollectionMetrics?.LastTransportDiagnostic,
            health.CollectionMetrics?.LastNamedError,
            health.LastEngineSimVarFault,
            health.FaultReason,
            health.LastError);
        if (!string.IsNullOrWhiteSpace(exceptionText)
            && (force || exceptionText != _lastExceptionFingerprint))
        {
            _lastExceptionFingerprint = exceptionText;
            var level = exceptionText.Contains("UnrecognizedId", StringComparison.OrdinalIgnoreCase)
                || exceptionText.Contains("Fault", StringComparison.OrdinalIgnoreCase)
                    ? "Error"
                    : "Warning";
            _log.Append("Exceptions", level, exceptionText);
        }
    }

    private static string? FirstNonEmpty(params string?[] values)
    {
        foreach (var value in values)
        {
            if (!string.IsNullOrWhiteSpace(value))
            {
                return value;
            }
        }

        return null;
    }

    private static string BuildAircraftStateStatus(AircraftStateService aircraftState)
    {
        var d = aircraftState.Diagnostics;
        var seq = d.LastSequence?.ToString() ?? "—";
        return
            $"{d.Availability}/{d.Degradation} · conn={aircraftState.ConnectionState} · "
            + $"seq={seq} · accepted={d.PublishAcceptedCount} · suppressed={d.PublishSuppressedCount} · "
            + $"stateEvt={d.StateChangedCount} · availEvt={d.AvailabilityChangedCount} · "
            + $"degEvt={d.DegradationChangedCount} · subs={d.SubscriberCount} · drops={d.FanoutDroppedCount}";
    }

    private static string BuildTelemetryStatusFromSnapshot(RuntimeStateSnapshot snap, ITelemetryProvider? telemetry)
    {
        var status = $"{snap.ConnectionState} · {snap.TelemetryState}";
        if (!string.IsNullOrWhiteSpace(snap.CurrentStep))
        {
            status += $" · step={snap.CurrentStep}";
        }

        if (telemetry is not null)
        {
            var health = telemetry.Health;
            if (health.EffectivePublishHz is { } hz)
            {
                status += $" · {hz:0.#} Hz";
            }

            if (health.LastDataReceivedUtc is { } last)
            {
                status += $" · last={last:HH:mm:ss}";
            }

            if (telemetry is FakeTelemetryProvider fake)
            {
                status += $" · snap={fake.PublishedSnapshotCount} · evt={fake.PublishedEventCount}";
            }
        }

        if (snap.SessionState == SessionState.Faulted
            || snap.ConnectionState == SimulatorConnectionState.Faulted
            || snap.TelemetryState == TelemetryGlobalStatus.Faulted)
        {
            var fault = string.IsNullOrWhiteSpace(snap.FaultReason)
                ? "Faulted — reason unavailable"
                : snap.FaultReason;
            status += $" · fault={fault}";
        }
        else if (!string.IsNullOrWhiteSpace(snap.LastError))
        {
            status += $" · err={snap.LastError}";
        }

        status += $" · runtimeSeq={snap.Sequence}";
        return status;
    }

    private static string BuildTelemetryStatus(ITelemetryProvider telemetry)
    {
        var health = telemetry.Health;
        var status = $"{telemetry.ConnectionState} · {health.GlobalStatus}";
        if (!string.IsNullOrWhiteSpace(health.CurrentStep))
        {
            status += $" · step={health.CurrentStep}";
        }

        if (health.EffectivePublishHz is { } hz)
        {
            status += $" · {hz:0.#} Hz";
        }

        if (health.LastDataReceivedUtc is { } last)
        {
            status += $" · last={last:HH:mm:ss}";
        }

        if (health.DetectedEngineCount is { } engCount)
        {
            status += $" · eng={engCount}";
        }

        if (!string.IsNullOrWhiteSpace(health.EngineGroupLabel))
        {
            status += $" · {health.EngineGroupLabel}";
        }

        if (health.LastEngineDataUtc is { } engLast)
        {
            status += $" · engLast={engLast:HH:mm:ss}";
        }

        if (!string.IsNullOrWhiteSpace(health.LastEngineSimVarFault))
        {
            status += $" · engFault={health.LastEngineSimVarFault}";
        }

        if (health.CollectionMetrics is { } metrics)
        {
            status +=
                $" · catalog={metrics.CatalogDefinitionCount}"
                + $" · groups={metrics.ActiveGroupCount}"
                + $" · cycle={metrics.LastCycleDuration.TotalMilliseconds:F0}ms"
                + $" · ok={metrics.SucceededThisCycle}"
                + $" · to={metrics.TimedOutThisCycle}";
            if (!string.IsNullOrWhiteSpace(metrics.AircraftTitle))
            {
                status += $" · ac={metrics.AircraftTitle}";
            }

            if (!string.IsNullOrWhiteSpace(metrics.LastNamedError))
            {
                status += $" · catErr={metrics.LastNamedError}";
            }
        }

        if (telemetry is FakeTelemetryProvider fake)
        {
            status += $" · snap={fake.PublishedSnapshotCount} · evt={fake.PublishedEventCount}";
        }

        if (health.ReconnectCount > 0)
        {
            status += $" · reconnects={health.ReconnectCount}";
        }

        if (health.RetryAttempt > 0)
        {
            status += $" · retry={health.RetryAttempt}";
        }

        if (health.CurrentBackoff is { } backoff)
        {
            status += $" · backoff={backoff.TotalMilliseconds:F0}ms";
        }

        if (health.DegradedDuration is { } degradedFor)
        {
            status += $" · degradedFor={degradedFor.TotalMilliseconds:F0}ms";
        }

        if (health.LastTransitionLabel is { } transition)
        {
            status += $" · last={transition}";
        }

        if (health.DegradedReasons.Count > 0)
        {
            status += $" · degraded={string.Join(',', health.DegradedReasons)}";
        }

        var fault = health.FaultReason ?? health.LastError;
        if (health.GlobalStatus is TelemetryGlobalStatus.Faulted
            || telemetry.ConnectionState is SimulatorConnectionState.Faulted)
        {
            fault = string.IsNullOrWhiteSpace(fault) ? "Faulted — reason unavailable" : fault;
            status += $" · fault={fault}";
        }
        else if (!string.IsNullOrWhiteSpace(fault))
        {
            status += $" · err={fault}";
        }

        if (health.TransitionJournal is { Count: > 0 } journal)
        {
            status += $" · journal={journal.Count}";
        }

        return status;
    }
}
