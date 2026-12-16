using MFDConnect.Shared.Models.Map;

namespace MFDConnect.Shared.Contracts;

/// <summary>
/// Session navigation-aids source for MAP overlay (011.5).
/// Never talks to MapLibre, network, or SimConnect directly — ingest is pushed by higher layers / tests.
/// </summary>
public interface IMapNavigationSource
{
    MapNavigationState Navigation { get; }

    long Revision { get; }

    MapNavigationOptions Options { get; }

    event EventHandler? Changed;

    /// <summary>Full snapshot replace. Empty → UNAVAILABLE.</summary>
    void SetNavigation(
        IReadOnlyList<MapNavigationFeature> features,
        DateTimeOffset? nowUtc = null,
        string? statusLabel = null);

    /// <summary>Incremental upsert by <see cref="MapNavigationFeature.FeatureId"/>.</summary>
    void UpsertFeatures(
        IReadOnlyList<MapNavigationFeature> features,
        DateTimeOffset? nowUtc = null,
        string? statusLabel = null);

    void RemoveFeature(string featureId, DateTimeOffset? nowUtc = null);

    /// <summary>
    /// Recompute STALE / expire features. Bumps revision when the set or freshness changes.
    /// Does not raise <see cref="Changed"/> (compose path).
    /// </summary>
    void RefreshFreshness(DateTimeOffset nowUtc);

    /// <summary>Telemetry / feed loss — clear features and go UNAVAILABLE.</summary>
    void MarkUnavailable(string? statusLabel = null);

    /// <summary>Honesty path when no navaid backend is wired — NOT_IMPLEMENTED.</summary>
    void MarkNotImplemented(string? statusLabel = null);

    void Clear();
}

/// <summary>Demand and asynchronous regional snapshots shared by all MAP windows.</summary>
public interface IMapNavigationFeed
{
    bool IsRequested { get; }
    int DemandEpoch { get; }
    IDisposable RequestNavigation();
    /// <summary>Null is unavailable, empty is a confirmed empty inventory.</summary>
    void PostNavigation(MapNavigationFeature[]? features,bool partial,int epoch);
}
