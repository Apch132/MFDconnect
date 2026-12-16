using System.Collections.Immutable;

namespace MFDConnect.Shared.Models.Map;

/// <summary>
/// Prepared weather layer kinds (011.4). Infrastructure only — providers plug in later.
/// OpenWeather / METAR / radar / sim native remain out of scope for this step.
/// </summary>
public enum MapWeatherLayerKind
{
    /// <summary>Generic ingest feature (tests / future providers).</summary>
    Generic = 0,

    /// <summary>Prepared — precipitation radar (not implemented).</summary>
    PrecipitationRadar = 1,

    /// <summary>Prepared — cloud cover (not implemented).</summary>
    CloudCover = 2,

    /// <summary>Prepared — storm cells (not implemented).</summary>
    StormCells = 3,

    /// <summary>Prepared — wind field (not implemented).</summary>
    Wind = 4,

    /// <summary>Prepared — OpenWeather provider (not implemented).</summary>
    OpenWeather = 5,

    /// <summary>Prepared — METAR stations (not implemented).</summary>
    Metar = 6,

    /// <summary>Prepared — native simulator weather (not implemented).</summary>
    SimulatorNative = 7,
}

/// <summary>Per-feature freshness for weather overlay (011.4).</summary>
public enum MapWeatherFeatureFreshness
{
    Current = 0,
    Stale = 1,
}

/// <summary>
/// Ingest weather feature — never invent geometry; optional properties only when known.
/// Coordinates are lon/lat rings or points matching <see cref="MapOverlayGeoFeature"/> conventions.
/// </summary>
public sealed record MapWeatherFeature(
    string FeatureId,
    MapWeatherLayerKind LayerKind,
    string GeometryType,
    ImmutableArray<ImmutableArray<double>> Coordinates,
    ImmutableDictionary<string, string>? Properties = null,
    DateTimeOffset? ObservedAtUtc = null);

/// <summary>Resolved weather feature with freshness (011.4).</summary>
public sealed record MapWeatherFeatureState(
    string FeatureId,
    MapWeatherLayerKind LayerKind,
    string GeometryType,
    ImmutableArray<ImmutableArray<double>> Coordinates,
    ImmutableDictionary<string, string> Properties,
    MapWeatherFeatureFreshness Freshness,
    DateTimeOffset ObservedAtUtc);

/// <summary>Session weather overlay state (011.4).</summary>
public sealed record MapWeatherState(
    ImmutableArray<MapWeatherFeatureState> Features,
    bool IsAvailable,
    string StatusLabel,
    long Revision,
    MapOverlayStatus Status);

/// <summary>Stale / expire thresholds for weather features.</summary>
public sealed class MapWeatherOptions
{
    /// <summary>After this age, a feature is reported STALE (overlay Degraded).</summary>
    public TimeSpan SoftStaleAfter { get; init; } = TimeSpan.FromSeconds(30);

    /// <summary>After this age, a feature is removed (expired).</summary>
    public TimeSpan ExpireAfter { get; init; } = TimeSpan.FromMinutes(5);
}
