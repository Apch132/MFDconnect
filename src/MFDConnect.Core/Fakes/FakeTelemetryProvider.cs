using MFDConnect.Core.Telemetry;
using MFDConnect.Shared.Contracts;
using MFDConnect.Shared.Models.Telemetry;
using MFDConnect.Shared.Models.Telemetry.Raw;

namespace MFDConnect.Core.Fakes;

/// <summary>
/// Deterministic in-process telemetry provider — no SimConnect SDK, no MSFS.
/// Common pipeline: generate raw → ingress → normalize/map → cadenced publish → events.
/// 006.5 adds bounded reconnect / WaitingForSimulator backoff, Stop/cancel settlement, enriched health.
/// </summary>
public sealed class FakeTelemetryProvider : ITelemetryProvider, ISimulatorCommandPort, IDisposable, IAsyncDisposable
{
    private static readonly IReadOnlyList<TelemetryCapability> DefaultCapabilities =
    [
        new("kernel.session", CompatibilityKind.Supported, TelemetryCategory.SessionIdentity, "Session identity"),
        new("kernel.position", CompatibilityKind.Supported, TelemetryCategory.PositionOrientation, "Position"),
        new("kernel.speeds", CompatibilityKind.Supported, TelemetryCategory.Speeds, "Speeds"),
        new("kernel.altitude", CompatibilityKind.Partial, TelemetryCategory.Altitude, "Altitude", "Radio altitude unavailable"),
        new("commands.*", CompatibilityKind.NotImplemented, Notes: "No avionics command catalogue in 006.5"),
    ];

    private readonly FakeTelemetryOptions _options;
    private readonly TimeProvider _time;
    private readonly object _gate = new();
    private readonly List<string> _degradedReasons = [];
    private readonly FakeTelemetryWorkingState _working = new();
    private readonly RawTelemetryIngress _ingress = new();
    private readonly PublishRateTracker _publishRate;

    private SimulatorConnectionState _connectionState = SimulatorConnectionState.Stopped;
    private TelemetryHealthSnapshot _health = TelemetryHealthSnapshot.Stopped();
    private AircraftStateSnapshot? _latestSnapshot;
    private CancellationTokenSource? _runCts;
    private Task? _runTask;
    private Task? _startTask;
    private long _generationSequence;
    private long _snapshotSequence;
    private long _eventSequence;
    private long _publishedSnapshotCount;
    private long _publishedEventCount;
    private int _reconnectCount;
    private int _retryAttempt;
    private TimeSpan? _currentBackoff;
    private DateTimeOffset? _nextRetryUtc;
    private DateTimeOffset? _degradedSinceUtc;
    private DateTimeOffset? _lastTransitionUtc;
    private string? _lastTransitionLabel;
    private DateTimeOffset? _lastConnectedUtc;
    private DateTimeOffset? _lastDataReceivedUtc;
    private DateTimeOffset? _lastSnapshotPublishedUtc;
    private string? _lastError;
    private SimulatorPresence _presence = SimulatorPresence.Unknown;
    private bool _endpointAvailable;
    private bool _disposed;
    private bool _publishingEnabled;
    private bool _eventsArmed;
    private int _stopEpoch;

    public FakeTelemetryProvider()
        : this(new FakeTelemetryOptions())
    {
    }

    public FakeTelemetryProvider(FakeTelemetryOptions options)
    {
        _options = options ?? throw new ArgumentNullException(nameof(options));
        _options.Validate();
        _time = _options.TimeProvider;
        _publishRate = new PublishRateTracker(_time);
        _endpointAvailable = _options.SimulatorAvailableOnStart;
        Capabilities = DefaultCapabilities;
        RebuildHealth_NoLock();
    }

    public SimulatorConnectionState ConnectionState
    {
        get
        {
            lock (_gate)
            {
                return _connectionState;
            }
        }
    }

    public TelemetryHealthSnapshot Health
    {
        get
        {
            lock (_gate)
            {
                return _health;
            }
        }
    }

    public AircraftStateSnapshot? LatestSnapshot
    {
        get
        {
            lock (_gate)
            {
                return _latestSnapshot;
            }
        }
    }

    public IReadOnlyList<TelemetryCapability> Capabilities { get; }

    /// <summary>Monotonic published snapshot count for the current session.</summary>
    public long PublishedSnapshotCount
    {
        get
        {
            lock (_gate)
            {
                return _publishedSnapshotCount;
            }
        }
    }

    /// <summary>Monotonic published event count for the current session.</summary>
    public long PublishedEventCount
    {
        get
        {
            lock (_gate)
            {
                return _publishedEventCount;
            }
        }
    }

    /// <summary>Internal generation sequence (receive side), distinct from publish sequence.</summary>
    public long GenerationSequence
    {
        get
        {
            lock (_gate)
            {
                return _generationSequence;
            }
        }
    }

    /// <summary>Raw frames accepted by the shared ingress port.</summary>
    public long RawIngressSubmitCount
    {
        get
        {
            lock (_gate)
            {
                return _ingress.SubmitCount;
            }
        }
    }

