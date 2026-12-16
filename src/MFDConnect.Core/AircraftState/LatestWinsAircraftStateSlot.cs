using DomainAircraftState = MFDConnect.Shared.Models.AircraftState.AircraftState;

namespace MFDConnect.Core.Aircraft;

/// <summary>
/// Per-consumer domain mailbox: always keeps the newest <see cref="DomainAircraftState"/>.
/// Delivery is synchronous on the caller thread; intermediate Offers while busy drop (latest-wins).
/// </summary>
public sealed class LatestWinsAircraftStateSlot
{
    private readonly Action<DomainAircraftState> _consumer;
    private readonly object _gate = new();
    private DomainAircraftState? _pending;
    private readonly bool _background;
    private bool _busy;
    private long _faults;
    public long FaultCount => Interlocked.Read(ref _faults);
    public Exception? LastFault { get; private set; }
    private long _delivered;
    private long _dropped;

    public LatestWinsAircraftStateSlot(Action<DomainAircraftState> consumer, bool background = false)
    {
        _background = background;
        _consumer = consumer ?? throw new ArgumentNullException(nameof(consumer));
    }

    public long DeliveredCount => Interlocked.Read(ref _delivered);

    public long DroppedCount => Interlocked.Read(ref _dropped);

    public bool IsBusy
    {
        get
        {
            lock (_gate)
            {
                return _busy;
            }
        }
    }

    internal void ClearPending()
    {
        lock (_gate) { if (_pending != null) _dropped++; _pending = null; }
    }

    private long _lastSequence = -1;
    private int _generation;
    private bool _closed;
    internal void Close()
    {
        lock (_gate) { _closed = true; _pending = null; }
    }

    public void Offer(DomainAircraftState state)
    {
        ArgumentNullException.ThrowIfNull(state);

        lock (_gate)
        {
            if (_closed) return;
            int generation = state.Metadata.AcquisitionGeneration;
            if (generation < _generation || generation == _generation && state.Metadata.Sequence < _lastSequence)
            {
                _dropped++;
                return;
            }
            _generation = generation;
            _lastSequence = state.Metadata.Sequence;
            if (_pending is not null)
            {
                Interlocked.Increment(ref _dropped);
            }

            _pending = state;
            if (_busy)
            {
                return;
            }

            _busy = true;
        }

        if (_background) _ = Task.Run(DeliverLoop);
        else DeliverLoop();
    }

    private void DeliverLoop()
    {
        while (true)
        {
            DomainAircraftState? next;
            lock (_gate)
            {
                next = _pending;
                _pending = null;
                if (next is null)
                {
                    _busy = false;
                    return;
                }
            }

            try
            {
                _consumer(next);
                Interlocked.Increment(ref _delivered);
            }
            catch (Exception error)
            {
                LastFault = error;
                Interlocked.Increment(ref _faults);
                System.Diagnostics.Trace.TraceError($"{GetType().Name}: {error}");
                // Keep draining. A concurrent Offer may already have filled the pending slot.
            }
        }
    }
}
