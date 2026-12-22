using MFDConnect.Shared.Contracts;
using MFDConnect.Shared.Models.Telemetry;
using MFDConnect.Shared.Models.Telemetry.Raw;

namespace MFDConnect.SimConnect;

/// <summary>
/// Real <see cref="ITelemetryProvider"/> backed by Microsoft Flight Simulator SimConnect.
/// Feeds <see cref="RawTelemetryIngress"/> → <see cref="TelemetryDtoMapper"/> at 10–20 Hz.
/// </summary>
public sealed class SimConnectTelemetryProvider : ITelemetryProvider, ITelemetryBagProbe, ISimulatorCommandPort, IAsyncDisposable, IDisposable
{
    private static readonly IReadOnlyList<TelemetryCapability> CapabilitiesList =
    [
        new("aircraft-state-kernel", CompatibilityKind.Supported, TelemetryCategory.PositionOrientation, "Aircraft state kernel"),
        new("simconnect-session", CompatibilityKind.Supported, null, "Shared SimConnect session"),
        new("commands", CompatibilityKind.Partial, null, "CIV COM1 standby; other commands reserved"),
    ];

    private readonly SimConnectTelemetryOptions _options;
    private readonly ISimConnectSessionFactory _sessionFactory;
    private readonly TimeProvider _time;
    private readonly object _gate = new();
    private readonly RawTelemetryIngress _ingress = new();
    private readonly List<string> _degradedReasons = [];
    private readonly List<string> _transitionJournal = [];

    private SimulatorConnectionState _connectionState = SimulatorConnectionState.Stopped;
    private TelemetryHealthSnapshot _health = TelemetryHealthSnapshot.Stopped();
    private AircraftStateSnapshot? _latestSnapshot;
    private ISimConnectSession? _session;
    private CancellationTokenSource? _runCts;
    private Task? _startTask;
    private Task? _runTask;
    private int _stopEpoch;
    private int _disposed;
    private long _frameSequence;
    private long _snapshotSequence;
    private long _eventSequence;
    private int _reconnectCount;
    private int _retryAttempt;
    private TimeSpan? _currentBackoff;
    private DateTimeOffset? _nextRetryUtc;
    private DateTimeOffset? _lastConnectedUtc;
    private int _nativeGeneration;
    private long? _motionTick;
    private long _motionSequence;
    private DateTimeOffset? _lastDataReceivedUtc;
    private DateTimeOffset? _degradedSinceUtc;
    private DateTimeOffset? _lastTransitionUtc;
    private string? _lastTransitionLabel;
    private string? _lastError;
    private string? _faultReason;
    private int? _detectedEngineCount;
    private DateTimeOffset? _lastEngineDataUtc;
    private string? _engineGroupLabel;
    private string? _lastEngineSimVarFault;
    private string _currentStep = "Idle";
    private SimulatorPresence _presence = SimulatorPresence.Unknown;
    private bool _publishingEnabled;
    private double? _measuredHz;
    private int _publishCountWindow;
    private DateTimeOffset _publishWindowStart = DateTimeOffset.MinValue;
    private bool _raiseConnectionPending;
    private bool _raiseHealthPending;
    private int _bagProbeAutoDumpArmed;
    private long _samplesSinceConnect;

    /// <summary>
    /// Convenience ctor for tests / manual use. Prefer the factory-injected overload in DI
    /// so <see cref="ISimVarAvailabilityTracker"/> reaches the multi-rate collector (010.2C).
    /// </summary>
    public SimConnectTelemetryProvider(SimConnectTelemetryOptions? options = null)
        : this(options ?? new SimConnectTelemetryOptions(), new SimConnectNetSessionFactory())
    {
    }

    /// <summary>
    /// DI entry point — must receive the tracker-backed <see cref="ISimConnectSessionFactory"/>.
    /// </summary>
    internal SimConnectTelemetryProvider(
        SimConnectTelemetryOptions options,
        ISimConnectSessionFactory sessionFactory)
    {
        _options = options ?? throw new ArgumentNullException(nameof(options));
        _options.Validate();
        _time = _options.TimeProvider;
        _sessionFactory = sessionFactory ?? throw new ArgumentNullException(nameof(sessionFactory));
    }

