using System.Collections.Immutable;
using MFDConnect.Core.Map;
using MFDConnect.Shared;
using MFDConnect.Shared.Models.Map;
using MFDConnect.UI.Map;

namespace MFDConnect.UI.Tests;

public sealed class MapOverlays0112Tests
{
    private static readonly DateTimeOffset T0 = DateTimeOffset.Parse("2026-07-22T20:00:00Z");

    [Fact]
    public void ProductInfo_Is_0_11_2()
    {
        Assert.Equal("1.0.0", ProductInfo.Version);
    }

    [Fact]
    public void Bridge_PlansIncrementalFlightPlanWaypointsAndVisibility()
    {
        var bridge = new MapBridge();
        bridge.MarkReadyForTests();

        var frame1 = CreateFrame(flightPlanRevision: 1, waypointsRevision: 1, overlayRevision: 10);
        var plan1 = bridge.PlanRuntimeApply(frame1);
        Assert.True(plan1.WouldApply);
        Assert.True(plan1.SendFlightPlan);
        Assert.True(plan1.SendWaypoints);
        Assert.True(plan1.SendOverlays);
        Assert.True(plan1.SendOverlayVisibility);
        bridge.CommitRuntimePlanForTests(frame1, plan1);

        var frame2 = CreateFrame(
            flightPlanRevision: 1,
            waypointsRevision: 1,
            overlayRevision: 10,
            lat: frame1.Projection.Ownship.LatitudeDegrees,
            lon: frame1.Projection.Ownship.LongitudeDegrees);
        Assert.False(bridge.PlanRuntimeApply(frame2).WouldApply);

        var frame3 = CreateFrame(flightPlanRevision: 2, waypointsRevision: 1, overlayRevision: 10);
        var plan3 = bridge.PlanRuntimeApply(frame3);
        Assert.True(plan3.WouldApply);
        Assert.True(plan3.SendFlightPlan);
        Assert.False(plan3.SendWaypoints);
        Assert.False(plan3.SendOverlays);
        bridge.CommitRuntimePlanForTests(frame3, plan3);

        var frame4 = CreateFrame(flightPlanRevision: 2, waypointsRevision: 5, overlayRevision: 10);
        var plan4 = bridge.PlanRuntimeApply(frame4);
        Assert.True(plan4.SendWaypoints);
        Assert.False(plan4.SendFlightPlan);
        bridge.CommitRuntimePlanForTests(frame4, plan4);

        var frame5 = CreateFrame(flightPlanRevision: 2, waypointsRevision: 5, overlayRevision: 11);
        var plan5 = bridge.PlanRuntimeApply(frame5);
        Assert.True(plan5.SendOverlays);
        Assert.True(plan5.SendOverlayVisibility);
        Assert.False(plan5.SendFlightPlan);
        Assert.False(plan5.SendWaypoints);
    }

    [Fact]
    public void HostAssets_ContainFlightPlanWaypointHandlers_WithStyleLoadRestore()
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
        Assert.Contains("applyFlightPlan", js, StringComparison.Ordinal);
        Assert.Contains("applyWaypoints", js, StringComparison.Ordinal);
        Assert.Contains("applyOverlayVisibility", js, StringComparison.Ordinal);
        Assert.Contains("updateFlightPlan", js, StringComparison.Ordinal);
        Assert.Contains("updateWaypoints", js, StringComparison.Ordinal);
        Assert.Contains("overlayVisibility", js, StringComparison.Ordinal);
        Assert.Contains("flightplan-line", js, StringComparison.Ordinal);
        Assert.Contains("waypoints-circle", js, StringComparison.Ordinal);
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
        long flightPlanRevision,
        long waypointsRevision,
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
                    MapOverlayIds.FlightPlan,
                    "Flight plan",
                    MapOverlayKind.FlightPlan,
                    MapOverlayRenderOrder.Routes,
                    true,
                    true,
                    MapOverlayStatus.Available,
                    flightPlanRevision,
                    T0),
                new MapOverlayDescriptor(
                    MapOverlayIds.Waypoint,
                    "Waypoints",
                    MapOverlayKind.Waypoint,
                    MapOverlayRenderOrder.Routes + 1,
                    true,
                    true,
                    MapOverlayStatus.Available,
                    waypointsRevision,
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
                    MapOverlayIds.FlightPlan,
                    flightPlanRevision,
                    true,
                    "flightplan",
                    ImmutableArray<MapOverlayGeoFeature>.Empty),
                new MapOverlayRenderPayload(
                    MapOverlayIds.Waypoint,
                    waypointsRevision,
                    true,
                    "waypoints",
                    ImmutableArray<MapOverlayGeoFeature>.Empty)),
            flightPlanRevision ^ waypointsRevision);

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
