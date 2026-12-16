namespace MFDConnect.SimConnect;

/// <summary>
/// Bounded SendId → operation correlation for SimConnect exception diagnostics (010.2A / 010.2C).
/// Supports in-flight pending context so OnRecvException during GetAsync still resolves CORR.
/// Purged on each connection generation.
/// </summary>
internal sealed class SimConnectPacketCorrelationRegistry
{
    public const int DefaultCapacity = 256;

    private readonly object _gate = new();
    private readonly LinkedList<SimConnectPacketCorrelationEntry> _entries = new();
    private readonly int _capacity;
    private int _generation;
    private long _callSequence;
    private SimConnectPacketCorrelationEntry? _inFlight;

    public SimConnectPacketCorrelationRegistry(int capacity = DefaultCapacity)
    {
        if (capacity < 8)
        {
            throw new ArgumentOutOfRangeException(nameof(capacity));
        }

        _capacity = capacity;
    }

    public int Generation
    {
        get
        {
            lock (_gate)
            {
                return _generation;
            }
        }
    }

    public int Count
    {
        get
        {
            lock (_gate)
            {
                return _entries.Count;
            }
        }
    }

    /// <summary>Starts a new connection generation and clears all correlations.</summary>
    public int BeginGeneration()
    {
        lock (_gate)
        {
            _generation++;
            _entries.Clear();
            _inFlight = null;
            _callSequence = 0;
            return _generation;
        }
    }

    /// <summary>
    /// Marks the operation that is about to call into SimConnect.NET so an async
    /// <c>OnRecvException</c> can resolve CORR before <see cref="Record"/> runs.
    /// </summary>
    public SimConnectPacketCorrelationEntry BeginInFlight(
        string operation,
        string? simVarName,
        string? unit,
        string? catalogId,
        string? group,
        string? cadence)
    {
        lock (_gate)
        {
            _callSequence++;
            var entry = new SimConnectPacketCorrelationEntry(
                SendId: 0,
                ConnectionGeneration: _generation,
                TimestampUtc: DateTimeOffset.UtcNow,
                Operation: operation,
                SimVarName: simVarName,
                Unit: unit,
                CatalogId: catalogId,
                Group: group,
                Cadence: cadence,
                RequestId: null,
                DefinitionId: null,
                ObjectId: 0,
                CallSequence: _callSequence,
                IsPending: true);
            _inFlight = entry;
            return entry;
        }
    }

    public void EndInFlight()
    {
        lock (_gate)
        {
            _inFlight = null;
        }
    }

    public bool TryGetInFlight(out SimConnectPacketCorrelationEntry entry)
    {
        lock (_gate)
        {
            if (_inFlight is { } pending)
            {
                entry = pending;
                return true;
            }
        }

        entry = default!;
        return false;
    }

    public void Record(SimConnectPacketCorrelationEntry entry)
    {
        ArgumentNullException.ThrowIfNull(entry);

        lock (_gate)
        {
            if (entry.ConnectionGeneration != _generation)
            {
                return;
            }

            // Prefer newest entry for a SendId (overwrite by removing older match).
            for (var node = _entries.Last; node is not null; node = node.Previous)
            {
                if (node.Value.SendId == entry.SendId && entry.SendId != 0)
                {
                    _entries.Remove(node);
                    break;
                }
            }

            _entries.AddLast(entry);
            while (_entries.Count > _capacity)
            {
                _entries.RemoveFirst();
            }
        }
    }

    public bool TryFind(uint sendId, out SimConnectPacketCorrelationEntry entry)
    {
        lock (_gate)
        {
            for (var node = _entries.Last; node is not null; node = node.Previous)
            {
                if (node.Value.SendId == sendId)
                {
                    entry = node.Value;
                    return true;
                }
            }

        }

        entry = default!;
        return false;
    }

    public void Clear()
    {
        lock (_gate)
        {
            _entries.Clear();
            _inFlight = null;
        }
    }
}

/// <summary>One correlated SimConnect outbound packet.</summary>
internal sealed record SimConnectPacketCorrelationEntry(
    uint SendId,
    int ConnectionGeneration,
    DateTimeOffset TimestampUtc,
    string Operation,
    string? SimVarName,
    string? Unit,
    string? CatalogId,
    string? Group,
    string? Cadence,
    uint? RequestId,
    uint? DefinitionId,
    uint ObjectId,
    long CallSequence = 0,
    bool IsPending = false);
