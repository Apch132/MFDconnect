using MFDConnect.Shared.Contracts;
using MFDConnect.Shared.Models.Configuration;
using MFDConnect.Shared.Models.Session;
using MFDConnect.Shared.Models.Telemetry;

namespace MFDConnect.Core.Session;

/// <summary>
/// Central session lifecycle authority for the Launcher.
/// <para>
/// Failure policy (004.4 · 010.2B):
/// validation errors block before Start;
/// MFD windows are created before telemetry/shared resources (SimConnect must not block visibility);
/// shared-resource failure is recorded but does not tear down visible windows;
/// instance creation errors are collected;
/// Running requires at least one Ready+Visible instance;
/// zero Ready instances → full cleanup → Faulted;
/// Faulted instances remain visible in the last session snapshot.
/// </para>
/// </summary>
public sealed class LauncherSessionOrchestrator : ILauncherSessionOrchestrator
{
    private readonly ILauncherConfigurationService _configuration;
    private readonly IDisplayProvider _displayProvider;
    private readonly ISessionStartValidator _startValidator;
    private readonly ISessionPlanner _planner;
    private readonly ISessionSharedResourceFactory _sharedResourceFactory;
    private readonly IMfdRuntimeInstanceFactory _instanceFactory;
    private readonly SemaphoreSlim _gate = new(1, 1);

    private CancellationTokenSource? _startCts;
    private ISessionSharedResources? _sharedResources;
    private readonly List<IMfdRuntimeInstance> _instances = [];
    private SessionSnapshot? _session;
    private SessionState _state = SessionState.Idle;
    private string _statusLabel = "Idle";
    private string? _stopReason;
    private string? _faultReason;
    private string? _sharedResourceWarning;
    private DateTimeOffset _lastTransitionAtUtc = DateTimeOffset.UtcNow;
    private string _lastTransition = "Idle";
    private ConfigurationId? _sessionConfigurationId;
    private string? _sessionConfigurationDisplayName;
    private UxProfileId? _sessionUxProfileId;
    private DateTimeOffset? _sessionCreatedAtUtc;
    private DateTimeOffset? _sessionStartedAtUtc;
    private SessionId? _sessionId;

    public LauncherSessionOrchestrator(
        ILauncherConfigurationService configuration,
        IDisplayProvider displayProvider,
        ISessionStartValidator startValidator,
        ISessionPlanner planner,
        ISessionSharedResourceFactory sharedResourceFactory,
        IMfdRuntimeInstanceFactory instanceFactory)
    {
        _configuration = configuration ?? throw new ArgumentNullException(nameof(configuration));
        _displayProvider = displayProvider ?? throw new ArgumentNullException(nameof(displayProvider));
        _startValidator = startValidator ?? throw new ArgumentNullException(nameof(startValidator));
        _planner = planner ?? throw new ArgumentNullException(nameof(planner));
        _sharedResourceFactory = sharedResourceFactory ?? throw new ArgumentNullException(nameof(sharedResourceFactory));
        _instanceFactory = instanceFactory ?? throw new ArgumentNullException(nameof(instanceFactory));
    }

    public SessionState State => _state;

    public string StatusLabel => _statusLabel;

    public SessionSnapshot? CurrentSession => _session;

    public SessionStartResult? LastStartResult { get; private set; }

    public SessionStopResult? LastStopResult { get; private set; }

    public bool CanStart =>
        _state is SessionState.Idle or SessionState.Stopped or SessionState.Faulted;

    public bool CanStop =>
        _state is SessionState.Starting or SessionState.Running;

    public event EventHandler? StateChanged;

