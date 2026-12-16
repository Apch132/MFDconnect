using MFDConnect.Core.Fakes;
using MFDConnect.Shared.Contracts;
using MFDConnect.Shared.Models.Session;
using MFDConnect.Shared.Models.Telemetry;
using MFDConnect.Shared.Runtime;

namespace MFDConnect.Core.Session;

/// <summary>
/// Sole publisher of <see cref="RuntimeStateSnapshot"/> for Footer / Home / Diagnostics / MFD (008.6F).
/// Merges session orchestrator + telemetry provider into one monotonic projection.
/// </summary>
public sealed class RuntimeStateAuthority : IRuntimeStateAuthority
{
    private readonly ILauncherSessionOrchestrator? _session;
    private readonly ITelemetryProvider? _telemetry;
    private readonly object _gate = new();
    private RuntimeStateSnapshot _current = RuntimeStateSnapshot.Idle;
    private long _sequence;

    public RuntimeStateAuthority(
        ILauncherSessionOrchestrator? session = null,
        ITelemetryProvider? telemetry = null)
    {
        _session = session;
        _telemetry = telemetry;

        lock (_gate)
        {
            _current = BuildSnapshotUnlocked();
        }

        MfdRuntimeStateHub.Publish(_current);

        if (_session is not null)
        {
            _session.StateChanged += OnUpstreamChanged;
        }

        if (_telemetry is not null)
        {
            _telemetry.ConnectionStateChanged += OnUpstreamChanged;
            _telemetry.HealthChanged += OnUpstreamChanged;
        }
    }

    public RuntimeStateSnapshot Current
    {
        get
        {
            lock (_gate)
            {
                return _current;
            }
        }
    }

    public event EventHandler<RuntimeStateSnapshot>? SnapshotChanged;

    private void OnUpstreamChanged(object? sender, EventArgs e) => TryPublish();

    /// <summary>Forces a rebuild (tests / explicit refresh).</summary>
    public RuntimeStateSnapshot Refresh() => TryPublish();

    private RuntimeStateSnapshot TryPublish()
    {
        RuntimeStateSnapshot snapshot;
        lock (_gate)
        {
            snapshot = BuildSnapshotUnlocked();
            // Monotonic guard: never let an older sequence overwrite a newer one.
            if (snapshot.Sequence < _current.Sequence)
            {
                return _current;
            }

            _current = snapshot;
        }

        MfdRuntimeStateHub.Publish(snapshot);
        SafeRaise(() => SnapshotChanged?.Invoke(this, snapshot));
        return snapshot;
    }

    private RuntimeStateSnapshot BuildSnapshotUnlocked()
    {
        var sequence = Interlocked.Increment(ref _sequence);
        var timestamp = DateTimeOffset.UtcNow;

        var sessionState = _session?.State ?? SessionState.Idle;
        var sessionLabel = CoerceSessionLabel(sessionState, _session?.StatusLabel);
        var sessionFault = _session?.CurrentSession?.FaultReason
            ?? (_session?.LastStartResult?.Message is { } msg
                && sessionState == SessionState.Faulted
                    ? msg
                    : null);

        var connection = _telemetry?.ConnectionState ?? SimulatorConnectionState.Stopped;
        var health = _telemetry?.Health ?? TelemetryHealthSnapshot.Stopped();
        var telemetryState = CoerceTelemetryGlobal(connection, health.GlobalStatus);
        var connectionLabel = FormatConnectionLabel(connection, _telemetry is FakeTelemetryProvider);
        var currentStep = health.CurrentStep;
        var lastTransition = !string.IsNullOrWhiteSpace(health.LastTransitionLabel)
            ? health.LastTransitionLabel!
            : (_session?.CurrentSession?.LastTransition ?? "—");

        var faultReason = CoerceFaultReason(sessionState, connection, sessionFault, health.FaultReason, health.LastError);
        var lastError = health.LastError;

        // Invariants
        if (sessionState == SessionState.Faulted)
        {
            sessionLabel = string.IsNullOrWhiteSpace(sessionLabel) || IsStartingLabel(sessionLabel)
                ? "Faulted"
                : sessionLabel;
            if (string.IsNullOrWhiteSpace(faultReason))
            {
                faultReason = "Faulted — reason unavailable";
            }
        }

        if (sessionState is SessionState.Stopped or SessionState.Idle)
        {
            if (IsStartingLabel(sessionLabel))
            {
                sessionLabel = sessionState == SessionState.Idle ? "Idle" : "Stopped";
            }
        }

        if (connection is SimulatorConnectionState.Stopped or SimulatorConnectionState.Stopping)
        {
            if (connectionLabel.Contains("connected", StringComparison.OrdinalIgnoreCase)
                && !connectionLabel.Contains("disconnected", StringComparison.OrdinalIgnoreCase))
            {
                connectionLabel = FormatConnectionLabel(SimulatorConnectionState.Stopped, fake: false);
            }
        }

        if (connection == SimulatorConnectionState.Connected
            && telemetryState == TelemetryGlobalStatus.Stopped)
        {
            telemetryState = TelemetryGlobalStatus.Ok;
        }

        return new RuntimeStateSnapshot(
            Sequence: sequence,
            TimestampUtc: timestamp,
            SessionState: sessionState,
            SessionStatusLabel: sessionLabel,
            ConnectionState: connection,
            ConnectionStatusLabel: connectionLabel,
            TelemetryState: telemetryState,
            CurrentStep: currentStep,
            FaultReason: faultReason,
            LastError: lastError,
            LastTransition: lastTransition);
    }

