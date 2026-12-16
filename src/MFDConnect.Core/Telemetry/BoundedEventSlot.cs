using MFDConnect.Shared.Models.Telemetry;

namespace MFDConnect.Core.Telemetry;

/// <summary>
/// Per-consumer bounded event mailbox with drop-oldest when saturated.
/// Optional serial background delivery isolates each subscriber.
/// </summary>
public sealed class BoundedEventSlot
{
    private readonly Action<TelemetryEvent> _consumer;
    private readonly Queue<TelemetryEvent> _queue;
    private readonly object _gate = new();
    private readonly int _capacity;
    private readonly bool _background;
    private bool _closed;
    internal void Close()
    {
        lock (_gate) { _closed = true; _queue.Clear(); }
    }
    private bool _busy;
    private long _faults;
    public long FaultCount => Interlocked.Read(ref _faults);
    public Exception? LastFault { get; private set; }
    private long _delivered;
    private long _dropped;

    public BoundedEventSlot(Action<TelemetryEvent> consumer, int capacity = 64, bool background = false)
    {
        _background = background;
        _consumer = consumer ?? throw new ArgumentNullException(nameof(consumer));
        if (capacity < 1)
        {
            throw new ArgumentOutOfRangeException(nameof(capacity));
        }

        _capacity = capacity;
        _queue = new Queue<TelemetryEvent>(capacity);
    }

    public int Capacity => _capacity;

    public long DeliveredCount => Interlocked.Read(ref _delivered);

    public long DroppedCount => Interlocked.Read(ref _dropped);

    public void Offer(TelemetryEvent evt)
    {
        ArgumentNullException.ThrowIfNull(evt);

        lock (_gate)
        {
            if (_closed) return;
            _queue.Enqueue(evt);
            while (_queue.Count > _capacity)
            {
                _ = _queue.Dequeue();
                Interlocked.Increment(ref _dropped);
            }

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
            TelemetryEvent? next;
            lock (_gate)
            {
                if (_queue.Count == 0)
                {
                    _busy = false;
                    return;
                }

                next = _queue.Dequeue();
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
