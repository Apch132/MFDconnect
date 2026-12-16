using MFDConnect.Shared.Models.AircraftState;
using DomainAircraftState = MFDConnect.Shared.Models.AircraftState.AircraftState;

namespace MFDConnect.Core.Aircraft;

/// <summary>
/// Domain aircraft-state bus: holds the latest published state and fans out
/// to latest-wins subscribers with deterministic specialized notifications.
/// </summary>
public sealed class AircraftStateStore(bool isolateConsumers = false, Func<int,bool>? accepts = null)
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

    private readonly object _gate = new();
    private readonly List<LatestWinsAircraftStateSlot> _slots = [];
    private DomainAircraftState? _current;
    private AircraftStateAvailability _availability = AircraftStateAvailability.None;
    private AircraftDegradationLevel _degradation = AircraftDegradationLevel.Hard;
    private long _publishAccepted;
    private long _publishSuppressed;
    private long _stateChanged;
    private long _availabilityChanged;
    private long _degradationChanged;

    internal void Invalidate()
    {
        lock (_gate)
        {
            _current = null;
            foreach (var slot in _slots) slot.ClearPending();
        }
    }

    public long FanoutFaultCount
    {
        get { lock (_gate) return _slots.Sum(slot => slot.FaultCount); }
    }

    public DomainAircraftState? Current
    {
        get
        {
            DomainAircraftState? current;
            lock (_gate) current = _current;
            return current != null && accepts?.Invoke(current.Metadata.AcquisitionGeneration) == false ? null : current;
        }
    }

    public AircraftStateAvailability Availability
    {
        get
        {
            lock (_gate)
            {
                return _availability;
            }
        }
    }

    public AircraftDegradationLevel Degradation
    {
        get
        {
            lock (_gate)
            {
                return _degradation;
            }
        }
    }

    public int SubscriberCount
    {
        get
        {
            lock (_gate)
            {
                return _slots.Count;
            }
        }
    }

    /// <summary>Aggregate intermediate frames dropped by latest-wins mailboxes.</summary>
    public long FanoutDroppedCount
    {
        get
        {
            lock (_gate)
            {
                long total = 0;
                foreach (var slot in _slots)
                {
                    total += slot.DroppedCount;
                }

                return total;
            }
        }
    }

    public AircraftStateDiagnostics Diagnostics
    {
        get
        {
            lock (_gate)
            {
                long dropped = 0;
                foreach (var slot in _slots)
                {
                    dropped += slot.DroppedCount;
                }

                return new AircraftStateDiagnostics(
                    PublishAcceptedCount: _publishAccepted,
                    PublishSuppressedCount: _publishSuppressed,
                    StateChangedCount: _stateChanged,
                    AvailabilityChangedCount: _availabilityChanged,
                    DegradationChangedCount: _degradationChanged,
                    FanoutDroppedCount: dropped,
                    LastSequence: _current?.Metadata.Sequence,
                    SubscriberCount: _slots.Count,
                    Availability: _availability,
                    Degradation: _degradation);
            }
        }
    }

    public event EventHandler<DomainAircraftState>? StateChanged;

    public event EventHandler? AvailabilityChanged;

    public event EventHandler? DegradationChanged;

    /// <summary>
    /// Publishes an immutable domain state (latest-wins).
    /// Returns false when the publication is suppressed (identical or stale sequence).
    /// </summary>
    public bool Publish(DomainAircraftState state)
    {
        ArgumentNullException.ThrowIfNull(state);

        bool availabilityChanged;
        bool degradationChanged;
        LatestWinsAircraftStateSlot[] slots;
        lock (_gate)
        {
            if (ShouldSuppress(state))
            {
                _publishSuppressed++;
                return false;
            }

            var previousAvailability = _availability;
            var previousDegradation = _degradation;
            _current = state;
            _availability = state.Meta.Availability;
            _degradation = state.Meta.Degradation;
            availabilityChanged = previousAvailability != _availability;
            degradationChanged = previousDegradation != _degradation;
            _publishAccepted++;
            _stateChanged++;
            if (availabilityChanged)
            {
                _availabilityChanged++;
            }

            if (degradationChanged)
            {
                _degradationChanged++;
            }

            slots = _slots.ToArray();
        }

        // Deterministic order outside the lock: State → Availability → Degradation → fan-out.
        Notify(StateChanged, state);
        if (availabilityChanged)
        {
            Notify(AvailabilityChanged, EventArgs.Empty);
        }

        if (degradationChanged)
        {
            Notify(DegradationChanged, EventArgs.Empty);
        }

        foreach (var slot in slots)
        {
            try
            {
                slot.Offer(state);
            }
            catch
            {
                // One failing consumer must not block others.
            }
        }

        return true;
    }

    /// <summary>
    /// Updates chrome-only aggregate signals before the first projection.
    /// </summary>
    public bool SetPreProjectionAggregates(
        AircraftStateAvailability availability,
        AircraftDegradationLevel degradation)
    {
        bool availabilityChanged;
        bool degradationChanged;
        lock (_gate)
        {
            if (_current is not null)
            {
                return false;
            }

            if (_availability == availability && _degradation == degradation)
            {
                _publishSuppressed++;
                return false;
            }

            var previousAvailability = _availability;
            var previousDegradation = _degradation;
            _availability = availability;
            _degradation = degradation;
            availabilityChanged = previousAvailability != _availability;
            degradationChanged = previousDegradation != _degradation;
            if (availabilityChanged)
            {
                _availabilityChanged++;
            }

            if (degradationChanged)
            {
                _degradationChanged++;
            }
        }

        if (availabilityChanged)
        {
            Notify(AvailabilityChanged, EventArgs.Empty);
        }

        if (degradationChanged)
        {
            Notify(DegradationChanged, EventArgs.Empty);
        }

        return availabilityChanged || degradationChanged;
    }

    public IDisposable Subscribe(Action<DomainAircraftState> consumer)
    {
        ArgumentNullException.ThrowIfNull(consumer);

        var slot = new LatestWinsAircraftStateSlot(state =>
        {
            if (accepts?.Invoke(state.Metadata.AcquisitionGeneration) != false) consumer(state);
        }, isolateConsumers);
        DomainAircraftState? latest;
        lock (_gate)
        {
            _slots.Add(slot);
            latest = _current;
        }

        if (latest is not null)
        {
            slot.Offer(latest);
        }

        return new Subscription(() => RemoveSlot(slot));
    }

    private bool ShouldSuppress(DomainAircraftState state)
    {
        if (_current is null)
        {
            return false;
        }

        if (state.Metadata.AcquisitionGeneration != _current.Metadata.AcquisitionGeneration)
            return state.Metadata.AcquisitionGeneration < _current.Metadata.AcquisitionGeneration;
        // Latest-wins: never regress sequence.
        if (state.Metadata.Sequence < _current.Metadata.Sequence)
        {
            return true;
        }

        // Identical publication (same sequence + content) — no redundant notify.
        return state.Equals(_current);
    }

    private void RemoveSlot(LatestWinsAircraftStateSlot slot)
    {
        lock (_gate)
        {
            _slots.Remove(slot);
            slot.Close();
        }
    }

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
