using MFDConnect.Hardware.Parsing;
using MFDConnect.Shared.Contracts;
using MFDConnect.Shared.Models.Hardware;

namespace MFDConnect.Hardware.Input;

/// <summary>
/// Continuous CarrierAce MFD C HID reader (009.2).
/// Parses reports, diffs transitions, raises events — never talks to UI or navigation.
/// </summary>
public sealed class CarrierAceHardwareInputReader : IHardwareInputReader
{
    public const string EventSource = "carrierace-hid";

    private readonly string _devicePath;
    private readonly CarrierAceParser _parser;
    private readonly ICarrierAceStateDiffer _differ;
    private readonly IHidReportStreamFactory _streamFactory;
    private readonly object _gate = new();

    private CancellationTokenSource? _loopCts;
    private Task? _loopTask;
    private IHidReportStream? _stream;
    private CarrierAceState? _previousState;
    private HardwareSnapshot? _currentSnapshot;
    private HardwareRuntimeState _state = HardwareRuntimeState.Disconnected;
    private long _sequence;
    private bool _disposed;

    public CarrierAceHardwareInputReader(
        string deviceId,
        string devicePath,
        CarrierAceParser parser,
        ICarrierAceStateDiffer differ,
        IHidReportStreamFactory streamFactory)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(deviceId);
        ArgumentException.ThrowIfNullOrWhiteSpace(devicePath);

