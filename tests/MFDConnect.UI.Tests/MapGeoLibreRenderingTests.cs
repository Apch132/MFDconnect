using Microsoft.Extensions.DependencyInjection;
using MFDConnect.Core.DependencyInjection;
using MFDConnect.Core.Map;
using MFDConnect.Shared;
using MFDConnect.Shared.Contracts;
using MFDConnect.Shared.Models.Map;
using MFDConnect.Shared.Models.Mfd;
using MFDConnect.UI.DependencyInjection;
using MFDConnect.UI.Navigation;
using MFDConnect.UI.ViewModels.Mfd;

namespace MFDConnect.UI.Tests;

/// <summary>
/// 016.6.1A — GeoLibre basemap replaces OSM · terrain/buildings/pitch/ownship/traffic cartouche.
/// </summary>
public sealed class MapGeoLibreRenderingTests
{
    [Fact]
    public void ProductInfo_Is_0_16_7_6()
    {
        Assert.Equal("1.0.0", ProductInfo.Version);
    }

    [Fact]
    public void MapJs_UsesGeoLibreOpenFreeMap_NotOsmRasterBasemap()
    {
        var js = ReadMapJs();
        Assert.Contains("tiles.openfreemap.org/styles/", js, StringComparison.Ordinal);
        Assert.Contains("GEOLIBRE_STYLE_URLS", js, StringComparison.Ordinal);
        Assert.Contains("currentProviderId = \"geolibre\"", js, StringComparison.Ordinal);
        Assert.Contains("new maplibregl.Map(", js, StringComparison.Ordinal);
        Assert.DoesNotContain("tile.openstreetmap.org", js, StringComparison.Ordinal);
        Assert.DoesNotContain("from \"react\"", js, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("vite", js, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void MapJs_RegistersTerrainHillshadeAndBuildings3d()
    {
        var js = ReadMapJs();
        Assert.Contains("raster-dem", js, StringComparison.Ordinal);
        Assert.Contains("terrarium", js, StringComparison.Ordinal);
        Assert.Contains("setTerrain", js, StringComparison.Ordinal);
        Assert.Contains("mfd-hillshade", js, StringComparison.Ordinal);
        Assert.Contains("building-3d", js, StringComparison.Ordinal);
        Assert.Contains("fill-extrusion", js, StringComparison.Ordinal);
        Assert.Contains("render_height", js, StringComparison.Ordinal);
        Assert.Contains("setLayerZoomRange(\"building\"", js, StringComparison.Ordinal);
    }

    [Fact]
    public void MapJs_RestoresCustomLayersAfterStyleLoad()
    {
        var js = ReadMapJs();
        Assert.Contains("map.setStyle(", js, StringComparison.Ordinal);
        Assert.Contains("style.load", js, StringComparison.Ordinal);
        Assert.Contains("setupLayersAfterStyle", js, StringComparison.Ordinal);
        Assert.Contains("reinjectCachedData", js, StringComparison.Ordinal);
    }

    [Fact]
    public void MapJs_SupportsTiltAndAltitudeProjection()
    {
        var js = ReadMapJs();
        Assert.Contains("applyTilt", js, StringComparison.Ordinal);
        Assert.Contains("PITCH_MAX = 60", js, StringComparison.Ordinal);
        Assert.Contains("altitudeOffsetYPx", js, StringComparison.Ordinal);
        Assert.Contains("elevatedLngLat", js, StringComparison.Ordinal);
        Assert.Contains("type === \"tilt\"", js, StringComparison.Ordinal);
    }

    [Fact]
    public void MapJs_OwnshipIsSilhouetteNotPointMarker()
    {
        var js = ReadMapJs();
        Assert.Contains("mfd-ownship-airplane", js, StringComparison.Ordinal);
        Assert.Contains("mfd-ownship-helicopter", js, StringComparison.Ordinal);
        Assert.Contains("silhouette", js, StringComparison.Ordinal);
        Assert.DoesNotContain("borderRadius = \"50%\"", js, StringComparison.Ordinal);
        Assert.DoesNotContain("new maplibregl.Marker", js, StringComparison.Ordinal);
    }

    [Fact]
    public void MapJs_TrafficCartoucheSupportsGamertagTypeAltitudeSpeed()
    {
        var js = ReadMapJs();
        Assert.Contains("buildTrafficLabel", js, StringComparison.Ordinal);
        Assert.Contains("gamertag", js, StringComparison.Ordinal);
        Assert.Contains("aircraftType", js, StringComparison.Ordinal);
        Assert.Contains("GS ", js, StringComparison.Ordinal);
        Assert.DoesNotContain("adsb", js, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void MapHtml_RemainsMapLibreWebViewHost()
    {
        var html = File.ReadAllText(Path.Combine(GetSourceMapAssetsDirectory(), "map.html"));
        Assert.Contains("maplibre-gl", html, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("background: #000000", html, StringComparison.Ordinal);
        Assert.DoesNotContain("react", html, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void GeoLibreProvider_IsDefault_AndOsmIsUnavailable()
    {
        var catalog = new MapTileProviderCatalog();
        Assert.Equal(MapTileProviderIds.GeoLibre, catalog.Active.ProviderId);
        Assert.Contains("openfreemap.org", catalog.Active.TileUrlTemplate, StringComparison.OrdinalIgnoreCase);
        Assert.False(new OsmTileProvider().Definition.IsAvailable);
        Assert.True(new GeoLibreTileProvider().Definition.IsAvailable);
    }

    [Fact]
    public void Themes_MapToGeoLibreStyleUrls()
    {
        var themes = new MapThemeManager();
        Assert.Equal(MapGeoLibreStyleUrls.Positron, themes.Themes.First(t => t.ThemeId == MapThemeIds.Light).StyleUrl);
        Assert.Equal(MapGeoLibreStyleUrls.Dark, themes.Themes.First(t => t.ThemeId == MapThemeIds.Dark).StyleUrl);
        Assert.Equal(MapGeoLibreStyleUrls.Liberty, themes.Themes.First(t => t.ThemeId == MapThemeIds.Aviation).StyleUrl);
        Assert.Equal(MapGeoLibreStyleUrls.Dark, themes.Themes.First(t => t.ThemeId == MapThemeIds.Tactical).StyleUrl);
    }

    [Fact]
    public void Runtime_TryAdjustPitch_BoundsAndPreservesZoom()
    {
        using var provider = BuildProvider();
        var runtime = provider.GetRequiredService<IMapRuntimeCoordinator>();
        Assert.True(runtime.TryAdjustZoom(1));
        var zoom = runtime.CurrentFrame.Projection.Camera.Zoom;
        Assert.True(runtime.TryAdjustPitch(5));
        Assert.Equal(5, runtime.CurrentFrame.Projection.Camera.PitchDegrees);
        Assert.Equal(zoom, runtime.CurrentFrame.Projection.Camera.Zoom);
        Assert.True(runtime.TryAdjustPitch(100));
        Assert.Equal(60, runtime.CurrentFrame.Projection.Camera.PitchDegrees);
        Assert.True(runtime.TryAdjustPitch(-200));
        Assert.Equal(0, runtime.CurrentFrame.Projection.Camera.PitchDegrees);
    }

    [Fact]
    public void MapActions_ExposeTiltInViewContext_WithoutMovingMainBindings()
    {
        Assert.Equal("map.tilt.up", MapActionIds.TiltUp);
        Assert.Equal("map.tilt.down", MapActionIds.TiltDown);
        Assert.Equal("map.view", MapActionIds.Contexts.View);

        using var provider = BuildProvider();
        var navigation = new MfdNavigationService(provider.GetRequiredService<IMfdPageFactory>());
        using var vm = ActivatorUtilities.CreateInstance<MapPageViewModel>(provider, navigation);
        Assert.True(navigation.Navigate(MfdPageKey.Map));

        var main = vm.GetActions().Select(a => a.ActionId).ToArray();
        Assert.Contains(MapActionIds.Follow, main);
        Assert.Contains(MapActionIds.ZoomIn, main);
        Assert.DoesNotContain(MapActionIds.TiltUp, main);

        vm.ApplyAction(MapActionIds.OpenOverlays);
        vm.ApplyAction("map.overlays.next");
        var overlayPage2 = vm.GetActions();
        Assert.Contains(overlayPage2, a => a.ActionId == MapActionIds.OpenView && a.Index == 6);

        vm.ApplyAction(MapActionIds.OpenView);
        Assert.Equal(MapActionIds.Contexts.View, vm.OsbContext);
        var view = vm.GetActions().Select(a => a.ActionId).ToArray();
        Assert.Contains(MapActionIds.TiltUp, view);
        Assert.Contains(MapActionIds.TiltDown, view);
        Assert.Contains(MapActionIds.ContextBack, view);
    }

    [Fact]
    public void TrafficModel_SupportsCartoucheFields_WithoutInventingValues()
    {
        var contact = new MapTrafficContact(
            "c1",
            48.8,
            2.3,
            HeadingTrueDegrees: 90,
            AltitudeFeet: 12500,
            GroundSpeedKnots: 285,
            Callsign: null,
            Gamertag: "PilotOne",
            AircraftType: "A320");
        Assert.Equal("PilotOne", contact.Gamertag);
        Assert.Equal("A320", contact.AircraftType);
        Assert.Null(contact.Callsign);

        var source = new MapTrafficSource();
        source.SetTraffic((MapTrafficContact[])[contact], DateTimeOffset.UtcNow);
        var state = source.Traffic.Contacts.Single();
        Assert.Equal("PilotOne", state.Gamertag);
        Assert.Equal("A320", state.AircraftType);
        Assert.Equal(12500, state.AltitudeFeet);
        Assert.Equal(285, state.GroundSpeedKnots);
    }

    [Fact]
    public void ActionIds_DoNotDisplaceExistingMapMainCatalog()
    {
        Assert.Equal("map.follow", MapActionIds.Follow);
        Assert.Equal("map.free", MapActionIds.Free);
        Assert.Equal("map.recenter", MapActionIds.Recenter);
        Assert.Equal("map.zoom.in", MapActionIds.ZoomIn);
        Assert.Equal("map.zoom.out", MapActionIds.ZoomOut);
        Assert.Equal("map.trail.toggle", MapActionIds.TrailToggle);
        Assert.Equal("map.overlays.open", MapActionIds.OpenOverlays);
    }

    private static ServiceProvider BuildProvider()
    {
        var services = new ServiceCollection();
        services.AddMfdCore();
        services.AddMfdUi();
        return services.BuildServiceProvider();
    }

    private static string ReadMapJs() =>
        File.ReadAllText(Path.Combine(GetSourceMapAssetsDirectory(), "map.js"));

    private static string GetSourceMapAssetsDirectory() =>
        Path.Combine(FindRepoRoot(), "src", "MFDConnect.UI", "Assets", "Map");

    private static string FindRepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null)
        {
            if (File.Exists(Path.Combine(dir.FullName, "src", "MFDConnect.sln"))
                && Directory.Exists(Path.Combine(dir.FullName, "src")))
            {
                return dir.FullName;
            }

            dir = dir.Parent;
        }

        throw new InvalidOperationException("Repository root not found.");
    }
}
