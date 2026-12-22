using System.Collections.Immutable;
using MFDConnect.Core.DependencyInjection;
using MFDConnect.Core.Map;
using MFDConnect.Shared;
using MFDConnect.Shared.Contracts;
using MFDConnect.Shared.Models.Map;
using Microsoft.Extensions.DependencyInjection;

namespace MFDConnect.Core.Tests;

public sealed class MapInfrastructure0111Tests
{
    private static readonly DateTimeOffset T0 = DateTimeOffset.Parse("2026-07-22T18:00:00Z");

    [Fact]
    public void ProductInfo_Is_0_11_1()
    {
        Assert.Equal("2.0.0", ProductInfo.Version);
    }

    [Fact]
    public void Di_Registers_Theme_Provider_OverlayManager_AsSingletons()
    {
        var services = new ServiceCollection();
        services.AddMfdCore();
        using var provider = services.BuildServiceProvider();

        Assert.Same(
            provider.GetRequiredService<IMapThemeManager>(),
            provider.GetRequiredService<IMapThemeManager>());
        Assert.Same(
            provider.GetRequiredService<IMapTileProviderCatalog>(),
            provider.GetRequiredService<IMapTileProviderCatalog>());
        Assert.Same(
            provider.GetRequiredService<IMapOverlayManager>(),
            provider.GetRequiredService<IMapOverlayManager>());
        Assert.IsType<MapThemeManager>(provider.GetRequiredService<IMapThemeManager>());
        Assert.IsType<MapTileProviderCatalog>(provider.GetRequiredService<IMapTileProviderCatalog>());
        Assert.IsType<MapOverlayManager>(provider.GetRequiredService<IMapOverlayManager>());
        Assert.Equal(MapThemeIds.Tactical, provider.GetRequiredService<IMapThemeManager>().Active.ThemeId);
        Assert.Equal(MapTileProviderIds.GeoLibre, provider.GetRequiredService<IMapTileProviderCatalog>().Active.ProviderId);
    }

    [Fact]
    public void ThemeManager_ChangesTheme_WithoutTouchingProvider()
    {
        var themes = new MapThemeManager();
        var tiles = new MapTileProviderCatalog();
        var providerRevision = tiles.Revision;

        Assert.Equal(MapThemeKind.Tactical, themes.Active.Kind);
        Assert.True(themes.TrySetTheme(MapThemeKind.Light));
        Assert.Equal(MapThemeIds.Light, themes.Active.ThemeId);
        Assert.True(themes.TrySetTheme("dark"));
        Assert.Equal(MapThemeKind.Dark, themes.Active.Kind);
        Assert.True(themes.TrySetTheme(MapThemeKind.Aviation));
        Assert.Equal(MapThemeIds.Aviation, themes.Active.ThemeId);
        Assert.True(themes.TrySetTheme(MapThemeIds.Tactical));
        Assert.True(themes.TrySetTheme(MapThemeKind.Satellite));
        Assert.Equal(MapThemeIds.Satellite, themes.Active.ThemeId);
        Assert.True(themes.TrySetTheme(MapThemeKind.Tactical));
        Assert.Equal(5, themes.Themes.Count);
        Assert.All(themes.Themes, t => Assert.True(t.IsAvailable));
        Assert.Equal(providerRevision, tiles.Revision);
        Assert.Equal(MapTileProviderIds.GeoLibre, tiles.Active.ProviderId);
    }

    [Fact]
    public void ThemeManager_RejectsUnknownTheme()
    {
        var themes = new MapThemeManager();
        var revision = themes.Revision;
        Assert.False(themes.TrySetTheme("unknown-theme"));
        Assert.Equal(revision, themes.Revision);
        Assert.Equal(MapThemeIds.Tactical, themes.Active.ThemeId);
    }

    [Fact]
    public void TileProviderCatalog_DefaultsToGeoLibre_AndRejectsUnknown()
    {
        var catalog = new MapTileProviderCatalog();
        Assert.Equal(MapTileProviderIds.GeoLibre, catalog.Active.ProviderId);
        Assert.Contains("openfreemap.org", catalog.Active.TileUrlTemplate, StringComparison.OrdinalIgnoreCase);
        var revision = catalog.Revision;
        Assert.True(catalog.TrySetProvider("geolibre"));
        Assert.Equal(revision, catalog.Revision);
        Assert.False(catalog.TrySetProvider("bing"));
        Assert.Equal(revision, catalog.Revision);
        Assert.False(catalog.TrySetProvider(MapTileProviderIds.OpenStreetMap));
    }

    [Fact]
    public void TileProviderCatalog_CanRegisterAlternateProvider()
    {
        var alternate = new AlternateTileProvider();
        var catalog = new MapTileProviderCatalog([new GeoLibreTileProvider(), alternate]);
        Assert.True(catalog.TrySetProvider(alternate.ProviderId));
        Assert.Equal(alternate.ProviderId, catalog.Active.ProviderId);
        Assert.Equal(alternate.Definition.TileUrlTemplate, catalog.Active.TileUrlTemplate);
        Assert.True(catalog.TrySetProvider(MapTileProviderIds.GeoLibre));
        Assert.Equal(MapTileProviderIds.GeoLibre, catalog.Active.ProviderId);
    }