    public async Task<SessionStartResult> StartAsync(CancellationToken cancellationToken = default)
    {
        if (!await _gate.WaitAsync(0, cancellationToken).ConfigureAwait(false))
        {
            var rejected = SessionStartResult.Rejected("Start refused — another session operation is in progress.", _state);
            LastStartResult = rejected;
            Notify();
            return rejected;
        }

        try
        {
            if (_state is SessionState.Starting or SessionState.Running)
            {
                var rejected = SessionStartResult.Rejected("Start refused — session already Starting or Running.", _state);
                LastStartResult = rejected;
                Notify();
                return rejected;
            }

            if (_state is SessionState.Stopping)
            {
                var rejected = SessionStartResult.Rejected("Start refused — session is Stopping.", _state);
                LastStartResult = rejected;
                Notify();
                return rejected;
            }

            _displayProvider.Refresh();

            var configuration = _configuration.Current;
            var configurationValidation = _configuration.Validate();
            var startValidation = _startValidator.Validate(configuration, configurationValidation);

            if (!startValidation.IsAllowed)
            {
                var message = startValidation.DenialReason ?? "Blocked — configuration not launchable";
                ApplyState(SessionState.Idle, message, "StartRejected");
                _session = null;
                Notify();
                var rejected = SessionStartResult.Rejected(message, SessionState.Idle, startValidation);
                LastStartResult = rejected;
                return rejected;
            }

            var plan = _planner.BuildPlan(configuration, startValidation);
            _startCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            var startToken = _startCts.Token;

            _sessionId = SessionId.CreateNew();
            _sessionCreatedAtUtc = DateTimeOffset.UtcNow;
            _sessionStartedAtUtc = null;
            _sessionConfigurationId = configuration.Id;
            _sessionConfigurationDisplayName = configuration.DisplayName;
            _sessionUxProfileId = configuration.ActiveUxProfileId;
            _stopReason = null;
            _faultReason = null;
            _sharedResourceWarning = null;
            ClearInstances();
            _sharedResources = null;

            ApplyState(SessionState.Starting, "Starting", "Idle→Starting");
            RebuildSnapshot(includeInstances: false);
            Notify();

            try
            {
                // 010.2B — windows first; SimConnect/telemetry must not gate visibility.
                var bootstrapShared = new BootstrapSessionSharedResources(plan.RequiredSharedResourceKeys);
                var created = new List<IMfdRuntimeInstance>();
                var faultedSnapshots = new List<MfdRuntimeInstanceSnapshot>();

                foreach (var planned in plan.Instances)
                {
                    startToken.ThrowIfCancellationRequested();

                    if (!planned.IsPlacementReady)
                    {
                        faultedSnapshots.Add(CreateFaultedSnapshot(
                            planned,
                            planned.ResolvedTarget?.Error ?? "Display placement unresolved."));
                        continue;
                    }

                    try
                    {
                        var instance = await _instanceFactory
                            .CreateAsync(planned, bootstrapShared, startToken)
                            .ConfigureAwait(false);

                        if (!IsReadyVisible(instance.Snapshot))
                        {
                            faultedSnapshots.Add(instance.Snapshot with
                            {
                                LifecycleState = RuntimeInstanceLifecycleState.Faulted,
                                CreationStatus = "Faulted — not visible after create",
                                LocalError = instance.Snapshot.LastWindowError
                                    ?? "Window created but not confirmed visible.",
                                IsVisible = false,
                            });
                            await SafeDisposeAsync(instance).ConfigureAwait(false);
                            continue;
                        }

                        instance.SnapshotChanged += OnInstanceSnapshotChanged;
                        created.Add(instance);
                    }
                    catch (OperationCanceledException)
                    {
                        throw;
                    }
                    catch (Exception ex)
                    {
                        faultedSnapshots.Add(CreateFaultedSnapshot(planned, ex.Message));
                    }
                }

                _instances.AddRange(created);

                var readyCount = created.Count;
                if (readyCount == 0)
                {
                    await CleanupRuntimeAsync(CancellationToken.None).ConfigureAwait(false);
                    _faultReason = faultedSnapshots.Count > 0
                        ? "No runtime instance became ready."
                        : "No runtime instance was created.";
                    ApplyState(SessionState.Faulted, "Faulted — no ready instance", "Starting→Faulted");
                    RebuildSnapshot(faultedSnapshots);
                    Notify();
                    var fault = SessionStartResult.Fault(_session, _faultReason, SessionState.Faulted);
                    LastStartResult = fault;
                    return fault;
                }

                try
                {
                    _sharedResources = await _sharedResourceFactory
                        .CreateAsync(plan, startToken)
                        .ConfigureAwait(false);
                }
                catch (OperationCanceledException)
                {
                    throw;
                }
                catch (Exception ex)
                {
                    // Visible windows remain; telemetry is degraded.
                    _sharedResourceWarning = FormatFaultReason(ex, "SharedResources");
                }

                _sessionStartedAtUtc = DateTimeOffset.UtcNow;
                ApplyState(SessionState.Running, "Running", "Starting→Running");
                RebuildSnapshot(faultedSnapshots);
                Notify();
                var message = _sharedResourceWarning is null
                    ? $"Running with {readyCount} ready instance(s)."
                    : $"Running with {readyCount} ready instance(s); shared resources degraded: {_sharedResourceWarning}";
                var ok = SessionStartResult.Ok(_session!, message);
                LastStartResult = ok;
                return ok;
            }
            catch (OperationCanceledException)
            {
                await CleanupRuntimeAsync(CancellationToken.None).ConfigureAwait(false);
                _stopReason = "Start cancelled";
                ApplyState(SessionState.Stopped, "Stopped — start cancelled", "Starting→Stopped");
                RebuildSnapshot();
                Notify();
                var cancelled = SessionStartResult.Fault(_session, "Start cancelled.", SessionState.Stopped);
                LastStartResult = cancelled;
                return cancelled;
            }
            catch (Exception ex)
            {
                await CleanupRuntimeAsync(CancellationToken.None).ConfigureAwait(false);
                _faultReason = FormatFaultReason(ex, "SessionStart");
                ApplyState(SessionState.Faulted, $"Faulted — {_faultReason}", "Starting→Faulted");
                RebuildSnapshot();
                Notify();
                var fault = SessionStartResult.Fault(_session, _faultReason, SessionState.Faulted);
                LastStartResult = fault;
                return fault;
            }
        }
        finally
        {
            _startCts?.Dispose();
            _startCts = null;
            _gate.Release();
        }
    }

