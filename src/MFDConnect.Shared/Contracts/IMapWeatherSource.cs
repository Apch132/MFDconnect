using MFDConnect.Shared.Models.Map;

namespace MFDConnect.Shared.Contracts;

/// <summary>
/// Session weather source for MAP overlay (011.4).
/// Never talks to MapLibre, network, or SimConnect directly — ingest is pushed by higher layers / tests.
/// Provider backends (OpenWeather, METAR, radar, sim native) are prepared kinds only.
/// </summary>
public interface IMapWeatherSource
{
    MapWeatherState Weather { get; }

    long Revision { get; }

    MapWeatherOptions Options { get; }

    event EventHandler? Changed;

    /// <summary>Full snapshot replace. Empty → UNAVAILABLE.</summary>
    void SetWeather(
        IReadOnlyList<MapWeatherFeature> features,
        DateTimeOffset? nowUtc = null,
        string? statusLabel = null);

    /// <summary>Incremental upsert by <see cref="MapWeatherFeature.FeatureId"/>.</summary>
    void UpsertFeatures(
        IReadOnlyList<MapWeatherFeature> features,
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

    /// <summary>Honesty path when no weather backend is wired — NOT_IMPLEMENTED.</summary>
    void MarkNotImplemented(string? statusLabel = null);

    void Clear();
}
