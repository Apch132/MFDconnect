using System.Collections.Immutable;
using MFDConnect.Shared.Contracts;
using MFDConnect.Shared.Models.Map;

namespace MFDConnect.Core.Map;

/// <summary>GeoLibre / OpenFreeMap basemap provider (016.6.1A — replaces OSM raster).</summary>
public sealed class GeoLibreTileProvider : IMapTileProvider
{
    public const string DefaultStyleUrl = MapGeoLibreStyleUrls.Dark;
    public const string DefaultPlanetUrl = MapGeoLibreStyleUrls.Planet;

    public string ProviderId => MapTileProviderIds.GeoLibre;

    public MapTileProviderDefinition Definition { get; } = new(
        ProviderId: MapTileProviderIds.GeoLibre,
        Name: "GeoLibre",
        TileUrlTemplate: DefaultPlanetUrl,
        TileSize: 512,
        MaxZoom: 14,
        Attribution: "© OpenFreeMap © OpenMapTiles Data from OpenStreetMap",
        IsAvailable: true,
        StatusLabel: "AVAILABLE",
        StyleUrl: DefaultStyleUrl);
}

/// <summary>Historical OSM raster provider — no longer the active default basemap.</summary>
public sealed class OsmTileProvider : IMapTileProvider
{
    public const string DefaultTileUrl = "https://tile.openstreetmap.org/{z}/{x}/{y}.png";

    public string ProviderId => MapTileProviderIds.OpenStreetMap;

    public MapTileProviderDefinition Definition { get; } = new(
        ProviderId: MapTileProviderIds.OpenStreetMap,
        Name: "OpenStreetMap (legacy)",
        TileUrlTemplate: DefaultTileUrl,
        TileSize: 256,
        MaxZoom: 19,
        Attribution: "© OpenStreetMap",
        IsAvailable: false,
        StatusLabel: "REPLACED_BY_GEOLIBRE");
}

/// <summary>
/// Extensible tile provider catalogue (011.1 / 016.6.1A). Provider swap does not touch overlays.
/// Default: GeoLibre.
/// </summary>
public sealed class MapTileProviderCatalog : IMapTileProviderCatalog
{
    private readonly object _gate = new();
    private readonly ImmutableArray<MapTileProviderDefinition> _providers;
    private MapTileProviderDefinition _active;
    private long _revision = 1;

    public MapTileProviderCatalog(IEnumerable<IMapTileProvider>? providers = null)
    {
        var list = (providers ?? [new GeoLibreTileProvider()])
            .Select(p => p.Definition)
            .ToImmutableArray();

        if (list.IsDefaultOrEmpty)
        {
            list = ImmutableArray.Create(new GeoLibreTileProvider().Definition);
        }

        _providers = list;
        _active = list.FirstOrDefault(p => p.ProviderId == MapTileProviderIds.GeoLibre)
                  ?? list.FirstOrDefault(p => p.IsAvailable)
                  ?? list[0];
    }

    public IReadOnlyList<MapTileProviderDefinition> Providers => _providers;

    public MapTileProviderDefinition Active
    {
        get
        {
            lock (_gate)
            {
                return _active;
            }
        }
    }

    public long Revision
    {
        get
        {
            lock (_gate)
            {
                return _revision;
            }
        }
    }

    public event EventHandler? Changed;

    public bool TrySetProvider(string providerId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(providerId);

        lock (_gate)
        {
            var match = _providers.FirstOrDefault(p =>
                string.Equals(p.ProviderId, providerId, StringComparison.OrdinalIgnoreCase));
            if (match is null || !match.IsAvailable)
            {
                return false;
            }

            if (string.Equals(_active.ProviderId, match.ProviderId, StringComparison.Ordinal))
            {
                return true;
            }

            _active = match;
            _revision++;
        }

        Changed?.Invoke(this, EventArgs.Empty);
        return true;
    }

    public bool TryGetProvider(string providerId, out MapTileProviderDefinition definition)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(providerId);
        var match = _providers.FirstOrDefault(p =>
            string.Equals(p.ProviderId, providerId, StringComparison.OrdinalIgnoreCase));
        if (match is null)
        {
            definition = null!;
            return false;
        }

        definition = match;
        return true;
    }
}
