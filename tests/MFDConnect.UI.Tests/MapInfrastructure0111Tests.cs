using System.Collections.Immutable;
using MFDConnect.Core.Map;
using MFDConnect.Shared;
using MFDConnect.Shared.Models.Map;
using MFDConnect.UI.Map;

namespace MFDConnect.UI.Tests;

public sealed class MapInfrastructure0111Tests
{
    private static readonly DateTimeOffset T0 = DateTimeOffset.Parse("2026-07-22T18:00:00Z");

    [Fact]
    public void ProductInfo_Is_0_11_1()
    {
        Assert.Equal("2.0.0", ProductInfo.Version);
    }

    [Fact]
    public void Bridge_PlansIncrementalThemeProviderOverlayUpdates()
    {
        var bridge = new MapBridge();
        bridge.MarkReadyForTests();

        var frame1 = CreateFrame(themeRevision: 1, providerRevision: 1, trailRevision: 1, overlayRevision: 10);
        var plan1 = bridge.PlanRuntimeApply(frame1);
        Assert.True(plan1.WouldApply);
        Assert.True(plan1.SendTheme);
        Assert.True(plan1.SendProvider);
        Assert.True(plan1.SendTrail);
        Assert.True(plan1.SendOverlays);
        bridge.CommitRuntimePlanForTests(frame1, plan1);

        var frame2 = CreateFrame(
            themeRevision: 1,
            providerRevision: 1,
            trailRevision: 1,
            overlayRevision: 10,
            lat: frame1.Projection.Ownship.LatitudeDegrees,
            lon: frame1.Projection.Ownship.LongitudeDegrees);
        var plan2 = bridge.PlanRuntimeApply(frame2);
        Assert.False(plan2.WouldApply);

        var frame3 = CreateFrame(themeRevision: 2, providerRevision: 1, trailRevision: 1, overlayRevision: 10);
        var plan3 = bridge.PlanRuntimeApply(frame3);
        Assert.True(plan3.WouldApply);
        Assert.True(plan3.SendTheme);
        Assert.False(plan3.SendProvider);
        Assert.False(plan3.SendTrail);
        Assert.False(plan3.SendOverlays);
        bridge.CommitRuntimePlanForTests(frame3, plan3);

        var frame4 = CreateFrame(themeRevision: 2, providerRevision: 3, trailRevision: 1, overlayRevision: 10);
        var plan4 = bridge.PlanRuntimeApply(frame4);
        Assert.True(plan4.SendProvider);
        Assert.False(plan4.SendTheme);
        bridge.CommitRuntimePlanForTests(frame4, plan4);

        var frame5 = CreateFrame(themeRevision: 2, providerRevision: 3, trailRevision: 1, overlayRevision: 11);
        var plan5 = bridge.PlanRuntimeApply(frame5);
        Assert.True(plan5.SendOverlays);
        Assert.False(plan5.SendTheme);
        Assert.False(plan5.SendProvider);
    }

    [Fact]
    public void Bridge_ReadyResetsRevisionGates()
    {
        var bridge = new MapBridge();
        bridge.MarkReadyForTests();
        var frame = CreateFrame(themeRevision: 5, providerRevision: 5, trailRevision: 5, overlayRevision: 5);
        var plan = bridge.PlanRuntimeApply(frame);
        bridge.CommitRuntimePlanForTests(frame, plan);

        // Simulate WebView ready again by resetting through Reload path state.
        bridge.MarkReadyForTests();
        // Revisions remain until ready message; Commit keeps them — verify plan still gated.
        var same = bridge.PlanRuntimeApply(frame);
        Assert.False(same.WouldApply);
    }

    [Fact]
    public void HostAssets_ContainThemeAndProviderHandlers_WithStyleLoadRestore()
    {
        var jsPath = Path.Combine(AppContext.BaseDirectory, "Assets", "Map", "map.js");
        if (!File.Exists(jsPath))
        {
            // Fallback to source tree when content was not copied into test output.
            jsPath = Path.GetFullPath(Path.Combine(
                AppContext.BaseDirectory,
                "..", "..", "..", "..", "..",
                "src", "MFDConnect.UI", "Assets", "Map", "map.js"));
        }

        Assert.True(File.Exists(jsPath), $"map.js not found at {jsPath}");
        var js = File.ReadAllText(jsPath);
        Assert.Contains("applyTheme", js, StringComparison.Ordinal);
        Assert.Contains("applyProvider", js, StringComparison.Ordinal);
        Assert.Contains("map.setStyle(", js, StringComparison.Ordinal);
        Assert.Contains("setupLayersAfterStyle", js, StringComparison.Ordinal);
        Assert.Contains("tiles.openfreemap.org", js, StringComparison.Ordinal);
        // Ensure only one Map construction (engine not rebuilt on theme/provider).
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
        long themeRevision,
        long providerRevision,
        long trailRevision,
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
            trailRevision);

        var overlays = new MapOverlayComposition(
            ImmutableArray.Create(
                new MapOverlayDescriptor(
                    MapOverlayIds.Ownship,
                    "Ownship",
                    MapOverlayKind.Ownship,
                    MapOverlayRenderOrder.Ownship,
                    true,
                    true,
                    MapOverlayStatus.Available,
                    1,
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
            ThemeRevision: themeRevision,
            ProviderRevision: providerRevision,
            Revision: themeRevision ^ providerRevision);

        return new MapRuntimeFrame(
            Tracking: tracking,
            Projection: projection,
            Trail: trail,
            Overlays: overlays,
            Basemap: basemap,
            FrameSequence: 1,
            GeneratedAtUtc: T0);
    }
}
