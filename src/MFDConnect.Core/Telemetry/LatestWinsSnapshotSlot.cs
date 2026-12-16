using MFDConnect.Shared.Models.Telemetry;

namespace MFDConnect.Core.Telemetry;

/// <summary>
/// Per-consumer snapshot mailbox: always keeps the newest snapshot.
/// Delivery can run on a serial background worker. Consumers must not block;
/// use a UI dispatcher / dedicated pump if work is slow — intermediate Offers
/// while <see cref="IsBusy"/> replace the pending frame (latest-wins).
/// </summary>
public sealed class LatestWinsSnapshotSlot
{
    private readonly Action<AircraftStateSnapshot> _consumer;
    private readonly object _gate = new();
    private AircraftStateSnapshot? _pending;
    private readonly bool _background;
    private bool _closed;
    internal void Close()
    {
        lock (_gate) { _closed = true; _pending = null; }
    }

    private bool _busy;
    private long _faults;
    public long FaultCount => Interlocked.Read(ref _faults);
    public Exception? LastFault { get; private set; }
    private long _delivered;
    private long _dropped;

    public LatestWinsSnapshotSlot(Action<AircraftStateSnapshot> consumer, bool background = false)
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

    /// <summary>
    /// Stores <paramref name="snapshot"/> as the pending frame. If idle, delivers immediately
    /// (including any replacement frames that arrive via re-entrant Offers on another thread).
    /// If already busy, only the pending slot is updated and an intermediate drop is counted.
    /// </summary>
    public void Offer(AircraftStateSnapshot snapshot)
    {
        ArgumentNullException.ThrowIfNull(snapshot);

        lock (_gate)
        {
            if (_closed) return;
            if (_pending is not null)
            {
                Interlocked.Increment(ref _dropped);
            }

            _pending = snapshot;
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
            AircraftStateSnapshot? next;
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