    /// <summary>Raw frames coalesced (latest-wins) before publication.</summary>
    public long RawIngressCoalescedDropCount
    {
        get
        {
            lock (_gate)
            {
                return _ingress.CoalescedDropCount;
            }
        }
    }

    /// <summary>Fake endpoint presence used by auto-wait / auto-reconnect policies.</summary>
    public bool EndpointAvailable
    {
        get
        {
            lock (_gate)
            {
                return _endpointAvailable;
            }
        }
    }

    public event EventHandler? ConnectionStateChanged;

    public event EventHandler? HealthChanged;

    public event EventHandler<AircraftStateSnapshot>? SnapshotUpdated;

    public event EventHandler<TelemetryEvent>? TelemetryEventRaised;

    public Task StartAsync(CancellationToken cancellationToken = default)
    {
        ThrowIfDisposed();
        cancellationToken.ThrowIfCancellationRequested();

        Task startTask;
        lock (_gate)
        {
            if (_connectionState is SimulatorConnectionState.Faulted)
            {
                throw new InvalidOperationException(
                    "Telemetry is Faulted; call StopAsync before StartAsync.");
            }

            if (_connectionState is not SimulatorConnectionState.Stopped)
            {
                return _startTask ?? Task.CompletedTask;
            }

            Transition_NoLock(SimulatorConnectionState.Starting);
            _publishingEnabled = true;
            _eventsArmed = true;
            _endpointAvailable = _options.SimulatorAvailableOnStart;
            _runCts = new CancellationTokenSource();
            var runToken = _runCts.Token;
            startTask = RunStartupAsync(cancellationToken, runToken);
            _startTask = startTask;
            _runTask = ContinueWithPipelineLoopsAsync(startTask, runToken);
        }

        return startTask;
    }

    public async Task StopAsync(CancellationToken cancellationToken = default)
    {
        ThrowIfDisposed();
        cancellationToken.ThrowIfCancellationRequested();

        CancellationTokenSource? cts;
        Task? runTask;
        int epoch;
        lock (_gate)
        {
            if (_connectionState is SimulatorConnectionState.Stopped)
            {
                return;
            }

            epoch = ++_stopEpoch;
            BeginStop_NoLock();
            cts = _runCts;
            runTask = _runTask;
        }

        try
        {
            cts?.Cancel();
        }
        catch (ObjectDisposedException)
        {
        }

        if (runTask is not null)
        {
            try
            {
                await runTask.WaitAsync(cancellationToken).ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
            }
            catch (Exception)
            {
            }
        }

        lock (_gate)
        {
            if (epoch != _stopEpoch)
            {
                return;
            }

            CompleteStop_NoLock();
        }
    }

    /// <summary>Signals that the fake simulator endpoint became available (Waiting → Connecting → Connected).</summary>
    public Task SignalSimulatorAvailableAsync(CancellationToken cancellationToken = default)
    {
        ThrowIfDisposed();
        cancellationToken.ThrowIfCancellationRequested();

        lock (_gate)
        {
            _endpointAvailable = true;
            _presence = SimulatorPresence.Detected;
            if (_connectionState is not SimulatorConnectionState.WaitingForSimulator)
            {
                RebuildHealth_NoLock();
                RaiseHealthChanged();
                return Task.CompletedTask;
            }

            ClearRetrySchedule_NoLock();
            if (!TryTransition_NoLock(SimulatorConnectionState.Connecting))
            {
                return Task.CompletedTask;
            }
        }

        return CompleteConnectAsync(cancellationToken);
    }

    /// <summary>
    /// Sets fake endpoint availability for auto-wait / auto-reconnect policies.
    /// When set true while WaitingForSimulator, progresses toward Connected.
    /// </summary>
    public Task SetEndpointAvailableAsync(bool available, CancellationToken cancellationToken = default)
    {
        ThrowIfDisposed();
        cancellationToken.ThrowIfCancellationRequested();

        if (available)
        {
            return SignalSimulatorAvailableAsync(cancellationToken);
        }

        lock (_gate)
        {
            _endpointAvailable = false;
            if (_connectionState is SimulatorConnectionState.WaitingForSimulator)
            {
                _presence = SimulatorPresence.Waiting;
            }
            else if (_connectionState is SimulatorConnectionState.Connected or SimulatorConnectionState.Degraded)
            {
                _presence = SimulatorPresence.Absent;
            }

            RebuildHealth_NoLock();
            RaiseHealthChanged();
        }

        return Task.CompletedTask;
    }

    /// <summary>Simulates link loss from Connected/Degraded → Reconnecting.</summary>
    public void SimulateConnectionLoss()
    {
        ThrowIfDisposed();
        lock (_gate)
        {
            if (_connectionState is SimulatorConnectionState.Connected or SimulatorConnectionState.Degraded)
            {
                _presence = SimulatorPresence.Absent;
                _reconnectCount++;
                _degradedReasons.Clear();
                _retryAttempt = 0;
                ClearRetrySchedule_NoLock();
                MarkDegradedWindow_NoLock();
                TryTransition_NoLock(SimulatorConnectionState.Reconnecting);
            }
        }
    }