    [Fact]
    public void OverlayManager_ActivationVisibilityOrderPriority_AreDeterministic()
    {
        var manager = new MapOverlayManager();
        var tracking = ValidTracking(48, 2, T0, 3);
        var trail = EmptyTrail(visible: true, revision: 2);

        var first = manager.Compose(tracking, trail, T0);
        Assert.Contains(first.Overlays, o => o.OverlayId == MapOverlayIds.Ownship);
        Assert.Contains(first.Overlays, o => o.OverlayId == MapOverlayIds.Trail);
        Assert.Contains(first.Overlays, o => o.Status == MapOverlayStatus.NotImplemented);

        var orders = first.Overlays.Select(o => o.RenderOrder).ToArray();
        Assert.Equal(orders.OrderBy(x => x).ToArray(), orders);

        Assert.True(manager.TrySetVisible(MapOverlayIds.Trail, false));
        Assert.True(manager.TrySetEnabled(MapOverlayIds.Ownship, false));
        Assert.True(manager.TrySetPriority(MapOverlayIds.Trail, 999));
        Assert.True(manager.TrySetRenderOrder(MapOverlayIds.Trail, MapOverlayRenderOrder.Ownship + 10));

        var second = manager.Compose(tracking, trail, T0);
        var trailOverlay = second.Overlays.Single(o => o.OverlayId == MapOverlayIds.Trail);
        var ownship = second.Overlays.Single(o => o.OverlayId == MapOverlayIds.Ownship);
        Assert.False(trailOverlay.IsVisible);
        Assert.False(ownship.IsEnabled);
        Assert.Equal(999, trailOverlay.Priority);
        Assert.True(trailOverlay.RenderOrder > ownship.RenderOrder);
        Assert.NotEqual(first.Revision, second.Revision);

        // Priority tie-break: higher priority first within same order band.
        Assert.True(manager.TrySetRenderOrder(MapOverlayIds.Trail, MapOverlayRenderOrder.Ownship));
        Assert.True(manager.TrySetPriority(MapOverlayIds.Trail, 200));
        Assert.True(manager.TrySetPriority(MapOverlayIds.Ownship, 100));
        Assert.True(manager.TrySetEnabled(MapOverlayIds.Ownship, true));
        var third = manager.Compose(tracking, trail, T0);
        var sameOrder = third.Overlays
            .Where(o => o.RenderOrder == MapOverlayRenderOrder.Ownship)
            .ToArray();
        Assert.True(sameOrder.Length >= 2);
        Assert.Equal(MapOverlayIds.Trail, sameOrder[0].OverlayId);
    }

    [Fact]
    public void OverlayManager_RejectsEnablingStubOverlays()
    {
        var manager = new MapOverlayManager();
        Assert.False(manager.TrySetEnabled(MapOverlayIds.Airport, true));
        Assert.False(manager.TrySetVisible(MapOverlayIds.Airport, true));
        Assert.True(manager.TrySetVisible(MapOverlayIds.Weather, true));
        Assert.True(manager.TrySetVisible(MapOverlayIds.Traffic, true));
        Assert.True(manager.TrySetVisible(MapOverlayIds.Airspace, true));
        Assert.True(manager.TrySetVisible(MapOverlayIds.Navigation, true));
        Assert.True(manager.TryGetRegistration(MapOverlayIds.Airport, out var airport));
        Assert.Equal(MapOverlayStatus.NotImplemented, airport.Status);
        Assert.True(manager.TryGetRegistration(MapOverlayIds.Weather, out var weather));
        Assert.NotEqual(MapOverlayStatus.NotImplemented, weather.Status);
        Assert.True(manager.TryGetRegistration(MapOverlayIds.Traffic, out var traffic));
        Assert.NotEqual(MapOverlayStatus.NotImplemented, traffic.Status);
        Assert.True(manager.TryGetRegistration(MapOverlayIds.Airspace, out var airspace));
        Assert.NotEqual(MapOverlayStatus.NotImplemented, airspace.Status);
        Assert.True(manager.TryGetRegistration(MapOverlayIds.Navigation, out var navigation));
        Assert.NotEqual(MapOverlayStatus.NotImplemented, navigation.Status);
    }

    [Fact]
    public void OverlayComposition_IsDeterministic_AcrossRuns()
    {
        var tracking = ValidTracking(48.1, 2.1, T0, 9);
        var trail = EmptyTrail(visible: true, revision: 4);
        var a = new MapOverlayManager().Compose(tracking, trail, T0);
        var b = new MapOverlayManager().Compose(tracking, trail, T0);
        Assert.Equal(a.Overlays.Select(o => o.OverlayId), b.Overlays.Select(o => o.OverlayId));
        Assert.Equal(a.Overlays.Select(o => o.RenderOrder), b.Overlays.Select(o => o.RenderOrder));
        Assert.Equal(a.Revision, b.Revision);
    }

