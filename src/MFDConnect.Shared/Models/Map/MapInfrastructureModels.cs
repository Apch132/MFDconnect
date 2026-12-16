using System.Collections.Immutable;

namespace MFDConnect.Shared.Models.Map;

/// <summary>Official 011.1 theme kinds (catalogue ids in <see cref="MapThemeIds"/>).</summary>
public enum MapThemeKind
{
    Light = 0,
    Dark = 1,
    Aviation = 2,
    /// <summary>Dark Tactical — product default.</summary>
    Tactical = 3,
    Satellite = 4,
}

/// <summary>Stable theme identifiers for the MAP presentation.</summary>
public static class MapThemeIds
{
    public const string Light = "light";
    public const string Dark = "dark";
    public const string Aviation = "aviation";
    public const string Tactical = "dark-tactical";
    public const string Satellite = "satellite";
}

/// <summary>Stable tile / basemap provider identifiers.</summary>
public static class MapTileProviderIds
{
    /// <summary>GeoLibre / OpenFreeMap vector basemap (016.6.1A — replaces OSM raster).</summary>
    public const string GeoLibre = "geolibre";

    /// <summary>Historical OSM id — retained only for test/compat aliases; not the active basemap.</summary>
    public const string OpenStreetMap = "osm";
}

/// <summary>OpenFreeMap style URLs (GeoLibre-compatible).</summary>
public static class MapGeoLibreStyleUrls
{
    public const string Liberty = "https://tiles.openfreemap.org/styles/liberty";
    public const string Dark = "https://tiles.openfreemap.org/styles/dark";
    public const string Positron = "https://tiles.openfreemap.org/styles/positron";
    public const string Planet = "https://tiles.openfreemap.org/planet";
}

/// <summary>Stable overlay identifiers (011.0 / 011.1).</summary>
public static class MapOverlayIds
{
    public const string Ownship = "overlay.ownship";
    public const string Trail = "overlay.trail";
    public const string FlightPlan = "overlay.flightplan";
    public const string Waypoint = "overlay.waypoint";
    public const string Traffic = "overlay.traffic";
    public const string Weather = "overlay.weather";
    public const string Airspace = "overlay.airspace";
    public const string Navigation = "overlay.navigation";
    public const string Airport = "overlay.airport";
    public const string Hsi = "overlay.hsi";
    public const string FuelRange = "overlay.fuelrange";
    public const string User = "overlay.user";
}

/// <summary>
/// Neutral raster paint adjustments applied by the host without rebuilding MapLibre.
/// Values map to MapLibre raster-* paint properties (and optional symbology colors).
/// </summary>
public sealed record MapThemeRasterAdjustments(
    double BrightnessMin,
    double BrightnessMax,
    double Saturation,
    double Contrast,
    double Opacity,
    string TrailLineColor,
    string OwnshipFillColor,
    string OwnshipBorderColor);

/// <summary>Theme catalogue entry — independent of tile provider.</summary>
public sealed record MapThemeDefinition(
    string ThemeId,
    string Name,
    MapThemeKind Kind,
    bool IsAvailable,
    string StatusLabel,
    MapThemeRasterAdjustments Raster,
    bool IsPlaceholder = false,
    string StyleUrl = MapGeoLibreStyleUrls.Dark);

/// <summary>Tile provider catalogue entry — independent of overlays and themes.</summary>
public sealed record MapTileProviderDefinition(
    string ProviderId,
    string Name,
    string TileUrlTemplate,
    int TileSize,
    int MaxZoom,
    string Attribution,
    bool IsAvailable,
    string StatusLabel,
    string? StyleUrl = null);

/// <summary>Basemap slice of a runtime frame (theme + provider revisions for incremental bridge).</summary>
public sealed record MapBasemapState(
    string ThemeId,
    string ThemeName,
    MapThemeKind ThemeKind,
    MapThemeRasterAdjustments ThemeRaster,
    bool ThemeIsPlaceholder,
    string ProviderId,
    string ProviderName,
    string TileUrlTemplate,
    int TileSize,
    int MaxZoom,
    string Attribution,
    long ThemeRevision,
    long ProviderRevision,
    long Revision,
    string StyleUrl = MapGeoLibreStyleUrls.Dark);

/// <summary>
/// Overlay registration / control-plane state owned by the overlay manager
/// (implemented vs stub · enable · visibility · order · priority).
/// Live honesty (UNAVAILABLE / STALE / DEGRADED / NOT_IMPLEMENTED) lives on
/// <see cref="MapOverlayDescriptor"/> from Compose — not on this registration snapshot.
/// Providers produce descriptors; they never touch MapLibre.
/// </summary>
public sealed record MapOverlayRegistration(
    string OverlayId,
    string Name,
    MapOverlayKind Kind,
    int RenderOrder,
    int Priority,
    bool IsEnabled,
    bool IsVisible,
    bool IsAvailable,
    MapOverlayStatus Status,
    long Revision,
    DateTimeOffset UpdatedAtUtc,
    string? CapabilityLabel = null);

/// <summary>Neutral overlay render payload — host applies geometry; overlays never call MapLibre.</summary>
public sealed record MapOverlayRenderPayload(
    string OverlayId,
    long Revision,
    bool IsVisible,
    string PayloadKind,
    ImmutableArray<MapOverlayGeoFeature> Features);

/// <summary>Neutral GeoJSON-like feature for future overlay geometry.</summary>
public sealed record MapOverlayGeoFeature(
    string FeatureId,
    string GeometryType,
    ImmutableArray<ImmutableArray<double>> Coordinates,
    ImmutableDictionary<string, string>? Properties = null);

/// <summary>Batch of overlay render payloads for the bridge (revision-gated).</summary>
public sealed record MapOverlayRenderBatch(
    ImmutableArray<MapOverlayRenderPayload> Payloads,
    long Revision);