    /// <summary>Completes a reconnect attempt toward Connected (or Waiting when presence absent).</summary>
    public async Task SimulateReconnectAsync(bool simulatorPresent = true, CancellationToken cancellationToken = default)
    {
        ThrowIfDisposed();
        cancellationToken.ThrowIfCancellationRequested();

        lock (_gate)
        {
            if (_connectionState is not SimulatorConnectionState.Reconnecting)
            {
                return;
            }

            if (!simulatorPresent)
            {
                _endpointAvailable = false;
                _presence = SimulatorPresence.Waiting;
                ClearRetrySchedule_NoLock();
                TryTransition_NoLock(SimulatorConnectionState.WaitingForSimulator);
                return;
            }
        }

        if (_options.ReconnectDelay > TimeSpan.Zero)
        {
            await Task.Delay(_options.ReconnectDelay, _time, cancellationToken).ConfigureAwait(false);
        }

        CompleteReconnectSuccess(cancellationToken);
    }

    public void SimulateDegraded(string reason = "partial-data")
    {
        ThrowIfDisposed();
        lock (_gate)
        {
            if (_connectionState is SimulatorConnectionState.Connected)
            {
                if (!_degradedReasons.Contains(reason, StringComparer.Ordinal))
                {
                    _degradedReasons.Add(reason);
                }

                MarkDegradedWindow_NoLock();
                TryTransition_NoLock(SimulatorConnectionState.Degraded);
            }
            else if (_connectionState is SimulatorConnectionState.Degraded)
            {
                if (!_degradedReasons.Contains(reason, StringComparer.Ordinal))
                {
                    _degradedReasons.Add(reason);
                    RebuildHealth_NoLock();
                    RaiseHealthChanged();
                }
            }
        }
    }

    public void SimulateRecoverFromDegraded()
    {
        ThrowIfDisposed();
        lock (_gate)
        {
            if (_connectionState is SimulatorConnectionState.Degraded)
            {
                _degradedReasons.Clear();
                _degradedSinceUtc = null;
                TryTransition_NoLock(SimulatorConnectionState.Connected);
            }
        }
    }

    public void SimulateFault(string error)
    {
        ThrowIfDisposed();
        ArgumentException.ThrowIfNullOrWhiteSpace(error);
        lock (_gate)
        {
            if (_connectionState is SimulatorConnectionState.Stopped or SimulatorConnectionState.Faulted)
            {
                return;
            }

            _lastError = Truncate(error, 200);
            ClearRetrySchedule_NoLock();
            TryTransition_NoLock(SimulatorConnectionState.Faulted);
        }
    }

    /// <summary>Advances the deterministic scenario: temporary absent indicated altitude.</summary>
    public void SimulateTemporaryAbsentIndicatedAltitude(bool absent = true)
    {
        ThrowIfDisposed();
        lock (_gate)
        {
            _working.IndicatedAltitudeUnavailable = absent;
            _working.IndicatedAltitudeNeverReceived = false;
            RefreshIngressFromWorking_NoLock();
        }
    }

    /// <summary>Forces indicated altitude to NeverReceived (never arrived).</summary>
    public void SimulateNeverReceivedIndicatedAltitude()
    {
        ThrowIfDisposed();
        lock (_gate)
        {
            _working.IndicatedAltitudeNeverReceived = true;
            _working.IndicatedAltitudeUnavailable = false;
            RefreshIngressFromWorking_NoLock();
        }
    }

    /// <summary>Forces navigation cells to Unsupported.</summary>
    public void SimulateUnsupportedNavigation(bool unsupported = true)
    {
        ThrowIfDisposed();
        lock (_gate)
        {
            _working.NavigationUnsupported = unsupported;
            RefreshIngressFromWorking_NoLock();
        }
    }

    /// <summary>
    /// Marks position as stale by pinning receive time behind the freshness window
    /// relative to <paramref name="staleReceivedAtUtc"/> (defaults to now − window − 1 ms).
    /// </summary>
    public void SimulateStalePosition(DateTimeOffset? staleReceivedAtUtc = null)
    {
        ThrowIfDisposed();
        lock (_gate)
        {
            var now = _time.GetUtcNow();
            _working.ForcePositionStaleReceivedAtUtc =
                staleReceivedAtUtc ?? now - _options.FreshnessWindow - TimeSpan.FromMilliseconds(1);
            RefreshIngressFromWorking_NoLock();
        }
    }

    public void ClearStalePositionOverride()
    {
        ThrowIfDisposed();
        lock (_gate)
        {
            _working.ForcePositionStaleReceivedAtUtc = null;
            RefreshIngressFromWorking_NoLock();
        }
    }