    // Internal test seam.
    internal SimConnectTelemetryProvider(
        SimConnectTelemetryOptions options,
        ISimConnectSession session)
        : this(options, new FixedSessionFactory(session))
    {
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
                if (_session is SimConnectNetSession native && (!native.IsConnected || native.ConnectionGeneration != _nativeGeneration)) return null;
                return _latestSnapshot;
            }
        }
    }

    /// <summary>Sticky fault reason — never empty while connection is Faulted.</summary>
    public string? FaultReason
    {
        get
        {
            lock (_gate)
            {
                return _faultReason;
            }
        }
    }

    public IReadOnlyList<TelemetryCapability> Capabilities => CapabilitiesList;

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
                throw new InvalidOperationException("Telemetry is Faulted; call StopAsync before StartAsync.");
            }

            if (_connectionState is not SimulatorConnectionState.Stopped)
            {
                return _startTask ?? Task.CompletedTask;
            }

            _faultReason = null;
            _lastError = null;
            _transitionJournal.Clear();
            _currentStep = "StartAsync";
            Transition_NoLock(SimulatorConnectionState.Starting);
            _publishingEnabled = true;
            _runCts = new CancellationTokenSource();
            var runToken = _runCts.Token;
            startTask = RunStartupAsync(cancellationToken, runToken);
            _startTask = startTask;
            _runTask = ContinueLoopsAsync(startTask, runToken);
        }

        FlushEvents();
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
            _currentStep = "StopAsync";
            BeginStop_NoLock();
            cts = _runCts;
            runTask = _runTask;
        }

        FlushEvents();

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
            catch
            {
            }
        }

        ISimConnectSession? session;
        lock (_gate)
        {
            if (epoch != _stopEpoch)
            {
                return;
            }

            session = _session;
            _session = null;
            CompleteStop_NoLock();
        }

        FlushEvents();

        if (session is not null)
        {
            try
            {
                await session.DisconnectAsync(CancellationToken.None).ConfigureAwait(false);
                await session.DisposeAsync().ConfigureAwait(false);
            }
            catch
            {
            }
        }
    }

    public Task<SimulatorCommandResult> ExecuteAsync(
        SimulatorCommandRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        cancellationToken.ThrowIfCancellationRequested();
        if(request.CommandId=="civil.com1.standby.hz")
        {
            if(request.Arguments==null || !request.Arguments.TryGetValue("hz",out var raw) ||
                !uint.TryParse(raw,System.Globalization.NumberStyles.None,System.Globalization.CultureInfo.InvariantCulture,out uint hz) ||
                hz is <118000000 or >136995000)
                return Task.FromResult(SimulatorCommandResult.Rejected(request.CommandId,"Invalid COM1 frequency"));
            SimConnectNetSession? native;
            lock(_gate) native=_session as SimConnectNetSession;
            return native?.TuneCom1(hz,cancellationToken) ??
                Task.FromResult(SimulatorCommandResult.Rejected(request.CommandId,"No native session"));
        }
        return Task.FromResult(SimulatorCommandResult.Unsupported(request.CommandId, "Commands not implemented in 006.7."));
    }

    public void Dispose()
    {
        if (Interlocked.Exchange(ref _disposed, 1) != 0)
        {
            return;
        }

        try
        {
            StopAsync().GetAwaiter().GetResult();
        }
        catch
        {
        }
    }

    public async ValueTask DisposeAsync()
    {
        if (Interlocked.Exchange(ref _disposed, 1) != 0)
        {
            return;
        }

        try
        {
            await StopAsync().ConfigureAwait(false);
        }
        catch
        {
        }
    }

    private async Task RunStartupAsync(CancellationToken externalToken, CancellationToken runToken)
    {
        using var linked = CancellationTokenSource.CreateLinkedTokenSource(externalToken, runToken);
        var ct = linked.Token;

        try
        {
            SetStep("TryConnectOnce");
            await TryConnectOnceAsync(ct).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (runToken.IsCancellationRequested || externalToken.IsCancellationRequested)
        {
            lock (_gate)
            {
                if (_connectionState is not SimulatorConnectionState.Stopping and not SimulatorConnectionState.Stopped)
                {
                    _currentStep = "StartCancelled";
                    BeginStop_NoLock();
                }
            }

            FlushEvents();
        }
        catch (Exception ex)
        {
            SimulatorConnectionState state;
            lock (_gate)
            {
                state = _connectionState;
            }

            FlushEvents();

            // Hard factory / constructor faults stay Faulted and fail StartAsync so the session
            // orchestrator records a non-empty FaultReason instead of swallowing the failure.
            if (state is SimulatorConnectionState.Faulted)
            {
                throw;
            }

            if (state is SimulatorConnectionState.Stopping or SimulatorConnectionState.Stopped)
            {
                return;
            }

            RecordFault_OutsideLock(ex, step: "TryConnectOnce", toWaiting: true);
        }
    }

    private async Task ContinueLoopsAsync(Task startup, CancellationToken runToken)
    {
        try
        {
            await startup.ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            // StartAsync already surfaced the fault; keep loops from going unobserved.
            RecordFault_OutsideLock(ex, step: "StartupContinuation", toWaiting: true);
        }

        var sampleTask = _session is SimConnectNetSession ? Task.CompletedTask : SampleLoopAsync(runToken);
        var publishTask = PublishLoopAsync(runToken);
        var resilienceTask = ResilienceLoopAsync(runToken);
        await Task.WhenAll(sampleTask, publishTask, resilienceTask).ConfigureAwait(false);
    }

    private async Task TryConnectOnceAsync(CancellationToken cancellationToken)
    {
        lock (_gate)
        {
            if (_connectionState is SimulatorConnectionState.Stopping or SimulatorConnectionState.Stopped)
            {
                return;
            }

            _currentStep = "Connecting";
            Transition_NoLock(SimulatorConnectionState.Connecting);
            _presence = SimulatorPresence.Waiting;
            try
            {
                _session ??= _sessionFactory.Create(_options);
            }
            catch (Exception ex)
            {
                var formatted = TelemetryFaultFormatter.FormatException(ex, "SessionFactory.Create");
                _lastError = formatted;
                _faultReason = TelemetryFaultFormatter.EnsureFaultReason(formatted, "Session factory failed");
                AppendJournal_NoLock(_time.GetUtcNow(), "Connecting→Faulted", formatted);
                Transition_NoLock(SimulatorConnectionState.Faulted);
                throw;
            }

            _session.Disconnected -= OnSessionDisconnected;
            _session.Disconnected += OnSessionDisconnected;
            _session.TransportError -= OnSessionTransportError;
            _session.TransportError += OnSessionTransportError;
        }

        FlushEvents();

        var session = _session!;
        try
        {
            SetStep("ConnectAsync");
            await session.ConnectAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            var formatted = TelemetryFaultFormatter.FormatException(ex, "ConnectAsync");
            lock (_gate)
            {
                _lastError = formatted;
            }

            throw new InvalidOperationException(formatted, ex);
        }

        AircraftStateSnapshot? first = null;
        TelemetryEvent? started = null;
        lock (_gate)
        {
            if (_connectionState is SimulatorConnectionState.Stopping or SimulatorConnectionState.Stopped)
            {
                return;
            }

            if (session is SimConnectNetSession && !session.IsConnected)
                throw new IOException("Native session ended before connection confirmation.");
            _presence = SimulatorPresence.Detected;
            _ingress.Clear();
            _latestSnapshot = null;
            _motionTick = null;
            _lastDataReceivedUtc = null;
            _lastEngineDataUtc = null;
            _publishWindowStart = DateTimeOffset.MinValue;
            _measuredHz = null;
            _lastConnectedUtc = _time.GetUtcNow();
            _retryAttempt = 0;
            ClearRetry_NoLock();
            _currentStep = "Connected";
            _lastError = null;
            _samplesSinceConnect = 0;
            Volatile.Write(ref _bagProbeAutoDumpArmed, 0);
            Transition_NoLock(SimulatorConnectionState.Connected);
            _eventSequence++;
            started = new TelemetryEvent(
                _eventSequence,
                _time.GetUtcNow(),
                TelemetryEventKind.SimulatorStarted,
                "SimConnect connected");
        }

        FlushEvents();

        if (started is not null)
        {
            SafeRaise(() => TelemetryEventRaised?.Invoke(this, started));
        }

        // Best-effort first sample.
        try
        {
            SetStep("TryReadSample");
            var sample = await session.TryReadSampleAsync(cancellationToken).ConfigureAwait(false);
            if (sample is not null)
            {
                lock (_gate)
                {
                    if (_connectionState is not (SimulatorConnectionState.Connected or SimulatorConnectionState.Degraded)) return;
                    if (session is SimConnectNetSession native && native.ConnectionGeneration != sample.Times?.Generation) return;
                    SubmitSample_NoLock(sample);
                    first = Publish_NoLock(_time.GetUtcNow());
                }

                FlushEvents();
            }
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            var formatted = TelemetryFaultFormatter.FormatException(ex, "TryReadSample");
            lock (_gate)
            {
                _lastError = formatted;
                RebuildHealth_NoLock();
                _raiseHealthPending = true;
            }

            FlushEvents();
            // Connected without first sample is allowed — sample loop retries.
        }

        if (first is not null)
        {
            SafeRaise(() => SnapshotUpdated?.Invoke(this, first));
        }
    }

    private async Task SampleLoopAsync(CancellationToken runToken)
    {
        while (!runToken.IsCancellationRequested)
        {
            try
            {
                SimulatorConnectionState state;
                ISimConnectSession? session;
                lock (_gate)
                {
                    state = _connectionState;
                    session = _session;
                }

                if (state is SimulatorConnectionState.Connected or SimulatorConnectionState.Degraded
                    && session is not null and not SimConnectNetSession)
                {
                    var sample = await session.TryReadSampleAsync(runToken).ConfigureAwait(false);
                    if (sample is not null)
                    {
                        lock (_gate)
                        {
                            if (_connectionState is not (SimulatorConnectionState.Connected or SimulatorConnectionState.Degraded))
                                continue;
                            SubmitSample_NoLock(sample);
                        }

                        FlushEvents();
                    }
                }

                await Task.Delay(_options.SamplePeriod, _time, runToken).ConfigureAwait(false);
            }
            catch (OperationCanceledException) when (runToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex)
            {
                var formatted = TelemetryFaultFormatter.FormatException(ex, "SampleLoop");
                lock (_gate)
                {
                    _lastError = formatted;
                    RebuildHealth_NoLock();
                    _raiseHealthPending = true;
                }

                FlushEvents();

                try
                {
                    await Task.Delay(_options.ResilienceIdlePeriod, _time, runToken).ConfigureAwait(false);
                }
                catch (OperationCanceledException) when (runToken.IsCancellationRequested)
                {
                    break;
                }
            }
        }
    }

    private async Task PublishLoopAsync(CancellationToken runToken)
    {
        using var timer = new PeriodicTimer(_options.SnapshotPeriod, _time);
        while (!runToken.IsCancellationRequested)
        {
            try
            {
                AircraftStateSnapshot? snap = null;
                SimConnectNetSession? native;
                lock (_gate) native = _session as SimConnectNetSession;
                // The native pump samples continuously. Project exactly once just before publication.
                var sample = native is { IsConnected: true }
                    ? await native.TryReadSampleAsync(runToken).ConfigureAwait(false) : null;
                lock (_gate)
                {
                    if (native != null && native.ConnectionGeneration != _nativeGeneration)
                    {
                        _nativeGeneration = native.ConnectionGeneration;
                        _ingress.Clear();
                        _latestSnapshot = null;
                        _lastEngineDataUtc = _lastDataReceivedUtc = null;
                        _motionTick = null;
                        _detectedEngineCount = null;
                        _engineGroupLabel = _lastEngineSimVarFault = null;
                        RebuildHealth_NoLock();
                    }
                    if (native != null && native == _session && native.IsConnected &&
                        sample != null && sample.Times?.Generation == _nativeGeneration)
                        SubmitSample_NoLock(sample);
                    if (_publishingEnabled && (native == null || native.IsConnected && native.ConnectionGeneration == _nativeGeneration)
                        && _connectionState is SimulatorConnectionState.Connected or SimulatorConnectionState.Degraded
                        && _ingress.TryGetLatest(out _))
                    {
                        snap = Publish_NoLock(_time.GetUtcNow());
                    }
                }

                FlushEvents();

                if (snap is not null)
                {
                    foreach (var callback in Delegate.EnumerateInvocationList(SnapshotUpdated))
                        SafeRaise(() => callback(this, snap));
                }

                if (!await timer.WaitForNextTickAsync(runToken).ConfigureAwait(false)) break;
            }
            catch (OperationCanceledException) when (runToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex)
            {
                lock (_gate) _lastError = TelemetryFaultFormatter.FormatException(ex, "Publish");
                if (!await timer.WaitForNextTickAsync(runToken).ConfigureAwait(false)) break;
            }
        }
    }

    private async Task ResilienceLoopAsync(CancellationToken runToken)
    {
        while (!runToken.IsCancellationRequested)
        {
            try
            {
                SimulatorConnectionState state;
                lock (_gate)
                {
                    state = _connectionState;
                }

                if (state is SimulatorConnectionState.WaitingForSimulator && _options.AutoWaitForSimulator)
                {
                    SetStep("WaitForSimulatorRetry");
                    await WaitAndRetryConnectAsync(runToken, reconnecting: false).ConfigureAwait(false);
                }
                else if (state is SimulatorConnectionState.Reconnecting && _options.AutoReconnectOnLoss)
                {
                    SetStep("ReconnectRetry");
                    await WaitAndRetryConnectAsync(runToken, reconnecting: true).ConfigureAwait(false);
                }
                else
                {
                    await Task.Delay(_options.ResilienceIdlePeriod, _time, runToken).ConfigureAwait(false);
                }
            }
            catch (OperationCanceledException) when (runToken.IsCancellationRequested)
            {
                break;
            }
        }
    }

    private async Task WaitAndRetryConnectAsync(CancellationToken runToken, bool reconnecting)
    {
        TimeSpan backoff;
        lock (_gate)
        {
            backoff = SimConnectRetrySchedule.ComputeBackoff(
                _retryAttempt,
                _options.InitialBackoff,
                _options.BackoffMultiplier,
                _options.MaxBackoff);
            _currentBackoff = backoff;
            _nextRetryUtc = _time.GetUtcNow() + backoff;
            RebuildHealth_NoLock();
            _raiseHealthPending = true;
        }

        FlushEvents();

        try
        {
            await Task.Delay(backoff, _time, runToken).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (runToken.IsCancellationRequested)
        {
            return;
        }

        lock (_gate)
        {
            if (_connectionState is SimulatorConnectionState.Stopping or SimulatorConnectionState.Stopped)
            {
                return;
            }

            if (reconnecting && _retryAttempt >= _options.MaxReconnectAttempts && _options.AutoWaitForSimulator)
            {
                _presence = SimulatorPresence.Waiting;
                _currentStep = "WaitAfterReconnect";
                Transition_NoLock(SimulatorConnectionState.WaitingForSimulator);
            }
            else if (reconnecting && _retryAttempt >= _options.MaxReconnectAttempts)
            {
                _lastError = TelemetryFaultFormatter.EnsureFaultReason(
                    "Reconnect attempts exhausted",
                    "Reconnect attempts exhausted");
                _faultReason = _lastError;
                _currentStep = "ReconnectExhausted";
                Transition_NoLock(SimulatorConnectionState.Faulted);
            }
            else
            {
                _retryAttempt++;
            }
        }

        FlushEvents();

        lock (_gate)
        {
            if (reconnecting && _connectionState == SimulatorConnectionState.WaitingForSimulator) return;
            if (_connectionState is SimulatorConnectionState.Faulted
                or SimulatorConnectionState.Stopping
                or SimulatorConnectionState.Stopped)
            {
                return;
            }
        }

        try
        {
            await TryConnectOnceAsync(runToken).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (runToken.IsCancellationRequested)
        {
        }
        catch (Exception ex)
        {
            RecordFault_OutsideLock(
                ex,
                step: reconnecting ? "Reconnect" : "WaitForSimulator",
                toWaiting: !reconnecting,
                toReconnecting: reconnecting);
        }
    }

    private void OnSessionDisconnected(object? sender, EventArgs e)
    {
        lock (_gate)
        {
            if (_connectionState is SimulatorConnectionState.Connected or SimulatorConnectionState.Degraded)
            {
                _presence = SimulatorPresence.Absent;
                _ingress.Clear();
                _latestSnapshot = null;
                _lastEngineDataUtc = _lastDataReceivedUtc = null;
                _motionTick = null;
                _detectedEngineCount = null;
                _engineGroupLabel = null;
                _reconnectCount++;
                _retryAttempt = 0;
                ClearRetry_NoLock();
                MarkDegraded_NoLock();
                _currentStep = "LinkLost";
                _lastError = TelemetryFaultFormatter.EnsureFaultReason("SimConnect link lost", "link-loss");
                Transition_NoLock(SimulatorConnectionState.Reconnecting);
            }
        }

        FlushEvents();
    }

    private void OnSessionTransportError(object? sender, string message)
    {
        lock (_gate)
        {
            _lastError = TelemetryFaultFormatter.EnsureFaultReason(message, "SimConnect transport error");
            if (_connectionState is SimulatorConnectionState.Faulted)
            {
                _faultReason = _lastError;
            }

            RebuildHealth_NoLock();
            _raiseHealthPending = true;
        }

        FlushEvents();
    }

    private void RecordFault_OutsideLock(
        Exception ex,
        string step,
        bool toWaiting = false,
        bool toReconnecting = false)
    {
        var formatted = TelemetryFaultFormatter.FormatException(ex, step);
        lock (_gate)
        {
            if (_connectionState is SimulatorConnectionState.Stopping
                or SimulatorConnectionState.Stopped
                or SimulatorConnectionState.Faulted)
            {
                return;
            }

            _lastError = formatted;
            _currentStep = step;

            if (toWaiting && _connectionState is not SimulatorConnectionState.WaitingForSimulator)
            {
                _presence = SimulatorPresence.Waiting;
                Transition_NoLock(SimulatorConnectionState.WaitingForSimulator);
            }
            else if (toReconnecting && _connectionState is SimulatorConnectionState.Connecting)
            {
                Transition_NoLock(SimulatorConnectionState.Reconnecting);
            }
            else if (_connectionState is SimulatorConnectionState.Connecting)
            {
                _presence = SimulatorPresence.Waiting;
                Transition_NoLock(SimulatorConnectionState.WaitingForSimulator);
            }
            else
            {
                RebuildHealth_NoLock();
                _raiseHealthPending = true;
            }
        }

        FlushEvents();
    }

    private void SubmitSample_NoLock(SimConnectAircraftSample sample)
    {
        _frameSequence++;
        _samplesSinceConnect++;
        _motionTick = sample.Times?.MotionTick;
        _motionSequence = sample.Times?.MotionSequence ?? _frameSequence;
        if (sample.Times != null) _nativeGeneration = sample.Times.Generation;
        if (sample.HasMotion) _lastDataReceivedUtc = sample.CapturedAtUtc;
        else if (sample.Times != null) _lastDataReceivedUtc = null;
        if (sample.EngineCount is { } count)
        {
            _detectedEngineCount = count;
        }

        if (!string.IsNullOrWhiteSpace(sample.EngineGroupLabel))
        {
            _engineGroupLabel = sample.EngineGroupLabel;
        }

        if (sample.Engines is { Count: > 0 })
        {
            _lastEngineDataUtc = sample.Times is { } times ? times.EngineUtc : sample.CapturedAtUtc;
        }

        if (!string.IsNullOrWhiteSpace(sample.LastEngineSimVarFault))
        {
            _lastEngineSimVarFault = sample.LastEngineSimVarFault;
            _lastError = sample.LastEngineSimVarFault;
        }

        // TEMPORARY 016.7.1A — auto-dump once after ~2s of samples so field triage
        // does not depend on finding the INFO / DUMP BAG OSB.
        if (sample.Times == null) MaybeAutoDumpBagProbe_NoLock();

        var frame = SimConnectRawFrameBuilder.ToFrame(_frameSequence, sample, _options.ApplicationName);
        _ingress.Submit(frame);
        RebuildHealth_NoLock();
    }

    private AircraftStateSnapshot Publish_NoLock(DateTimeOffset now)
    {
        _snapshotSequence++;
        if (!_ingress.TryGetLatest(out var frame))
        {
            throw new InvalidOperationException("No raw frame to publish.");
        }

        var hz = MeasurePublishHz_NoLock(now);
        var snapshot = TelemetryDtoMapper.Map(
            frame,
            _snapshotSequence,
            _nativeGeneration == 0 ? frame.SourceTimestampUtc : now,
            hz,
            freshnessNowUtc: now,
            freshnessWindow: _options.FreshnessWindow);
        snapshot = snapshot with { Metadata = snapshot.Metadata with
        {
            AcquisitionGeneration = _nativeGeneration, MotionSequence = _motionSequence
        }};
        _latestSnapshot = snapshot;
        RebuildHealth_NoLock();
        _raiseHealthPending = true;
        return snapshot;
    }

    private double? MeasurePublishHz_NoLock(DateTimeOffset now)
    {
        if (_publishWindowStart == DateTimeOffset.MinValue)
        {
            _publishWindowStart = now;
            _publishCountWindow = 0;
            return _measuredHz;
        }

        _publishCountWindow++;
        var elapsed = now - _publishWindowStart;
        if (elapsed < TimeSpan.FromSeconds(1))
        {
            return _measuredHz;
        }

        var hz = _publishCountWindow / elapsed.TotalSeconds;
        _publishWindowStart = now;
        _publishCountWindow = 0;
        return _measuredHz = hz;
    }

    private void BeginStop_NoLock()
    {
        _publishingEnabled = false;
        if (_connectionState is not SimulatorConnectionState.Stopping and not SimulatorConnectionState.Stopped)
        {
            Transition_NoLock(SimulatorConnectionState.Stopping);
        }
    }

    private void CompleteStop_NoLock()
    {
        _ingress.Clear();
        _latestSnapshot = null;
        _retryAttempt = 0;
        ClearRetry_NoLock();
        _degradedReasons.Clear();
        _degradedSinceUtc = null;
        _presence = SimulatorPresence.Unknown;
        // Keep _lastError / _faultReason / journal until next Start so diagnostics stay honest after cleanup.
        _currentStep = "Stopped";
        Transition_NoLock(SimulatorConnectionState.Stopped);
        _startTask = null;
        _runTask = null;
        try
        {
            _runCts?.Dispose();
        }
        catch
        {
        }

        _runCts = null;
    }

    private void Transition_NoLock(SimulatorConnectionState next)
    {
        if (_connectionState == next)
        {
            RebuildHealth_NoLock();
            _raiseHealthPending = true;
            return;
        }

        var from = _connectionState;
        _connectionState = next;
        _lastTransitionUtc = _time.GetUtcNow();
        _lastTransitionLabel = $"{from}→{next}";
        AppendJournal_NoLock(_lastTransitionUtc.Value, _lastTransitionLabel!, _lastError);

        if (next is SimulatorConnectionState.Faulted)
        {
            _faultReason = TelemetryFaultFormatter.EnsureFaultReason(
                _faultReason ?? _lastError,
                $"Faulted during {_lastTransitionLabel}");
            _lastError = _faultReason;
        }

        RebuildHealth_NoLock();
        _raiseConnectionPending = true;
        _raiseHealthPending = true;
    }

    private void AppendJournal_NoLock(DateTimeOffset utc, string transition, string? detail = null)
    {
        _transitionJournal.Add(TelemetryFaultFormatter.FormatJournalEntry(utc, transition, detail));
        while (_transitionJournal.Count > TelemetryFaultFormatter.MaxJournalEntries)
        {
            _transitionJournal.RemoveAt(0);
        }
    }

    private void ClearRetry_NoLock()
    {
        _currentBackoff = null;
        _nextRetryUtc = null;
    }

    private void MarkDegraded_NoLock()
    {
        _degradedSinceUtc ??= _time.GetUtcNow();
        if (!_degradedReasons.Contains("link-loss", StringComparer.Ordinal))
        {
            _degradedReasons.Add("link-loss");
        }
    }

    private void SetStep(string step)
    {
        lock (_gate)
        {
            _currentStep = step;
            RebuildHealth_NoLock();
            _raiseHealthPending = true;
        }

        FlushEvents();
    }

    private void RebuildHealth_NoLock()
    {
        TimeSpan? age = null;
        if (_lastDataReceivedUtc is { } received)
        {
            age = _motionTick is { } tick ? _time.GetElapsedTime(tick) : _time.GetUtcNow() - received;
        }

        TimeSpan? degradedFor = null;
        if (_degradedSinceUtc is { } since)
        {
            degradedFor = _time.GetUtcNow() - since;
        }

        var global = _connectionState switch
        {
            SimulatorConnectionState.Stopped => TelemetryGlobalStatus.Stopped,
            SimulatorConnectionState.Faulted => TelemetryGlobalStatus.Faulted,
            SimulatorConnectionState.Connected when age is { } a && a <= _options.FreshnessWindow => TelemetryGlobalStatus.Ok,
            _ => TelemetryGlobalStatus.Degraded,
        };

        var faultReason = _connectionState is SimulatorConnectionState.Faulted
            ? TelemetryFaultFormatter.EnsureFaultReason(_faultReason ?? _lastError, "Faulted — reason unavailable")
            : _faultReason;

        _health = new TelemetryHealthSnapshot(
            ConnectionState: _connectionState,
            ConnectionStateLabel: _connectionState.ToString(),
            MsfsPresence: _presence,
            LastConnectedUtc: _lastConnectedUtc,
            LastDataReceivedUtc: _lastDataReceivedUtc,
            LatestSnapshotAge: age,
            EffectivePublishHz: _connectionState is SimulatorConnectionState.Connected or SimulatorConnectionState.Degraded
                ? _measuredHz
                : null,
            ReconnectCount: _reconnectCount,
            LastError: _lastError,
            CapabilityCount: CapabilitiesList.Count,
            GlobalStatus: global,
            DegradedReasons: _degradedReasons.ToArray(),
            RetryAttempt: _retryAttempt,
            CurrentBackoff: _currentBackoff,
            NextRetryUtc: _nextRetryUtc,
            DegradedSinceUtc: _degradedSinceUtc,
            DegradedDuration: degradedFor,
            LastTransitionUtc: _lastTransitionUtc,
            LastTransitionLabel: _lastTransitionLabel,
            FaultReason: faultReason,
            TransitionJournal: _transitionJournal.ToArray(),
            CurrentStep: _currentStep,
            DetectedEngineCount: _detectedEngineCount,
            LastEngineDataUtc: _lastEngineDataUtc,
            EngineGroupLabel: _engineGroupLabel,
            LastEngineSimVarFault: _lastEngineSimVarFault,
            CollectionMetrics: _session?.CollectionMetrics,
            BagProbe: _session is SimConnectNetSession real ? real.LastProbe : _session?.CaptureBagProbe(),
            NativeMessageCount: (_session as SimConnectNetSession)?.DispatchCount,
            RealtimePushCount: (_session as SimConnectNetSession)?.RealtimePushCount,
            SimulatorPaused: (_session as SimConnectNetSession)?.Paused == true);
    }

    /// <inheritdoc />
    public TelemetryBagProbeSnapshot CaptureBagProbe()
    {
        lock (_gate)
        {
            return _session?.CaptureBagProbe()
                   ?? TelemetryBagProbeSnapshot.Unavailable(_time.GetUtcNow());
        }
    }

    /// <inheritdoc />
    public string? DumpTelemetryBag()
    {
        var directory = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "MFDConnect",
            "Diagnostics");
        lock (_gate)
        {
            return _session?.DumpTelemetryBag(directory);
        }
    }

    /// <summary>
    /// TEMPORARY 016.7.1A — one automatic bag dump after enough samples for residual to have ticked.
    /// </summary>
    private void MaybeAutoDumpBagProbe_NoLock()
    {
        if (_samplesSinceConnect < 40)
        {
            return;
        }

        if (Interlocked.Exchange(ref _bagProbeAutoDumpArmed, 1) == 1)
        {
            return;
        }

        try
        {
            var directory = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "MFDConnect",
                "Diagnostics");
            var path = _session?.DumpTelemetryBag(directory);
            if (!string.IsNullOrWhiteSpace(path))
            {
                var probe = _session?.CaptureBagProbe();
                _lastError = probe is null
                    ? $"BAG-PROBE auto-dump → {path}"
                    : $"BAG-PROBE auto-dump → {path} · triage={probe.TriageHint} · engines={probe.EnginesPrefixCount} · HasRealtimeCache={probe.HasRealtimeCache}";
            }
        }
        catch (Exception ex)
        {
            _lastError = $"BAG-PROBE auto-dump failed: {ex.Message}";
            Volatile.Write(ref _bagProbeAutoDumpArmed, 0);
        }
    }

    private void FlushEvents()
    {
        bool raiseConnection;
        bool raiseHealth;
        lock (_gate)
        {
            raiseConnection = _raiseConnectionPending;
            raiseHealth = _raiseHealthPending;
            _raiseConnectionPending = false;
            _raiseHealthPending = false;
        }

        if (raiseConnection)
        {
            SafeRaise(() => ConnectionStateChanged?.Invoke(this, EventArgs.Empty));
        }

        if (raiseHealth)
        {
            SafeRaise(() => HealthChanged?.Invoke(this, EventArgs.Empty));
        }
    }

    private static void SafeRaise(Action raise)
    {
        try
        {
            raise();
        }
        catch
        {
            // Subscriber failures must never fault the SimConnect runtime / session Start.
        }
    }

    private void ThrowIfDisposed()
    {
        if (Volatile.Read(ref _disposed) != 0)
        {
            throw new ObjectDisposedException(nameof(SimConnectTelemetryProvider));
        }
    }

    private sealed class FixedSessionFactory(ISimConnectSession session) : ISimConnectSessionFactory
    {
        public ISimConnectSession Create(SimConnectTelemetryOptions options) => session;
    }
}
