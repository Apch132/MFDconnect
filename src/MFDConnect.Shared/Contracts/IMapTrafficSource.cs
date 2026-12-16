using MFDConnect.Shared.Models.Map;

namespace MFDConnect.Shared.Contracts;

/// <summary>
/// Session traffic source for MAP overlay (011.3).
/// Never talks to MapLibre or SimConnect directly — ingest is pushed by higher layers / tests.
/// </summary>
public interface IMapTrafficSource
{
    MapTrafficState Traffic { get; }

    long Revision { get; }

    MapTrafficOptions Options { get; }

    event EventHandler? Changed;

    /// <summary>Full snapshot replace. Empty → UNAVAILABLE.</summary>
    void SetTraffic(
        IReadOnlyList<MapTrafficContact> contacts,
        DateTimeOffset? nowUtc = null,
        string? statusLabel = null);

    /// <summary>Incremental upsert by <see cref="MapTrafficContact.ContactId"/>.</summary>
    void UpsertContacts(
        IReadOnlyList<MapTrafficContact> contacts,
        DateTimeOffset? nowUtc = null,
        string? statusLabel = null);

    void RemoveContact(string contactId, DateTimeOffset? nowUtc = null);

    /// <summary>
    /// Recompute STALE / expire contacts. Bumps revision when the set or freshness changes.
    /// Does not raise <see cref="Changed"/> (compose path).
    /// </summary>
    void RefreshFreshness(DateTimeOffset nowUtc);

    /// <summary>Telemetry loss — clear contacts and go UNAVAILABLE.</summary>
    void MarkUnavailable(string? statusLabel = null);

    void Clear();
}

/// <summary>Latest survey only. Null means unavailable, empty means verified zero.</summary>
public interface IMapTrafficFeed
{
    bool IsRequested { get; }
    IDisposable RequestTraffic();
    int DemandEpoch { get; }
    void PostTraffic(MapTrafficContact[]? contacts, bool degraded=false, int generation=0, long sequence=0);
}