    /// <summary>Generates one internal sample without publishing (receive side).</summary>
    public long GenerateNextSample(DateTimeOffset? receivedAtUtc = null)
    {
        ThrowIfDisposed();
        lock (_gate)
        {
            if (_connectionState is not (SimulatorConnectionState.Connected or SimulatorConnectionState.Degraded))
            {
                return _generationSequence;
            }

            GenerateSample_NoLock(receivedAtUtc ?? _time.GetUtcNow());
            RebuildHealth_NoLock();
            RaiseHealthChanged();
            return _generationSequence;
        }
    }

    /// <summary>Publishes one deterministic snapshot from the working sample when connected/degraded.</summary>
    public AircraftStateSnapshot? PublishNextSnapshot(DateTimeOffset? capturedAtUtc = null)
    {
        ThrowIfDisposed();
        AircraftStateSnapshot? snapshot;
        lock (_gate)
        {
            if (!_publishingEnabled)
            {
                return null;
            }

            if (_connectionState is not (SimulatorConnectionState.Connected or SimulatorConnectionState.Degraded))
            {
                return null;
            }

            var at = capturedAtUtc ?? _time.GetUtcNow();
            if (!_working.HasSample)
            {
                GenerateSample_NoLock(at);
            }
            else
            {
                GenerateSample_NoLock(at);
            }

            snapshot = PublishSnapshotFromWorking_NoLock(at);
        }

        EmitSnapshot(snapshot);
        return snapshot;
    }

    /// <summary>Publishes the current working sample without advancing generation.</summary>
    public AircraftStateSnapshot? PublishCurrentWorkingSnapshot(DateTimeOffset? capturedAtUtc = null)
    {
        ThrowIfDisposed();
        AircraftStateSnapshot? snapshot;
        lock (_gate)
        {
            if (!_publishingEnabled)
            {
                return null;
            }

            if (_connectionState is not (SimulatorConnectionState.Connected or SimulatorConnectionState.Degraded))
            {
                return null;
            }

            if (!_working.HasSample)
            {
                return null;
            }

            snapshot = PublishSnapshotFromWorking_NoLock(capturedAtUtc ?? _time.GetUtcNow());
        }

        EmitSnapshot(snapshot);
        return snapshot;
    }

    public TelemetryEvent RaiseTelemetryEvent(TelemetryEventKind kind, string? detail = null, DateTimeOffset? atUtc = null)
    {
        ThrowIfDisposed();
        TelemetryEvent evt;
        lock (_gate)
        {
            if (!_eventsArmed)
            {
                throw new InvalidOperationException("Cannot raise telemetry events after Stop or before Start.");
            }

            _eventSequence++;
            _publishedEventCount++;
            evt = new TelemetryEvent(_eventSequence, atUtc ?? _time.GetUtcNow(), kind, detail);
        }

        EmitEvent(evt);
        return evt;
    }

    public Task<SimulatorCommandResult> ExecuteAsync(
        SimulatorCommandRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        cancellationToken.ThrowIfCancellationRequested();
        return Task.FromResult(
            SimulatorCommandResult.Unsupported(request.CommandId, "Fake provider has no command catalogue (006.5)."));
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        DisposeAsync().AsTask().GetAwaiter().GetResult();
        GC.SuppressFinalize(this);
    }

    public async ValueTask DisposeAsync()
    {
        if (_disposed)
        {
            return;
        }

        try
        {
            await StopAsync().ConfigureAwait(false);
        }
        catch (Exception)
        {
        }
        finally
        {
            _disposed = true;
        }

        GC.SuppressFinalize(this);
    }

    private async Task RunStartupAsync(CancellationToken startToken, CancellationToken runToken)
    {
        using var linked = CancellationTokenSource.CreateLinkedTokenSource(startToken, runToken);
        var cancellationToken = linked.Token;
        try
        {
            if (_options.StartingDelay > TimeSpan.Zero)
            {
                await Task.Delay(_options.StartingDelay, _time, cancellationToken).ConfigureAwait(false);
            }

            bool connectNow;
            lock (_gate)
            {
                if (_connectionState is not SimulatorConnectionState.Starting)
                {
                    return;
                }

                if (_options.SimulatorAvailableOnStart)
                {
                    _endpointAvailable = true;
                    _presence = SimulatorPresence.Detected;
                    if (!TryTransition_NoLock(SimulatorConnectionState.Connecting))
                    {
                        return;
                    }

                    connectNow = true;
                }
                else
                {
                    _endpointAvailable = false;
                    _presence = SimulatorPresence.Waiting;
                    MarkDegradedWindow_NoLock();
                    TryTransition_NoLock(SimulatorConnectionState.WaitingForSimulator);
                    connectNow = false;
                }
            }

            if (connectNow)
            {
                await CompleteConnectAsync(cancellationToken).ConfigureAwait(false);
            }
        }
        catch (OperationCanceledException)
        {
            // Cancel startToken and/or Stop → request cooperative stop without awaiting StopAsync (avoids deadlock).
            RequestCancelSettlement();
        }
    }