    [Fact]
    public void Coordinator_ThemeAndProvider_UpdateBasemap_KeepTrail()
    {
        var tracker = new AircraftMapTracker();
        var trail = new FlightTrailRecorder();
        var composer = new MapOverlayComposer();
        var themes = new MapThemeManager();
        var tiles = new MapTileProviderCatalog([new GeoLibreTileProvider(), new AlternateTileProvider()]);
        var coordinator = new MapRuntimeCoordinator(
            tracker,
            trail,
            composer,
            new MapProjectionService(),
            themes,
            tiles,
            composer.Manager);

        tracker.Observe(null, T0); // ensure frame exists
        trail.TryObserve(ValidTracking(48, 2, T0, 1));
        coordinator.Refresh();
        var points = coordinator.CurrentFrame.Trail.PointCount;
        Assert.True(points >= 1);

        Assert.True(coordinator.TrySetTheme(MapThemeKind.Light));
        Assert.Equal(MapThemeIds.Light, coordinator.CurrentFrame.Basemap.ThemeId);
        Assert.Equal(points, coordinator.CurrentFrame.Trail.PointCount);

        Assert.True(coordinator.TrySetTileProvider(AlternateTileProvider.Id));
        Assert.Equal(AlternateTileProvider.Id, coordinator.CurrentFrame.Basemap.ProviderId);
        Assert.Equal(points, coordinator.CurrentFrame.Trail.PointCount);
        Assert.Contains("example.test", coordinator.CurrentFrame.Basemap.TileUrlTemplate, StringComparison.Ordinal);
    }

    [Fact]
    public void Coordinator_OverlayVisibility_SyncsTrail()
    {
        var tracker = new AircraftMapTracker();
        var trail = new FlightTrailRecorder();
        var composer = new MapOverlayComposer();
        var coordinator = new MapRuntimeCoordinator(
            tracker,
            trail,
            composer,
            new MapProjectionService(),
            overlayManager: composer.Manager);

        Assert.True(coordinator.TrailVisible);
        Assert.True(coordinator.TrySetOverlayVisible(MapOverlayIds.Trail, false));
        Assert.False(coordinator.TrailVisible);
        Assert.False(coordinator.CurrentFrame.Overlays.Overlays
            .Single(o => o.OverlayId == MapOverlayIds.Trail).IsVisible);
    }

    [Fact]
    public void Core_MapInfrastructure_HasNoForbiddenDependencies()
    {
        var assembly = typeof(MapThemeManager).Assembly;
        var refs = assembly.GetReferencedAssemblies().Select(a => a.Name ?? "");
        Assert.DoesNotContain(refs, r => r.Equals("Microsoft.Web.WebView2.Core", StringComparison.OrdinalIgnoreCase));
        Assert.DoesNotContain(refs, r => r.Contains("MapLibre", StringComparison.OrdinalIgnoreCase));
        Assert.DoesNotContain(refs, r => r.Equals("MFDConnect.SimConnect", StringComparison.OrdinalIgnoreCase));
        Assert.DoesNotContain(refs, r => r.Equals("MFDConnect.UI", StringComparison.OrdinalIgnoreCase));

        var shared = typeof(MapThemeIds).Assembly;
        var sharedRefs = shared.GetReferencedAssemblies().Select(a => a.Name ?? "");
        Assert.DoesNotContain(sharedRefs, r => r.Contains("MapLibre", StringComparison.OrdinalIgnoreCase));
        Assert.DoesNotContain(sharedRefs, r => r.Equals("Microsoft.Web.WebView2.Core", StringComparison.OrdinalIgnoreCase));
    }

    private static MapTrackingState ValidTracking(double lat, double lon, DateTimeOffset at, long seq) =>
        new(
            lat, lon, 0, null, 100, at,
            MapPositionFreshness.Current,
            MapPositionQuality.Current,
            MapPositionValidity.Valid,
            MapFollowMode.Follow,
            false, lat, lon, seq, "Ownship available");

    private static FlightTrailState EmptyTrail(bool visible, long revision) =>
        new(
            ImmutableArray<FlightTrailSegment>.Empty,
            0,
            IsVisible: visible,
            IsAvailable: false,
            visible ? "TRAIL EMPTY" : "TRAIL OFF",
            revision);

    private sealed class AlternateTileProvider : IMapTileProvider
    {
        public const string Id = "test-tiles";

        public string ProviderId => Id;

        public MapTileProviderDefinition Definition { get; } = new(
            ProviderId: Id,
            Name: "Test Tiles",
            TileUrlTemplate: "https://example.test/tiles/{z}/{x}/{y}.png",
            TileSize: 256,
            MaxZoom: 18,
            Attribution: "test",
            IsAvailable: true,
            StatusLabel: "AVAILABLE");
    }
}
