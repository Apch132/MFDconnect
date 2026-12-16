using MFDConnect.Shared.Contracts;
using MFDConnect.Shared.Models.Telemetry;

namespace MFDConnect.Core.Telemetry;

/// <summary>
/// Core coordination over a single <see cref="ITelemetryProvider"/> source.
/// Multiple consumers share the same projection without opening extra connections.
/// Snapshot fan-out: latest-wins per consumer (slow consumers drop intermediate frames).
/// Event fan-out: bounded drop-oldest mailbox per consumer.
/// </summary>
public sealed class AircraftStateCoordinator : IDisposable
{
    private void Notify<T>(EventHandler<T>? handlers, T value)
    {
        foreach (var callback in Delegate.EnumerateInvocationList(handlers))
        {
            try { callback(this, value); }
            catch (Exception ex) { System.Diagnostics.Trace.TraceError($"Observer failed: {ex}"); }
        }
    }

    private void Notify(EventHandler? handlers, EventArgs value)
    {
        foreach (var callback in Delegate.EnumerateInvocationList(handlers))
        {
            try { callback(this, value); }
            catch (Exception ex) { System.Diagnostics.Trace.TraceError($"Observer failed: {ex}"); }
        }
    }

    private readonly ITelemetryProvider _provider;
    private readonly int _eventMailboxCapacity;
    private readonly object _gate = new();
    private readonly List<LatestWinsSnapshotSlot> _snapshotSlots = [];
    private readonly List<BoundedEventSlot> _eventSlots = [];
    private readonly List<Action<SimulatorConnectionState>> _stateConsumers = [];
    private bool _disposed;
    private readonly bool _isolate;

    public AircraftStateCoordinator(ITelemetryProvider provider, int eventMailboxCapacity = 64, bool isolate = false)
    {
        _isolate = isolate;
        _provider = provider ?? throw new ArgumentNullException(nameof(provider));
        if (eventMailboxCapacity < 1)
        {
            throw new ArgumentOutOfRangeException(nameof(eventMailboxCapacity));
        }

        _eventMailboxCapacity = eventMailboxCapacity;
        _provider.SnapshotUpdated += OnSnapshotUpdated;
        _provider.TelemetryEventRaised += OnTelemetryEventRaised;
        _provider.ConnectionStateChanged += OnConnectionStateChanged;
        _provider.HealthChanged += OnHealthChanged;
    }

    public SimulatorConnectionState ConnectionState => _provider.ConnectionState;

    public TelemetryHealthSnapshot Health => _provider.Health;

    public AircraftStateSnapshot? Current => _provider.LatestSnapshot;

    public ITelemetryProvider Source => _provider;

    public int SnapshotConsumerCount
    {
        get
        {
            lock (_gate)
            {
                return _snapshotSlots.Count;
            }
        }
    }

    public int EventConsumerCount
    {
        get
        {
            lock (_gate)
            {
                return _eventSlots.Count;
            }
        }
    }

    /// <summary>Aggregate intermediate snapshot frames dropped by latest-wins mailboxes.</summary>
    public long SnapshotFanoutDroppedCount
    {
        get
        {
            lock (_gate)
            {
                long total = 0;
                foreach (var slot in _snapshotSlots)
                {
                    total += slot.DroppedCount;
                }

                return total;
            }
        }
    }

    /// <summary>Aggregate events dropped by saturated bounded mailboxes.</summary>
    public long EventFanoutDroppedCount
    {
        get
        {
            lock (_gate)
            {
                long total = 0;
                foreach (var slot in _eventSlots)
                {
                    total += slot.DroppedCount;
                }

                return total;
            }
        }
    }

    public event EventHandler<AircraftStateSnapshot>? SnapshotChanged;

    public event EventHandler<TelemetryEvent>? EventRaised;

    public event EventHandler? ConnectionStateChanged;

    public event EventHandler? HealthChanged;

    /// <summary>Registers a snapshot consumer with latest-wins isolation. Dispose to unsubscribe.</summary>
    public IDisposable AddSnapshotConsumer(Action<AircraftStateSnapshot> consumer)
    {
        ArgumentNullException.ThrowIfNull(consumer);
        ThrowIfDisposed();
        var slot = new LatestWinsSnapshotSlot(snapshot =>
        {
            if (snapshot.Metadata.AcquisitionGeneration == 0 ||
                Current?.Metadata.AcquisitionGeneration == snapshot.Metadata.AcquisitionGeneration)
                consumer(snapshot);
        }, _isolate);
        lock (_gate)
        {
            _snapshotSlots.Add(slot);
        }

        return new Subscription(() => RemoveSnapshotSlot(slot));
    }

