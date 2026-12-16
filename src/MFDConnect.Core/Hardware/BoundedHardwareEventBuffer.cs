using MFDConnect.Shared.Models.Hardware;

namespace MFDConnect.Core.Hardware;

/// <summary>Bounded ring buffer for hardware diagnostic events (no unbounded streams).</summary>
public sealed class BoundedHardwareEventBuffer
{
    private readonly Queue<HardwareInputEvent> _items = new();
    private readonly object _gate = new();

    public BoundedHardwareEventBuffer(int capacity = 64)
    {
        if (capacity < 1)
        {
            throw new ArgumentOutOfRangeException(nameof(capacity));
        }

        Capacity = capacity;
    }

    public int Capacity { get; }

    public int Count
    {
        get
        {
            lock (_gate)
            {
                return _items.Count;
            }
        }
    }

    public void Add(HardwareInputEvent item)
    {
        ArgumentNullException.ThrowIfNull(item);

        lock (_gate)
        {
            _items.Enqueue(item);
            while (_items.Count > Capacity)
            {
                _ = _items.Dequeue();
            }
        }
    }

    public IReadOnlyList<HardwareInputEvent> Snapshot()
    {
        lock (_gate)
        {
            return _items.ToArray();
        }
    }
}