    private async Task ContinueWithPipelineLoopsAsync(Task startup, CancellationToken runToken)
    {
        try
        {
            try
            {
                await startup.ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
            }

            if (runToken.IsCancellationRequested || !IsLiveSession())
            {
                return;
            }

            var tasks = new List<Task> { RunResilienceLoopAsync(runToken) };

            if (_options.AutoGenerateSamples && _options.GenerationPeriod > TimeSpan.Zero && _options.GenerationPeriod != Timeout.InfiniteTimeSpan)
            {
                tasks.Add(RunGenerationLoopAsync(runToken));
            }

            if (_options.AutoPublishSnapshots && _options.SnapshotPeriod > TimeSpan.Zero && _options.SnapshotPeriod != Timeout.InfiniteTimeSpan)
            {
                tasks.Add(RunPublishLoopAsync(runToken));
            }

            try
            {
                await Task.WhenAll(tasks).ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
            }
        }
        finally
        {
            SettleWorkerExit();
        }
    }

    private async Task RunResilienceLoopAsync(CancellationToken runToken)
    {
        try
        {
            while (!runToken.IsCancellationRequested)
            {
                SimulatorConnectionState state;
                lock (_gate)
                {
                    state = _connectionState;
                }

                switch (state)
                {
                    case SimulatorConnectionState.WaitingForSimulator when _options.AutoWaitForSimulator:
                        await RunWaitingAttemptAsync(runToken).ConfigureAwait(false);
                        break;

                    case SimulatorConnectionState.Reconnecting when _options.AutoReconnectOnLoss:
                        await RunReconnectAttemptAsync(runToken).ConfigureAwait(false);
                        break;

                    case SimulatorConnectionState.Stopping:
                    case SimulatorConnectionState.Stopped:
                    case SimulatorConnectionState.Faulted:
                        return;

                    default:
                        var idle = _options.ResilienceIdlePeriod;
                        if (idle <= TimeSpan.Zero)
                        {
                            idle = TimeSpan.FromMilliseconds(1);
                        }

                        await Task.Delay(idle, _time, runToken).ConfigureAwait(false);
                        break;
                }
            }
        }
        catch (OperationCanceledException)
        {
        }
    }

    private async Task RunWaitingAttemptAsync(CancellationToken runToken)
    {
        TimeSpan backoff;
        lock (_gate)
        {
            if (_connectionState is not SimulatorConnectionState.WaitingForSimulator)
            {
                return;
            }

            if (_endpointAvailable)
            {
                ClearRetrySchedule_NoLock();
                TryTransition_NoLock(SimulatorConnectionState.Connecting);
                return;
            }

            backoff = ConnectionRetrySchedule.ComputeBackoff(
                _retryAttempt,
                _options.InitialBackoff,
                _options.BackoffMultiplier,
                _options.MaxBackoff);
            _currentBackoff = backoff;
            _nextRetryUtc = _time.GetUtcNow() + backoff;
            _retryAttempt++;
            RebuildHealth_NoLock();
            RaiseHealthChanged();
        }

        if (backoff > TimeSpan.Zero)
        {
            await Task.Delay(backoff, _time, runToken).ConfigureAwait(false);
        }

        bool connectNow = false;
        lock (_gate)
        {
            if (_connectionState is not SimulatorConnectionState.WaitingForSimulator)
            {
                return;
            }

            if (_endpointAvailable)
            {
                ClearRetrySchedule_NoLock();
                connectNow = TryTransition_NoLock(SimulatorConnectionState.Connecting);
            }
            else
            {
                _presence = SimulatorPresence.Waiting;
                RebuildHealth_NoLock();
                RaiseHealthChanged();
            }
        }

        if (connectNow)
        {
            await CompleteConnectAsync(runToken).ConfigureAwait(false);
        }
    }

    private async Task RunReconnectAttemptAsync(CancellationToken runToken)
    {
        var backoff = TimeSpan.Zero;
        var fault = false;
        lock (_gate)
        {
            if (_connectionState is not SimulatorConnectionState.Reconnecting)
            {
                return;
            }

            if (_retryAttempt >= _options.MaxReconnectAttempts)
            {
                _lastError = Truncate(
                    $"Reconnect exhausted after {_options.MaxReconnectAttempts} attempt(s).",
                    200);
                ClearRetrySchedule_NoLock();
                TryTransition_NoLock(SimulatorConnectionState.Faulted);
                fault = true;
            }
            else
            {
                backoff = ConnectionRetrySchedule.ComputeBackoff(
                    _retryAttempt,
                    _options.InitialBackoff,
                    _options.BackoffMultiplier,
                    _options.MaxBackoff);
                _currentBackoff = backoff;
                _nextRetryUtc = _time.GetUtcNow() + backoff;
                _retryAttempt++;
                RebuildHealth_NoLock();
                RaiseHealthChanged();
            }
        }

        if (fault)
        {
            return;
        }

        if (backoff > TimeSpan.Zero)
        {
            await Task.Delay(backoff, _time, runToken).ConfigureAwait(false);
        }

        var success = false;
        lock (_gate)
        {
            if (_connectionState is not SimulatorConnectionState.Reconnecting)
            {
                return;
            }

            if (_endpointAvailable)
            {
                success = true;
            }
            else if (_retryAttempt >= _options.MaxReconnectAttempts)
            {
                _lastError = Truncate(
                    $"Reconnect exhausted after {_options.MaxReconnectAttempts} attempt(s).",
                    200);
                ClearRetrySchedule_NoLock();
                TryTransition_NoLock(SimulatorConnectionState.Faulted);
            }
        }

        if (success)
        {
            CompleteReconnectSuccess(runToken);
        }
    }

