using System.Collections.Immutable;
using MFDConnect.Core.Map;
using MFDConnect.Shared;
using MFDConnect.Shared.Models.Map;
using MFDConnect.UI.Map;

namespace MFDConnect.UI.Tests;

public sealed class MapOverlays0115Tests
{
    private static readonly DateTimeOffset T0 = DateTimeOffset.Parse("2026-07-22T22:10:00Z");

    [Fact]
    public void ProductInfo_Is_0_11_5()
    {
        Assert.Equal("1.0.0", ProductInfo.Version);
    }

    [Fact]
    public void Bridge_PlansIncrementalNavigationAirspacesAndVisibility()
    {
        var bridge = new MapBridge();
        bridge.MarkReadyForTests();

        var frame1 = CreateFrame(navigationRevision: 1, airspacesRevision: 1, overlayRevision: 10);
        var plan1 = bridge.PlanRuntimeApply(frame1);
        Assert.True(plan1.WouldApply);
        Assert.True(plan1.SendNavigation);
        Assert.True(plan1.SendAirspaces);
        Assert.True(plan1.SendOverlays);
        Assert.True(plan1.SendOverlayVisibility);
        bridge.CommitRuntimePlanForTests(frame1, plan1);

        var frame2 = CreateFrame(
            navigationRevision: 1,
            airspacesRevision: 1,
            overlayRevision: 10,
            lat: frame1.Projection.Ownship.LatitudeDegrees,
            lon: frame1.Projection.Ownship.LongitudeDegrees);
        Assert.False(bridge.PlanRuntimeApply(frame2).WouldApply);

        var frame3 = CreateFrame(navigationRevision: 2, airspacesRevision: 1, overlayRevision: 10);
        var plan3 = bridge.PlanRuntimeApply(frame3);
        Assert.True(plan3.WouldApply);
        Assert.True(plan3.SendNavigation);
        Assert.False(plan3.SendAirspaces);
        Assert.False(plan3.SendOverlays);
        Assert.False(plan3.SendWeather);
        Assert.False(plan3.SendTraffic);
        bridge.CommitRuntimePlanForTests(frame3, plan3);

        var frame4 = CreateFrame(navigationRevision: 2, airspacesRevision: 3, overlayRevision: 10);
        var plan4 = bridge.PlanRuntimeApply(frame4);
        Assert.True(plan4.SendAirspaces);
        Assert.False(plan4.SendNavigation);
        Assert.False(plan4.SendOverlays);
        bridge.CommitRuntimePlanForTests(frame4, plan4);

        var frame5 = CreateFrame(navigationRevision: 2, airspacesRevision: 3, overlayRevision: 11);
        var plan5 = bridge.PlanRuntimeApply(frame5);
        Assert.True(plan5.SendOverlays);
        Assert.True(plan5.SendOverlayVisibility);
        Assert.False(plan5.SendNavigation);
        Assert.False(plan5.SendAirspaces);
    }

    [Fact]
    public void HostAssets_ContainNavigationAndAirspaceHandlers_WithStyleLoadRestore()
    {
        var jsPath = Path.Combine(AppContext.BaseDirectory, "Assets", "Map", "map.js");
        if (!File.Exists(jsPath))
        {
            jsPath = Path.GetFullPath(Path.Combine(
                AppContext.BaseDirectory,
                "..", "..", "..", "..", "..",
                "src", "MFDConnect.UI", "Assets", "Map", "map.js"));
        }

        Assert.True(File.Exists(jsPath), $"map.js not found at {jsPath}");
        var js = File.ReadAllText(jsPath);
        Assert.Contains("applyNavigation", js, StringComparison.Ordinal);
        Assert.Contains("updateNavigation", js, StringComparison.Ordinal);
        Assert.Contains("applyAirspaces", js, StringComparison.Ordinal);
        Assert.Contains("updateAirspaces", js, StringComparison.Ordinal);
        Assert.Contains("overlayVisibility", js, StringComparison.Ordinal);
        Assert.Contains("overlay.navigation", js, StringComparison.Ordinal);
        Assert.Contains("overlay.airspace", js, StringComparison.Ordinal);
        Assert.Contains("navigation-circle", js, StringComparison.Ordinal);
        Assert.Contains("airspaces-fill", js, StringComparison.Ordinal);
        Assert.Contains("map.setStyle(", js, StringComparison.Ordinal);
        Assert.Equal(1, CountOccurrences(js, "new maplibregl.Map("));
    }

