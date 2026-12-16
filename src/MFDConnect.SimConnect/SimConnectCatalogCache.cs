using System.Collections.Concurrent;

namespace MFDConnect.SimConnect;

/// <summary>
/// One cached catalogue observation (business id + resolved wire name + optional channel).
/// </summary>
internal sealed record SimConnectCatalogCachedValue(
    string Id,
    string SimVarName,
    int? ChannelIndex,
    object? Value,
    DateTimeOffset ReceivedAtUtc,
    bool TimedOut,
    string? Fault);

/// <summary>
/// Thread-safe bag of catalogue values keyed by business id or <c>id#channel</c>.
/// </summary>
internal sealed class SimConnectCatalogValueBag
{
    private readonly ConcurrentDictionary<string, SimConnectCatalogCachedValue> _values =
        new(StringComparer.OrdinalIgnoreCase);

    /// <summary>Formats the dictionary key for an optional channel index.</summary>
    public static string FormatKey(string id, int? channelIndex = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(id);
        return channelIndex is null
            ? id
            : $"{id}#{channelIndex.Value}";
    }

    /// <summary>Inserts or replaces a cached observation.</summary>
    public void Set(SimConnectCatalogCachedValue value)
    {
        ArgumentNullException.ThrowIfNull(value);
        ArgumentException.ThrowIfNullOrWhiteSpace(value.Id);
        ArgumentException.ThrowIfNullOrWhiteSpace(value.SimVarName);

        _values[FormatKey(value.Id, value.ChannelIndex)] = value;
    }

    /// <summary>Attempts to read a cached observation.</summary>
    public bool TryGet(string id, out SimConnectCatalogCachedValue value, int? channelIndex = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(id);
        return _values.TryGetValue(FormatKey(id, channelIndex), out value!);
    }

    /// <summary>Returns a point-in-time copy of all cached observations.</summary>
    public IReadOnlyDictionary<string, SimConnectCatalogCachedValue> Snapshot() =>
        new Dictionary<string, SimConnectCatalogCachedValue>(_values, StringComparer.OrdinalIgnoreCase);

    /// <summary>Total number of cached keys (allocation-free — safe on the sample path).</summary>
    public int Count => _values.Count;

    /// <summary>
    /// Counts keys under a business-id prefix and reports the freshest / oldest receive time.
    /// Allocation-free so the 016.7.1C engine probe can run on every sample.
    /// </summary>
    public int CountByPrefix(
        string prefix,
        DateTimeOffset at,
        out TimeSpan? freshestAge,
        out TimeSpan? oldestAge)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(prefix);
        var count = 0;
        DateTimeOffset? newest = null;
        DateTimeOffset? oldest = null;
        foreach (var pair in _values)
        {
            if (!pair.Key.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            count++;
            var received = pair.Value.ReceivedAtUtc;
            if (newest is null || received > newest)
            {
                newest = received;
            }

            if (oldest is null || received < oldest)
            {
                oldest = received;
            }
        }

        freshestAge = newest is { } n ? at - n : null;
        oldestAge = oldest is { } o ? at - o : null;
        return count;
    }

    /// <summary>Removes every cached observation.</summary>
    // Remove only the observed key/value pair. A newer callback may have replaced it.
    public void Expire(DateTimeOffset now, MFDConnect.Shared.Contracts.ISimVarCatalog catalog)
    {
        foreach (var pair in _values)
        {
            if (!catalog.TryGet(pair.Value.Id, out var definition)) continue;
            var cadence = definition.Cadence;
            if (!MFDConnect.Shared.Models.SimConnectCatalog.SimVarCadenceSchedule.IsPeriodic(cadence)) continue;
            var ttl = MFDConnect.Shared.Models.SimConnectCatalog.SimVarCadenceSchedule.StaleThresholdOf(cadence);
            if (ttl < TimeSpan.FromSeconds(2)) ttl = TimeSpan.FromSeconds(2);
            if (now - pair.Value.ReceivedAtUtc > ttl) _values.TryRemove(pair);
        }
    }

    public void Clear() => _values.Clear();

    /// <summary>
    /// Removes all channel-indexed entries for the given business id (<c>id#*</c>),
    /// leaving a non-indexed <paramref name="id"/> entry intact when present.
    /// </summary>
    public void ClearChannels(string id)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(id);
        var prefix = id + "#";
        foreach (var key in _values.Keys)
        {
            if (key.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
            {
                _values.TryRemove(key, out _);
            }
        }
    }
}