    private void CompleteReconnectSuccess(CancellationToken cancellationToken)
    {
        _ = cancellationToken;
        AircraftStateSnapshot? snapshot = null;
        TelemetryEvent? resumed = null;
        lock (_gate)
        {
            if (_connectionState is not SimulatorConnectionState.Reconnecting)
            {
                return;
            }

            _endpointAvailable = true;
            _presence = SimulatorPresence.Detected;
            _lastConnectedUtc = _time.GetUtcNow();
            _degradedReasons.Clear();
            _degradedSinceUtc = null;
            ClearRetrySchedule_NoLock();
            _retryAttempt = 0;
            if (!TryTransition_NoLock(SimulatorConnectionState.Connected))
            {
                return;
            }

            GenerateSample_NoLock(_time.GetUtcNow());
            snapshot = PublishSnapshotFromWorking_NoLock(_time.GetUtcNow());
            _eventSequence++;
            _publishedEventCount++;
            resumed = new TelemetryEvent(
                _eventSequence,
                _time.GetUtcNow(),
                TelemetryEventKind.SimulatorStarted,
                "Fake simulator reconnected");
        }

        EmitSnapshot(snapshot);
        EmitEvent(resumed);
    }

    private async Task RunGenerationLoopAsync(CancellationToken runToken)
    {
        using var timer = new PeriodicTimer(_options.GenerationPeriod, _time);
        try
        {
            while (await timer.WaitForNextTickAsync(runToken).ConfigureAwait(false))
            {
                lock (_gate)
                {
                    if (_connectionState is SimulatorConnectionState.Connected or SimulatorConnectionState.Degraded)
                    {
                        GenerateSample_NoLock(_time.GetUtcNow());
                        RebuildHealth_NoLock();
                    }
                }
            }
        }
        catch (OperationCanceledException)
        {
        }
    }

    private async Task RunPublishLoopAsync(CancellationToken runToken)
    {
        using var timer = new PeriodicTimer(_options.SnapshotPeriod, _time);
        try
        {
            while (await timer.WaitForNextTickAsync(runToken).ConfigureAwait(false))
            {
                AircraftStateSnapshot? snapshot = null;
                lock (_gate)
                {
                    if (!_publishingEnabled)
                    {
                        break;
                    }

                    if (_connectionState is SimulatorConnectionState.Connected or SimulatorConnectionState.Degraded)
                    {
                        if (!_working.HasSample)
                        {
                            GenerateSample_NoLock(_time.GetUtcNow());
                        }

                        snapshot = PublishSnapshotFromWorking_NoLock(_time.GetUtcNow());
                    }
                }

                EmitSnapshot(snapshot);
            }
        }
        catch (OperationCanceledException)
        {
        }
    }

    private async Task CompleteConnectAsync(CancellationToken cancellationToken)
    {
        if (_options.ConnectingDelay > TimeSpan.Zero)
        {
            await Task.Delay(_options.ConnectingDelay, _time, cancellationToken).ConfigureAwait(false);
        }

        AircraftStateSnapshot? first = null;
        TelemetryEvent? started = null;
        lock (_gate)
        {
            if (_connectionState is not SimulatorConnectionState.Connecting)
            {
                return;
            }

            if (!_publishingEnabled)
            {
                return;
            }

            _lastConnectedUtc = _time.GetUtcNow();
            _degradedReasons.Clear();
            _degradedSinceUtc = null;
            ClearRetrySchedule_NoLock();
            _retryAttempt = 0;
            if (!TryTransition_NoLock(SimulatorConnectionState.Connected))
            {
                return;
            }

            GenerateSample_NoLock(_time.GetUtcNow());
            first = PublishSnapshotFromWorking_NoLock(_time.GetUtcNow());
            _eventSequence++;
            _publishedEventCount++;
            started = new TelemetryEvent(
                _eventSequence,
                _time.GetUtcNow(),
                TelemetryEventKind.SimulatorStarted,
                "Fake simulator connected");
        }

        EmitSnapshot(first);
        EmitEvent(started);
    }

    private void GenerateSample_NoLock(DateTimeOffset receivedAtUtc)
    {
        _generationSequence++;
        _working.ApplyDeterministicMotion(_generationSequence, _options);
        _working.ReceivedAtUtc = receivedAtUtc;
        _lastDataReceivedUtc = receivedAtUtc;
        RefreshIngressFromWorking_NoLock();
    }

    private void RefreshIngressFromWorking_NoLock()
    {
        if (!_working.HasSample || _generationSequence < 1)
        {
            return;
        }

        var frame = FakeRawTelemetryFrameFactory.Create(_generationSequence, _working, _options);
        _ingress.Submit(frame);
    }