    public IDisposable AddEventConsumer(Action<TelemetryEvent> consumer)
    {
        ArgumentNullException.ThrowIfNull(consumer);
        ThrowIfDisposed();
        var slot = new BoundedEventSlot(consumer, _eventMailboxCapacity, _isolate);
        lock (_gate)
        {
            _eventSlots.Add(slot);
        }

        return new Subscription(() => RemoveEventSlot(slot));
    }

    public IDisposable AddConnectionStateConsumer(Action<SimulatorConnectionState> consumer)
    {
        ArgumentNullException.ThrowIfNull(consumer);
        ThrowIfDisposed();
        lock (_gate)
        {
            _stateConsumers.Add(consumer);
        }

        return new Subscription(() => RemoveStateConsumer(consumer));
    }

    public Task StartAsync(CancellationToken cancellationToken = default) =>
        _provider.StartAsync(cancellationToken);

    public Task StopAsync(CancellationToken cancellationToken = default) =>
        _provider.StopAsync(cancellationToken);

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _provider.SnapshotUpdated -= OnSnapshotUpdated;
        _provider.TelemetryEventRaised -= OnTelemetryEventRaised;
        _provider.ConnectionStateChanged -= OnConnectionStateChanged;
        _provider.HealthChanged -= OnHealthChanged;
        lock (_gate)
        {
            foreach (var slot in _snapshotSlots) slot.Close();
            foreach (var slot in _eventSlots) slot.Close();
            _snapshotSlots.Clear();
            _eventSlots.Clear();
            _stateConsumers.Clear();
        }
    }

    private void RemoveSnapshotSlot(LatestWinsSnapshotSlot slot)
    {
        lock (_gate)
        {
            slot.Close();
            _snapshotSlots.Remove(slot);
        }
    }

    private void RemoveEventSlot(BoundedEventSlot slot)
    {
        lock (_gate)
        {
            slot.Close();
            _eventSlots.Remove(slot);
        }
    }

    private void RemoveStateConsumer(Action<SimulatorConnectionState> consumer)
    {
        lock (_gate)
        {
            _stateConsumers.Remove(consumer);
        }
    }

    private void OnSnapshotUpdated(object? sender, AircraftStateSnapshot snapshot)
    {
        LatestWinsSnapshotSlot[] slots;
        lock (_gate)
        {
            slots = _snapshotSlots.ToArray();
        }

        Notify(SnapshotChanged, snapshot);
        foreach (var slot in slots)
        {
            try
            {
                slot.Offer(snapshot);
            }
            catch
            {
                // One failing consumer must not block others; drops are tracked on the slot.
            }
        }
    }

    private void OnTelemetryEventRaised(object? sender, TelemetryEvent evt)
    {
        BoundedEventSlot[] slots;
        lock (_gate)
        {
            slots = _eventSlots.ToArray();
        }

        Notify(EventRaised, evt);
        foreach (var slot in slots)
        {
            try
            {
                slot.Offer(evt);
            }
            catch
            {
            }
        }
    }

    private void OnConnectionStateChanged(object? sender, EventArgs e)
    {
        var state = _provider.ConnectionState;
        Action<SimulatorConnectionState>[] consumers;
        lock (_gate)
        {
            consumers = _stateConsumers.ToArray();
        }

        Notify(ConnectionStateChanged, EventArgs.Empty);
        foreach (var consumer in consumers)
        {
            try
            {
                consumer(state);
            }
            catch
            {
            }
        }
    }

    private void OnHealthChanged(object? sender, EventArgs e) =>
        Notify(HealthChanged, EventArgs.Empty);

    private void ThrowIfDisposed() => ObjectDisposedException.ThrowIf(_disposed, this);

    private sealed class Subscription(Action unsubscribe) : IDisposable
    {
        private Action? _unsubscribe = unsubscribe;

        public void Dispose()
        {
            var action = Interlocked.Exchange(ref _unsubscribe, null);
            action?.Invoke();
        }
    }
}
