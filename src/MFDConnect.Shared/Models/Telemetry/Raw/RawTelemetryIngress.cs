namespace MFDConnect.Shared.Models.Telemetry.Raw;

/// <summary>Latest-wins raw frame slot — push, ordered, thread-safe, cancellable.</summary>
internal sealed class RawTelemetryIngress : IRawTelemetryIngress
{
    private readonly object _gate = new();
    private RawTelemetryFrame? _latest;
    private long _submitCount;
    private long _coalescedDropCount;
    private long _lastAcceptedSequence = -1;

    public long SubmitCount
    {
        get
        {
            lock (_gate)
            {
                return _submitCount;
            }
        }
    }

    public long CoalescedDropCount
    {
        get
        {
            lock (_gate)
            {
                return _coalescedDropCount;
            }
        }
    }

    public void Submit(RawTelemetryFrame frame, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(frame);
        cancellationToken.ThrowIfCancellationRequested();

        lock (_gate)
        {
            cancellationToken.ThrowIfCancellationRequested();

            // Stable order: ignore older frames when a newer one is already stored.
            if (_latest is not null && frame.FrameSequence < _lastAcceptedSequence)
            {
                _coalescedDropCount++;
                return;
            }

            // Coalesce only when a newer sequence replaces an unread previous frame.
            if (_latest is not null && frame.FrameSequence > _lastAcceptedSequence)
            {
                _coalescedDropCount++;
            }

            _latest = frame;
            _lastAcceptedSequence = frame.FrameSequence;
            _submitCount++;
        }
    }

    public bool TryGetLatest(out RawTelemetryFrame frame)
    {
        lock (_gate)
        {
            if (_latest is null)
            {
                frame = null!;
                return false;
            }

            frame = _latest;
            return true;
        }
    }

    public void Clear()
    {
        lock (_gate)
        {
            _latest = null;
            _submitCount = 0;
            _coalescedDropCount = 0;
            _lastAcceptedSequence = -1;
        }
    }
}