    private AircraftStateSnapshot PublishSnapshotFromWorking_NoLock(DateTimeOffset capturedAtUtc)
    {
        _snapshotSequence++;
        var hz = _publishRate.EffectiveHz(capturedAtUtc) ?? _options.NominalPublishHz;

        if (!_ingress.TryGetLatest(out var frame))
        {
            frame = FakeRawTelemetryFrameFactory.Create(
                Math.Max(1, _generationSequence),
                _working,
                _options);
        }

        var snapshot = TelemetryDtoMapper.Map(
            frame,
            _snapshotSequence,
            capturedAtUtc,
            hz,
            freshnessNowUtc: capturedAtUtc,
            freshnessWindow: _options.FreshnessWindow);
        _latestSnapshot = snapshot;
        _lastSnapshotPublishedUtc = capturedAtUtc;
        _publishedSnapshotCount++;
        _publishRate.Mark(capturedAtUtc);
        RebuildHealth_NoLock();
        RaiseHealthChanged();
        return snapshot;
    }

    private void EmitSnapshot(AircraftStateSnapshot? snapshot)
    {
        if (snapshot is null)
        {
            return;
        }

        SnapshotUpdated?.Invoke(this, snapshot);
    }

    private void EmitEvent(TelemetryEvent? evt)
    {
        if (evt is null)
        {
            return;
        }

        TelemetryEventRaised?.Invoke(this, evt);
    }

    private void BeginStop_NoLock()
    {
        _publishingEnabled = false;
        _eventsArmed = false;

        if (_connectionState is SimulatorConnectionState.Stopping)
        {
            return;
        }

        if (SimulatorConnectionStateMachine.CanTransition(_connectionState, SimulatorConnectionState.Stopping))
        {
            Transition_NoLock(SimulatorConnectionState.Stopping);
        }
        else if (_connectionState is SimulatorConnectionState.Faulted)
        {
            Transition_NoLock(SimulatorConnectionState.Stopping);
        }
    }

    private void CompleteStop_NoLock()
    {
        ResetSession_NoLock();
        if (_connectionState is SimulatorConnectionState.Stopping)
        {
            Transition_NoLock(SimulatorConnectionState.Stopped);
        }
        else if (_connectionState is SimulatorConnectionState.Faulted)
        {
            Transition_NoLock(SimulatorConnectionState.Stopped);
        }
        else if (_connectionState is not SimulatorConnectionState.Stopped
                 && SimulatorConnectionStateMachine.CanTransition(_connectionState, SimulatorConnectionState.Stopped))
        {
            Transition_NoLock(SimulatorConnectionState.Stopped);
        }

        _startTask = null;
        _runTask = null;
        _runCts?.Dispose();
        _runCts = null;
        RebuildHealth_NoLock();
        RaiseHealthChanged();
    }

    private void RequestCancelSettlement()
    {
        CancellationTokenSource? cts;
        lock (_gate)
        {
            if (_connectionState is SimulatorConnectionState.Stopped or SimulatorConnectionState.Stopping)
            {
                return;
            }

            _stopEpoch++;
            BeginStop_NoLock();
            cts = _runCts;
        }

        try
        {
            cts?.Cancel();
        }
        catch (ObjectDisposedException)
        {
        }
    }

    private void SettleWorkerExit()
    {
        lock (_gate)
        {
            if (_connectionState is SimulatorConnectionState.Stopped)
            {
                return;
            }

            if (_connectionState is SimulatorConnectionState.Stopping
                || _runCts?.IsCancellationRequested == true
                || !_publishingEnabled)
            {
                CompleteStop_NoLock();
            }
        }
    }

    private bool IsLiveSession()
    {
        lock (_gate)
        {
            return _publishingEnabled
                   && _connectionState is not (
                       SimulatorConnectionState.Stopped
                       or SimulatorConnectionState.Stopping
                       or SimulatorConnectionState.Faulted);
        }
    }

    private void Transition_NoLock(SimulatorConnectionState next)
    {
        if (!TryTransition_NoLock(next))
        {
            SimulatorConnectionStateMachine.EnsureTransition(_connectionState, next);
        }
    }

    private bool TryTransition_NoLock(SimulatorConnectionState next)
    {
        var previous = _connectionState;
        if (previous == next)
        {
            return false;
        }

        if (!SimulatorConnectionStateMachine.CanTransition(previous, next))
        {
            return false;
        }

        _connectionState = next;
        _lastTransitionUtc = _time.GetUtcNow();
        _lastTransitionLabel = $"{previous}→{next}";

        if (next is SimulatorConnectionState.Connected)
        {
            _degradedSinceUtc = null;
        }
        else if (next is SimulatorConnectionState.Degraded
                 or SimulatorConnectionState.Reconnecting
                 or SimulatorConnectionState.WaitingForSimulator)
        {
            MarkDegradedWindow_NoLock();
        }

        if (next is SimulatorConnectionState.Faulted)
        {
            if (string.IsNullOrWhiteSpace(_lastError))
            {
                _lastError = $"Faulted during {_lastTransitionLabel}";
            }
        }

        RebuildHealth_NoLock();
        RaiseConnectionStateChanged();
        RaiseHealthChanged();
        return true;
    }