    private static string CoerceSessionLabel(SessionState state, string? raw)
    {
        if (!string.IsNullOrWhiteSpace(raw))
        {
            return raw!;
        }

        return state switch
        {
            SessionState.Idle => "Idle",
            SessionState.Starting => "Starting",
            SessionState.Running => "Running",
            SessionState.Stopping => "Stopping",
            SessionState.Stopped => "Stopped",
            SessionState.Faulted => "Faulted",
            _ => state.ToString(),
        };
    }

    private static bool IsStartingLabel(string label) =>
        label.Contains("Starting", StringComparison.OrdinalIgnoreCase);

    private static TelemetryGlobalStatus CoerceTelemetryGlobal(
        SimulatorConnectionState connection,
        TelemetryGlobalStatus reported) =>
        connection switch
        {
            SimulatorConnectionState.Faulted => TelemetryGlobalStatus.Faulted,
            SimulatorConnectionState.Stopped => TelemetryGlobalStatus.Stopped,
            SimulatorConnectionState.Stopping => TelemetryGlobalStatus.Stopped,
            SimulatorConnectionState.Degraded => TelemetryGlobalStatus.Degraded,
            SimulatorConnectionState.Reconnecting => TelemetryGlobalStatus.Degraded,
            SimulatorConnectionState.WaitingForSimulator => TelemetryGlobalStatus.Degraded,
            SimulatorConnectionState.Connected => TelemetryGlobalStatus.Ok,
            _ => reported,
        };

    private static string FormatConnectionLabel(SimulatorConnectionState state, bool fake)
    {
        var text = state switch
        {
            SimulatorConnectionState.Connected => "SimConnect connected",
            SimulatorConnectionState.Degraded => "SimConnect degraded",
            SimulatorConnectionState.WaitingForSimulator => "Waiting for simulator",
            SimulatorConnectionState.Connecting => "SimConnect connecting",
            SimulatorConnectionState.Reconnecting => "SimConnect reconnecting",
            SimulatorConnectionState.Starting => "SimConnect starting",
            SimulatorConnectionState.Stopping => "SimConnect stopping",
            SimulatorConnectionState.Faulted => "SimConnect faulted",
            _ => "SimConnect disconnected",
        };

        return fake ? $"{text} (fake)" : text;
    }

    private static string? CoerceFaultReason(
        SessionState sessionState,
        SimulatorConnectionState connection,
        string? sessionFault,
        string? healthFault,
        string? lastError)
    {
        if (sessionState == SessionState.Faulted || connection == SimulatorConnectionState.Faulted)
        {
            return FirstNonEmpty(sessionFault, healthFault, lastError, "Faulted — reason unavailable");
        }

        return FirstNonEmpty(sessionFault, healthFault, lastError);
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

    private static void SafeRaise(Action raise)
    {
        try
        {
            raise();
        }
        catch
        {
            // Subscriber failures must never alter the authority / engine state.
        }
    }
}