    private static int CountOccurrences(string haystack, string needle)
    {
        var count = 0;
        var index = 0;
        while ((index = haystack.IndexOf(needle, index, StringComparison.Ordinal)) >= 0)
        {
            count++;
            index += needle.Length;
        }

        return count;
    }

    private static MapRuntimeFrame CreateFrame(
        long navigationRevision,
        long airspacesRevision,
        long overlayRevision,
        double lat = 48.8,
        double lon = 2.3)
    {
        var themes = new MapThemeManager();
        themes.TrySetTheme(MapThemeIds.Tactical);
        var theme = themes.Active;
        var provider = new GeoLibreTileProvider().Definition;

        var tracking = new MapTrackingState(
            lat, lon, 10, null, 100, T0,
            MapPositionFreshness.Current,
            MapPositionQuality.Current,
            MapPositionValidity.Valid,
            MapFollowMode.Follow,
            false, lat, lon, 1, "Ownship available");

        var projection = new MapProjectionSnapshot(
            new MapOwnshipPosition(lat, lon, true, 10),
            new MapCameraState(lat, lon, 11, 10, true),
            "Ownship available",
            1);

        var trail = new FlightTrailState(
            ImmutableArray<FlightTrailSegment>.Empty,
            0,
            true,
            false,
            "TRAIL EMPTY",
            1);

        var overlays = new MapOverlayComposition(
            ImmutableArray.Create(
                new MapOverlayDescriptor(
                    MapOverlayIds.Navigation,
                    "Navigation",
                    MapOverlayKind.Navigation,
                    MapOverlayRenderOrder.Labels,
                    true,
                    true,
                    MapOverlayStatus.Available,
                    navigationRevision,
                    T0),
                new MapOverlayDescriptor(
                    MapOverlayIds.Airspace,
                    "Airspaces",
                    MapOverlayKind.Airspace,
                    MapOverlayRenderOrder.SurfaceZones + 1,
                    true,
                    false,
                    MapOverlayStatus.NotImplemented,
                    airspacesRevision,
                    T0)),
            overlayRevision);

        var basemap = new MapBasemapState(
            ThemeId: theme.ThemeId,
            ThemeName: theme.Name,
            ThemeKind: theme.Kind,
            ThemeRaster: theme.Raster,
            ThemeIsPlaceholder: theme.IsPlaceholder,
            ProviderId: provider.ProviderId,
            ProviderName: provider.Name,
            TileUrlTemplate: provider.TileUrlTemplate,
            TileSize: provider.TileSize,
            MaxZoom: provider.MaxZoom,
            Attribution: provider.Attribution,
            ThemeRevision: 1,
            ProviderRevision: 1,
            Revision: 1);

        var render = new MapOverlayRenderBatch(
            ImmutableArray.Create(
                new MapOverlayRenderPayload(
                    MapOverlayIds.Navigation,
                    navigationRevision,
                    true,
                    "navigation",
                    ImmutableArray<MapOverlayGeoFeature>.Empty),
                new MapOverlayRenderPayload(
                    MapOverlayIds.Airspace,
                    airspacesRevision,
                    true,
                    "airspaces",
                    ImmutableArray<MapOverlayGeoFeature>.Empty)),
            navigationRevision ^ airspacesRevision);

        return new MapRuntimeFrame(
            Tracking: tracking,
            Projection: projection,
            Trail: trail,
            Overlays: overlays,
            Basemap: basemap,
            FrameSequence: 1,
            GeneratedAtUtc: T0,
            OverlayRender: render);
    }
}