    private void MarkDegradedWindow_NoLock()
    {
        _degradedSinceUtc ??= _time.GetUtcNow();
    }

    private void ClearRetrySchedule_NoLock()
    {
        _currentBackoff = null;
        _nextRetryUtc = null;
    }

    private void ResetSession_NoLock()
    {
        _latestSnapshot = null;
        _generationSequence = 0;
        _snapshotSequence = 0;
        _eventSequence = 0;
        _publishedSnapshotCount = 0;
        _publishedEventCount = 0;
        _reconnectCount = 0;
        _retryAttempt = 0;
        ClearRetrySchedule_NoLock();
        _degradedSinceUtc = null;
        _lastConnectedUtc = null;
        _lastDataReceivedUtc = null;
        _lastSnapshotPublishedUtc = null;
        _lastError = null;
        _presence = SimulatorPresence.Unknown;
        _endpointAvailable = _options.SimulatorAvailableOnStart;
        _degradedReasons.Clear();
        _publishRate.Reset();
        _ingress.Clear();
        _working.HasSample = false;
        _working.IndicatedAltitudeNeverReceived = false;
        _working.IndicatedAltitudeUnavailable = false;
        _working.NavigationUnsupported = false;
        _working.ForcePositionStaleReceivedAtUtc = null;
        _publishingEnabled = false;
        _eventsArmed = false;
    }

    private void RebuildHealth_NoLock()
    {
        var global = _connectionState switch
        {
            SimulatorConnectionState.Stopped or SimulatorConnectionState.Stopping => TelemetryGlobalStatus.Stopped,
            SimulatorConnectionState.Faulted => TelemetryGlobalStatus.Faulted,
            SimulatorConnectionState.Degraded or SimulatorConnectionState.Reconnecting
                or SimulatorConnectionState.WaitingForSimulator => TelemetryGlobalStatus.Degraded,
            _ => TelemetryGlobalStatus.Ok,
        };

        TimeSpan? age = null;
        if (_lastSnapshotPublishedUtc is { } lastPub)
        {
            age = _time.GetUtcNow() - lastPub;
        }
        else if (_lastDataReceivedUtc is { } last)
        {
            age = _time.GetUtcNow() - last;
        }

        double? hz = null;
        if (_connectionState is SimulatorConnectionState.Connected or SimulatorConnectionState.Degraded)
        {
            hz = _publishRate.EffectiveHz() ?? _options.NominalPublishHz;
        }

        TimeSpan? degradedDuration = null;
        if (_degradedSinceUtc is { } since
            && _connectionState is SimulatorConnectionState.Degraded
                or SimulatorConnectionState.Reconnecting
                or SimulatorConnectionState.WaitingForSimulator)
        {
            degradedDuration = _time.GetUtcNow() - since;
        }

        _health = new TelemetryHealthSnapshot(
            ConnectionState: _connectionState,
            ConnectionStateLabel: _connectionState.ToString(),
            MsfsPresence: _presence,
            LastConnectedUtc: _lastConnectedUtc,
            LastDataReceivedUtc: _lastDataReceivedUtc,
            LatestSnapshotAge: age,
            EffectivePublishHz: hz,
            ReconnectCount: _reconnectCount,
            LastError: _lastError,
            CapabilityCount: Capabilities.Count,
            GlobalStatus: global,
            DegradedReasons: _degradedReasons.ToList(),
            RetryAttempt: _retryAttempt,
            CurrentBackoff: _currentBackoff,
            NextRetryUtc: _nextRetryUtc,
            DegradedSinceUtc: _degradedSinceUtc,
            DegradedDuration: degradedDuration,
            LastTransitionUtc: _lastTransitionUtc,
            LastTransitionLabel: _lastTransitionLabel,
            FaultReason: global is TelemetryGlobalStatus.Faulted
                ? (string.IsNullOrWhiteSpace(_lastError) ? "Faulted — reason unavailable" : _lastError)
                : null,
            TransitionJournal: [],
            CurrentStep: null,
            DetectedEngineCount: null,
            LastEngineDataUtc: null,
            EngineGroupLabel: null,
            LastEngineSimVarFault: null);
    }

    private void RaiseConnectionStateChanged()
    {
        try
        {
            ConnectionStateChanged?.Invoke(this, EventArgs.Empty);
        }
        catch
        {
            // Subscriber failures must not fault telemetry.
        }
    }

    private void RaiseHealthChanged()
    {
        try
        {
            HealthChanged?.Invoke(this, EventArgs.Empty);
        }
        catch
        {
        }
    }

    private void ThrowIfDisposed() => ObjectDisposedException.ThrowIf(_disposed, this);

    private static string Truncate(string value, int max) =>
        value.Length <= max ? value : value[..max];
}