        DeviceId = deviceId;
        _devicePath = devicePath;
        _parser = parser ?? throw new ArgumentNullException(nameof(parser));
        _differ = differ ?? throw new ArgumentNullException(nameof(differ));
        _streamFactory = streamFactory ?? throw new ArgumentNullException(nameof(streamFactory));
    }

    public string DeviceId { get; }

    public HardwareRuntimeState State
    {
        get
        {
            lock (_gate)
            {
                return _state;
            }
        }
    }

    public HardwareSnapshot? CurrentSnapshot
    {
        get
        {
            lock (_gate)
            {
                return _currentSnapshot;
            }
        }
    }

    public event EventHandler<HardwareInputEvent>? InputReceived;

    public event EventHandler<HardwareSnapshot>? SnapshotUpdated;

    public async Task StartAsync(CancellationToken cancellationToken)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        cancellationToken.ThrowIfCancellationRequested();

        lock (_gate)
        {
            if (_loopTask is { IsCompleted: false })
            {
                return;
            }

            SetState_NoLock(HardwareRuntimeState.Connecting);
            _previousState = null;
        }

        if (!_streamFactory.TryOpen(_devicePath, out var stream, out var openError) || stream is null)
        {
            PublishLifecycle(new DeviceFaultedEvent(
                DeviceId,
                DateTimeOffset.UtcNow,
                NextSequence(),
                EventSource,
                openError ?? "Failed to open HID stream."));
            lock (_gate)
            {
                SetState_NoLock(HardwareRuntimeState.Faulted);
            }

            return;
        }

        lock (_gate)
        {
            _stream = stream;
            SetState_NoLock(HardwareRuntimeState.Ready);
            _loopCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            var token = _loopCts.Token;
            _loopTask = Task.Run(() => RunLoopAsync(stream, token), CancellationToken.None);
        }

        await Task.CompletedTask.ConfigureAwait(false);
    }

    public async Task StopAsync(CancellationToken cancellationToken)
    {
        Task? loop;
        CancellationTokenSource? cts;
        lock (_gate)
        {
            if (_state is HardwareRuntimeState.Stopped or HardwareRuntimeState.Disconnected
                && _loopTask is null or { IsCompleted: true })
            {
                SetState_NoLock(HardwareRuntimeState.Stopped);
                return;
            }

            SetState_NoLock(HardwareRuntimeState.Stopping);
            cts = _loopCts;
            loop = _loopTask;
        }

        try
        {
            cts?.Cancel();
        }
        catch
        {
            // ignore
        }

        if (loop is not null)
        {
            try
            {
                await loop.WaitAsync(cancellationToken).ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
                // Stop requested while awaiting loop.
            }
            catch (Exception)
            {
                // Loop faults are surfaced as DeviceFaulted already.
            }
        }

        await CloseStreamAsync().ConfigureAwait(false);

        lock (_gate)
        {
            _loopCts?.Dispose();
            _loopCts = null;
            _loopTask = null;
            _previousState = null;
            SetState_NoLock(HardwareRuntimeState.Stopped);
        }
    }

    public async ValueTask DisposeAsync()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        try
        {
            await StopAsync(CancellationToken.None).ConfigureAwait(false);
        }
        catch
        {
            // Best-effort dispose.
        }
    }

    private async Task RunLoopAsync(IHidReportStream stream, CancellationToken cancellationToken)
    {
        var buffer = new byte[CarrierAceParser.ReportLength];
        var connectedPublished = false;

        try
        {
            while (!cancellationToken.IsCancellationRequested)
            {
                int read;
                try
                {
                    read = await stream.ReadAsync(buffer, cancellationToken).ConfigureAwait(false);
                }
                catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
                {
                    break;
                }
                catch (Exception ex)
                {
                    PublishLifecycle(new DeviceFaultedEvent(
                        DeviceId,
                        DateTimeOffset.UtcNow,
                        NextSequence(),
                        EventSource,
                        $"{ex.GetType().Name}: {ex.Message}"));
                    if (connectedPublished)
                    {
                        PublishLifecycle(new DeviceDisconnectedEvent(
                            DeviceId,
                            DateTimeOffset.UtcNow,
                            NextSequence(),
                            EventSource));
                    }

                    lock (_gate)
                    {
                        SetState_NoLock(HardwareRuntimeState.Faulted);
                    }

                    return;
                }

                if (read <= 0)
                {
                    // Read timeout — keep polling (non-blocking connect/disconnect checks).
                    continue;
                }

                var result = _parser.Parse(buffer.AsSpan(0, Math.Min(read, buffer.Length)));
                if (!result.IsSuccess || result.State is null)
                {
                    continue;
                }

                var now = DateTimeOffset.UtcNow;
                var current = result.State;

                if (!connectedPublished)
                {
                    connectedPublished = true;
                    PublishLifecycle(new DeviceConnectedEvent(
                        DeviceId, now, NextSequence(), EventSource));
                }

                CarrierAceState? previous;
                HardwareSnapshot snapshot;
                lock (_gate)
                {
                    previous = _previousState;
                    if (previous is not null && previous.EqualsState(current))
                    {
                        continue;
                    }

                    _previousState = current;
                    snapshot = CarrierAceSnapshotFactory.Create(
                        DeviceId,
                        current,
                        now,
                        HardwareConnectionStatus.Present);
                    _currentSnapshot = snapshot;
                }

                RaiseSnapshot(snapshot);

                // Sample the maintained selector on first report and reconnect.
                // Do not synthesize button presses from the baseline.
                if (previous is null)
                {
                    RaiseInput(new SwitchPositionChangedEvent(DeviceId, CarrierAceControlIds.SideSwitch,
                        now, NextSequence(), EventSource + ":baseline", current.SideSwitch, current.SideSwitch.ToString()));
                }

                var transitions = _differ.Diff(
                    DeviceId,
                    previous,
                    current,
                    now,
                    sequenceNumber: null,
                    source: EventSource);

                foreach (var evt in transitions)
                {
                    var numbered = WithSequence(evt, NextSequence());
                    RaiseInput(numbered);
                }
            }

            if (connectedPublished)
            {
                PublishLifecycle(new DeviceDisconnectedEvent(
                    DeviceId,
                    DateTimeOffset.UtcNow,
                    NextSequence(),
                    EventSource));
            }
        }
        finally
        {
            await CloseStreamAsync().ConfigureAwait(false);
        }
    }

    private async Task CloseStreamAsync()
    {
        IHidReportStream? stream;
        lock (_gate)
        {
            stream = _stream;
            _stream = null;
        }

        if (stream is not null)
        {
            try
            {
                await stream.DisposeAsync().ConfigureAwait(false);
            }
            catch
            {
                // Best-effort.
            }
        }
    }

    private void PublishLifecycle(HardwareInputEvent evt) => RaiseInput(evt);

    private void RaiseInput(HardwareInputEvent evt)
    {
        var handlers = InputReceived;
        if (handlers is null)
        {
            return;
        }

        foreach (EventHandler<HardwareInputEvent> handler in handlers.GetInvocationList())
        {
            try
            {
                handler(this, evt);
            }
            catch
            {
                // Never let a subscriber fault the reader loop.
            }
        }
    }

    private void RaiseSnapshot(HardwareSnapshot snapshot)
    {
        var handlers = SnapshotUpdated;
        if (handlers is null)
        {
            return;
        }

        foreach (EventHandler<HardwareSnapshot> handler in handlers.GetInvocationList())
        {
            try
            {
                handler(this, snapshot);
            }
            catch
            {
                // Isolated.
            }
        }
    }

    private long NextSequence() => Interlocked.Increment(ref _sequence);

    private void SetState_NoLock(HardwareRuntimeState state) => _state = state;

    private static HardwareInputEvent WithSequence(HardwareInputEvent evt, long sequence) => evt switch
    {
        ButtonPressedEvent e => e with { SequenceNumber = sequence },
        ButtonReleasedEvent e => e with { SequenceNumber = sequence },
        AxisChangedEvent e => e with { SequenceNumber = sequence },
        SwitchPositionChangedEvent e => e with { SequenceNumber = sequence },
        EncoderSteppedEvent e => e with { SequenceNumber = sequence },
        DeviceConnectedEvent e => e with { SequenceNumber = sequence },
        DeviceDisconnectedEvent e => e with { SequenceNumber = sequence },
        DeviceFaultedEvent e => e with { SequenceNumber = sequence },
        _ => evt,
    };
}

