using MFDConnect.Shared.Models.Map;

namespace MFDConnect.Shared.Contracts;

/// <summary>
/// Session airspace source for MAP overlay (011.5).
/// Prepared without a real provider — starts NOT_IMPLEMENTED; ingest-only when data is pushed.
/// Never talks to MapLibre, network, or SimConnect directly.
/// </summary>
public interface IMapAirspaceSource
{
    MapAirspaceState Airspaces { get; }

    long Revision { get; }

    MapAirspaceOptions Options { get; }

    event EventHandler? Changed;

    /// <summary>Full snapshot replace. Empty → UNAVAILABLE.</summary>
    void SetAirspaces(
        IReadOnlyList<MapAirspaceFeature> features,
        DateTimeOffset? nowUtc = null,
        string? statusLabel = null);

    /// <summary>Incremental upsert by <see cref="MapAirspaceFeature.FeatureId"/>.</summary>
    void UpsertFeatures(
        IReadOnlyList<MapAirspaceFeature> features,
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

    /// <summary>Honesty path when no airspace backend is wired — NOT_IMPLEMENTED.</summary>
    void MarkNotImplemented(string? statusLabel = null);

    void Clear();
}