    public async Task<SessionStopResult> StopAsync(CancellationToken cancellationToken = default)
    {
        _startCts?.Cancel();

        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            if (_state is SessionState.Idle or SessionState.Stopped)
            {
                var idle = SessionStopResult.Ok(_state, "Stop idempotent — already idle/stopped.", _session);
                LastStopResult = idle;
                Notify();
                return idle;
            }

            if (_state is SessionState.Faulted && _instances.Count == 0 && _sharedResources is null)
            {
                var already = SessionStopResult.Ok(_state, "Stop idempotent — already faulted with no live resources.", _session);
                LastStopResult = already;
                Notify();
                return already;
            }

            ApplyState(SessionState.Stopping, "Stopping", $"{_state}→Stopping");
            RebuildSnapshot();
            Notify();

            await CleanupRuntimeAsync(cancellationToken).ConfigureAwait(false);

            _stopReason ??= "User stop";
            ApplyState(SessionState.Stopped, "Stopped", "Stopping→Stopped");
            RebuildSnapshot();
            Notify();
            var ok = SessionStopResult.Ok(SessionState.Stopped, "Session stopped.", _session);
            LastStopResult = ok;
            return ok;
        }
        catch (Exception ex)
        {
            _faultReason = FormatFaultReason(ex, "SessionStop");
            ApplyState(SessionState.Faulted, $"Faulted during stop — {_faultReason}", "Stopping→Faulted");
            RebuildSnapshot();
            Notify();
            var fault = SessionStopResult.Ok(SessionState.Faulted, _faultReason, _session);
            LastStopResult = fault;
            return fault;
        }
        finally
        {
            _gate.Release();
        }
    }

    private void OnInstanceSnapshotChanged(object? sender, EventArgs e)
    {
        RebuildSnapshot();
        Notify();
    }

    private void ClearInstances()
    {
        foreach (var instance in _instances)
        {
            instance.SnapshotChanged -= OnInstanceSnapshotChanged;
        }

        _instances.Clear();
    }

    private async Task CleanupRuntimeAsync(CancellationToken cancellationToken)
    {
        for (var i = _instances.Count - 1; i >= 0; i--)
        {
            var instance = _instances[i];
            instance.SnapshotChanged -= OnInstanceSnapshotChanged;

            try
            {
                await instance.StopAsync(cancellationToken).ConfigureAwait(false);
            }
            catch
            {
                // Best-effort stop; continue releasing remaining resources.
            }

            try
            {
                await instance.DisposeAsync().ConfigureAwait(false);
            }
            catch
            {
                // Best-effort dispose.
            }
        }

        _instances.Clear();

        if (_sharedResources is not null)
        {
            try
            {
                await _sharedResources.DisposeAsync().ConfigureAwait(false);
            }
            catch
            {
                // Best-effort dispose.
            }

            _sharedResources = null;
        }
    }

    private void ApplyState(SessionState next, string statusLabel, string transition)
    {
        _state = next;
        _statusLabel = statusLabel;
        _lastTransition = transition;
        _lastTransitionAtUtc = DateTimeOffset.UtcNow;
    }

    private void Notify() => StateChanged?.Invoke(this, EventArgs.Empty);

    private void RebuildSnapshot(IReadOnlyList<MfdRuntimeInstanceSnapshot>? extraFaulted = null, bool includeInstances = true)
    {
        if (_sessionId is null || _sessionConfigurationId is null || _sessionUxProfileId is null || _sessionCreatedAtUtc is null)
        {
            return;
        }

        var instances = includeInstances
            ? _instances.Select(i => i.Snapshot).Concat(extraFaulted ?? []).ToList()
            : (extraFaulted?.ToList() ?? []);

        var diagnostics = new List<string>
        {
            $"state={_state}",
            $"transition={_lastTransition}",
            $"ready={instances.Count(i => i.LifecycleState == RuntimeInstanceLifecycleState.Ready)}",
            $"visible={instances.Count(i => i.IsVisible)}",
            $"faulted={instances.Count(i => i.LifecycleState == RuntimeInstanceLifecycleState.Faulted)}",
        };

        if (_sharedResources is not null)
        {
            diagnostics.Add($"shared={_sharedResources.Label}");
        }

        if (!string.IsNullOrWhiteSpace(_sharedResourceWarning))
        {
            diagnostics.Add($"sharedWarning={_sharedResourceWarning}");
        }

        if (!string.IsNullOrWhiteSpace(_faultReason))
        {
            diagnostics.Add($"fault={_faultReason}");
        }
        else if (_state is SessionState.Faulted)
        {
            // Never display Faulted with an empty fault= line.
            _faultReason = "Faulted — reason unavailable";
            diagnostics.Add($"fault={_faultReason}");
        }

        if (_stopReason is not null)
        {
            diagnostics.Add($"stop={_stopReason}");
        }

        foreach (var instance in instances.Where(i => i.WindowCreated || i.LifecycleState == RuntimeInstanceLifecycleState.Ready))
        {
            diagnostics.Add($"{instance.DisplayName}: {instance.WindowDiagnosticsSummary}");
        }

        _session = new SessionSnapshot(
            SessionId: _sessionId.Value,
            State: _state,
            CreatedAtUtc: _sessionCreatedAtUtc.Value,
            StartedAtUtc: _sessionStartedAtUtc,
            StoppedAtUtc: _state is SessionState.Stopped or SessionState.Idle ? _lastTransitionAtUtc : null,
            LastTransitionAtUtc: _lastTransitionAtUtc,
            LastTransition: _lastTransition,
            ConfigurationId: _sessionConfigurationId.Value,
            ConfigurationDisplayName: _sessionConfigurationDisplayName ?? string.Empty,
            ActiveUxProfileId: _sessionUxProfileId.Value,
            Instances: instances,
            SharedResources: _sharedResources?.ToSnapshot(),
            StopReason: _stopReason,
            FaultReason: _faultReason,
            Diagnostics: diagnostics);
    }

    private static bool IsReadyVisible(MfdRuntimeInstanceSnapshot snapshot) =>
        snapshot.LifecycleState == RuntimeInstanceLifecycleState.Ready
        && snapshot.WindowCreated
        && snapshot.IsVisible
        && !snapshot.IsClosed;

    private static string FormatFaultReason(Exception ex, string step) =>
        TelemetryFaultFormatter.FormatException(ex, step);

    private static async Task SafeDisposeAsync(IMfdRuntimeInstance instance)
    {
        try
        {
            await instance.DisposeAsync().ConfigureAwait(false);
        }
        catch
        {
            // Best-effort.
        }
    }

    private static MfdRuntimeInstanceSnapshot CreateFaultedSnapshot(PlannedMfdInstance planned, string error) =>
        new(
            RuntimeId: MfdRuntimeInstanceId.CreateNew(),
            ConfigurationInstanceId: planned.ConfigurationInstanceId,
            DisplayName: planned.DisplayName,
            LifecycleState: RuntimeInstanceLifecycleState.Faulted,
            CurrentDestinationKey: planned.InitialDestination.Key,
            DisplayAvailabilityStatus: DescribeDisplay(planned),
            HardwareAvailabilityStatus: "Associated",
            CreationStatus: "Faulted",
            LocalError: error,
            CreatedAtUtc: DateTimeOffset.UtcNow,
            WindowCreated: false,
            IsVisible: false,
            IsClosed: false,
            LastWindowTransition: "Create→Faulted",
            LastWindowError: error);

    private static string DescribeDisplay(PlannedMfdInstance planned)
    {
        if (planned.ResolvedTarget is { IsResolved: true, ObservedDisplay: { } display })
        {
            return $"{display.WindowsDisplayLabel} · {planned.ResolvedTarget.Method}";
        }

        return planned.ResolvedTarget?.Error ?? "Unresolved";
    }
}
