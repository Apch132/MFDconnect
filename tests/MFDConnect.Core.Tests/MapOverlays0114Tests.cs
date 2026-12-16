using System.Collections.Immutable;
using MFDConnect.Core.DependencyInjection;
using MFDConnect.Core.Map;
using MFDConnect.Shared;
using MFDConnect.Shared.Contracts;
using MFDConnect.Shared.Models.Map;
using Microsoft.Extensions.DependencyInjection;

namespace MFDConnect.Core.Tests;

public sealed class MapOverlays0114Tests
{
    private static readonly DateTimeOffset T0 = DateTimeOffset.Parse("2026-07-22T21:50:00Z");

    [Fact]
    public void ProductInfo_Is_0_11_4()
    {
        Assert.Equal("1.0.0", ProductInfo.Version);
    }

    [Fact]
    public void Di_Registers_WeatherSource_AndLiveOverlay_AsSingletons()
    {
        var services = new ServiceCollection();
        services.AddMfdCore();
        using var provider = services.BuildServiceProvider();

        Assert.Same(
            provider.GetRequiredService<IMapWeatherSource>(),
            provider.GetRequiredService<IMapWeatherSource>());
        Assert.IsType<MapWeatherSource>(provider.GetRequiredService<IMapWeatherSource>());

        var manager = provider.GetRequiredService<IMapOverlayManager>();
        Assert.True(manager.TryGetRegistration(MapOverlayIds.Weather, out var weather));
        Assert.NotEqual(MapOverlayStatus.NotImplemented, weather.Status);
        Assert.True(weather.IsEnabled);
        Assert.True(weather.IsVisible);
        Assert.Equal(MapOverlayRenderOrder.SurfaceZones, weather.RenderOrder);
    }

    [Fact]
    public void WeatherOverlay_StartsUnavailable_ThenBecomesAvailableWithFeatures()
    {
        var source = new MapWeatherSource();
        var manager = new MapOverlayManager(MapOverlayManager.CreateDefaultProviders(weatherSource: source));
        var tracking = ValidTracking(48, 2, T0, 1);
        var trail = EmptyTrail();

        var empty = manager.Compose(tracking, trail, T0);
        var weather = empty.Overlays.Single(o => o.OverlayId == MapOverlayIds.Weather);
        Assert.Equal(MapOverlayStatus.Unavailable, weather.Status);
        Assert.Equal("WEATHER UNAVAILABLE", weather.CapabilityLabel);
        Assert.True(weather.IsVisible);

        source.SetWeather(
        [
            new MapWeatherFeature(
                "CELL1",
                MapWeatherLayerKind.StormCells,
                "Point",
                [ImmutableArray.Create(2.1, 48.1)],
                ImmutableDictionary<string, string>.Empty.Add("intensity", "moderate"),
                ObservedAtUtc: T0),
        ], nowUtc: T0);

        var composed = manager.Compose(tracking, trail, T0);
        weather = composed.Overlays.Single(o => o.OverlayId == MapOverlayIds.Weather);
        Assert.Equal(MapOverlayStatus.Available, weather.Status);
        Assert.True(weather.IsAvailable);
        Assert.Contains("1", weather.CapabilityLabel, StringComparison.Ordinal);

        var batch = manager.ComposeRenderBatch(tracking, trail, T0);
        var payload = batch.Payloads.Single(p => p.OverlayId == MapOverlayIds.Weather);
        Assert.Equal("weather", payload.PayloadKind);
        Assert.Single(payload.Features);
        Assert.Equal("Point", payload.Features[0].GeometryType);
        Assert.Equal(2.1, payload.Features[0].Coordinates[0][0]);
        Assert.Equal(48.1, payload.Features[0].Coordinates[0][1]);
        Assert.Equal("StormCells", payload.Features[0].Properties!["layerKind"]);
        Assert.Equal("moderate", payload.Features[0].Properties!["intensity"]);
    }

    [Fact]
    public void Weather_UpsertRemove_AndIndependentVisibility()
    {
        var source = new MapWeatherSource();
        var manager = new MapOverlayManager(MapOverlayManager.CreateDefaultProviders(weatherSource: source));
        var tracking = ValidTracking(48, 2, T0, 2);
        var trail = EmptyTrail();

        source.UpsertFeatures(
        [
            PointFeature("A", 48.0, 2.0, T0),
            PointFeature("B", 48.1, 2.1, T0),
        ], nowUtc: T0);

        var firstBatch = manager.ComposeRenderBatch(tracking, trail, T0);
        Assert.Equal(2, firstBatch.Payloads.Single(p => p.OverlayId == MapOverlayIds.Weather).Features.Length);

        source.UpsertFeatures(
        [
            PointFeature("A", 48.05, 2.05, T0),
        ], nowUtc: T0);
        source.RemoveFeature("B", nowUtc: T0);

        var secondBatch = manager.ComposeRenderBatch(tracking, trail, T0);
        var payload = secondBatch.Payloads.Single(p => p.OverlayId == MapOverlayIds.Weather);
        Assert.Single(payload.Features);
        Assert.Equal("A", payload.Features[0].FeatureId);
        Assert.NotEqual(firstBatch.Revision, secondBatch.Revision);

        Assert.True(manager.TrySetVisible(MapOverlayIds.Weather, false));
        var hidden = manager.Compose(tracking, trail, T0);
        Assert.False(hidden.Overlays.Single(o => o.OverlayId == MapOverlayIds.Weather).IsVisible);
        Assert.True(hidden.Overlays.Single(o => o.OverlayId == MapOverlayIds.Traffic).IsVisible);
    }

    [Fact]
    public void Weather_ExpiresStaleFeatures_AndReportsDegradedStates()
    {
        var options = new MapWeatherOptions
        {
            SoftStaleAfter = TimeSpan.FromSeconds(2),
            ExpireAfter = TimeSpan.FromSeconds(5),
        };
        var source = new MapWeatherSource(options);
        var manager = new MapOverlayManager(MapOverlayManager.CreateDefaultProviders(weatherSource: source));
        var tracking = ValidTracking(48, 2, T0, 3);
        var trail = EmptyTrail();

        source.SetWeather(
        [
            PointFeature("OLD", 48.0, 2.0, T0),
            PointFeature("FRESH", 48.2, 2.2, T0.AddSeconds(3)),
        ], nowUtc: T0.AddSeconds(3));

        var staleAt = T0.AddSeconds(3.5);
        var degraded = manager.Compose(tracking, trail, staleAt);
        var weather = degraded.Overlays.Single(o => o.OverlayId == MapOverlayIds.Weather);
        Assert.Equal(MapOverlayStatus.Degraded, weather.Status);
        Assert.Equal("WEATHER DEGRADED", weather.CapabilityLabel);

        var allStaleAt = T0.AddSeconds(5.5);
        source.UpsertFeatures(
        [
            PointFeature("FRESH", 48.2, 2.2, T0.AddSeconds(3)),
        ], nowUtc: allStaleAt);
        var stale = manager.Compose(tracking, trail, allStaleAt);
        weather = stale.Overlays.Single(o => o.OverlayId == MapOverlayIds.Weather);
        Assert.Equal(MapOverlayStatus.Degraded, weather.Status);
        Assert.Equal("WEATHER STALE", weather.CapabilityLabel);

        var expiredAt = T0.AddSeconds(9);
        source.RefreshFreshness(expiredAt);
        Assert.False(source.Weather.IsAvailable);
        Assert.Equal(MapOverlayStatus.Unavailable, source.Weather.Status);
        Assert.Empty(source.Weather.Features);
    }

    [Fact]
    public void Weather_MarkUnavailable_AndNotImplemented_Honesty()
    {
        var source = new MapWeatherSource();
        source.SetWeather([PointFeature("W1", 48, 2, T0)], nowUtc: T0);
        Assert.True(source.Weather.IsAvailable);

        source.MarkUnavailable();
        Assert.False(source.Weather.IsAvailable);
        Assert.Equal("WEATHER UNAVAILABLE", source.Weather.StatusLabel);
        Assert.Equal(MapOverlayStatus.Unavailable, source.Weather.Status);
        Assert.Empty(source.Weather.Features);

        source.MarkNotImplemented();
        Assert.False(source.Weather.IsAvailable);
        Assert.Equal(MapOverlayStatus.NotImplemented, source.Weather.Status);
        Assert.Equal("WEATHER NOT_IMPLEMENTED", source.Weather.StatusLabel);

        var manager = new MapOverlayManager(MapOverlayManager.CreateDefaultProviders(weatherSource: source));
        var composed = manager.Compose(ValidTracking(48, 2, T0, 4), EmptyTrail(), T0);
        var weather = composed.Overlays.Single(o => o.OverlayId == MapOverlayIds.Weather);
        Assert.Equal(MapOverlayStatus.NotImplemented, weather.Status);
        Assert.Equal("WEATHER NOT_IMPLEMENTED", weather.CapabilityLabel);
    }

    [Fact]
    public void OverlayManager_RenderOrder_WeatherBeforeRoutesBeforeTrail()
    {
        var manager = new MapOverlayManager();
        var composition = manager.Compose(ValidTracking(48, 2, T0, 5), EmptyTrail(), T0);
        var weather = composition.Overlays.Single(o => o.OverlayId == MapOverlayIds.Weather);
        var fpl = composition.Overlays.Single(o => o.OverlayId == MapOverlayIds.FlightPlan);
        var trail = composition.Overlays.Single(o => o.OverlayId == MapOverlayIds.Trail);

        Assert.Equal(MapOverlayRenderOrder.SurfaceZones, weather.RenderOrder);
        Assert.True(weather.RenderOrder < fpl.RenderOrder);
        Assert.True(fpl.RenderOrder < trail.RenderOrder);

        var orders = composition.Overlays.Select(o => o.RenderOrder).ToArray();
        Assert.Equal(orders.OrderBy(x => x).ToArray(), orders);
    }

    [Fact]
    public void Weather_Priority_IndependentOfOtherOverlays()
    {
        var manager = new MapOverlayManager();
        Assert.True(manager.TrySetPriority(MapOverlayIds.Weather, 90));
        Assert.True(manager.TrySetPriority(MapOverlayIds.Traffic, 10));
        Assert.True(manager.TryGetRegistration(MapOverlayIds.Weather, out var weather));
        Assert.True(manager.TryGetRegistration(MapOverlayIds.Traffic, out var traffic));
        Assert.Equal(90, weather.Priority);
        Assert.Equal(10, traffic.Priority);
    }

    [Fact]
    public void RemainingMetierOverlays_StayNotImplemented()
    {
        var manager = new MapOverlayManager();
        Assert.True(manager.TrySetVisible(MapOverlayIds.Weather, true));
        Assert.True(manager.TrySetEnabled(MapOverlayIds.Airspace, true));
        Assert.True(manager.TrySetVisible(MapOverlayIds.Airspace, true));
        Assert.True(manager.TrySetEnabled(MapOverlayIds.Navigation, true));
        Assert.False(manager.TrySetEnabled(MapOverlayIds.Airport, true));
        Assert.False(manager.TrySetVisible(MapOverlayIds.Airport, true));
        Assert.True(manager.TryGetRegistration(MapOverlayIds.Airport, out var airport));
        Assert.Equal(MapOverlayStatus.NotImplemented, airport.Status);
    }

    [Fact]
    public void Coordinator_PublishesOverlayRender_WhenWeatherIngested()
    {
        var source = new MapWeatherSource();
        var tracker = new AircraftMapTracker();
        var trail = new FlightTrailRecorder();
        var manager = new MapOverlayManager(MapOverlayManager.CreateDefaultProviders(weatherSource: source));
        var composer = new MapOverlayComposer(manager);
        var coordinator = new MapRuntimeCoordinator(
            tracker,
            trail,
            composer,
            new MapProjectionService(),
            weather: source);

        var now = DateTimeOffset.UtcNow;
        source.SetWeather([PointFeature("W1", 48, 2, now)], nowUtc: now);

        var frame = coordinator.Refresh();
        Assert.NotNull(frame.OverlayRender);
        Assert.Contains(frame.OverlayRender!.Payloads, p => p.OverlayId == MapOverlayIds.Weather);
        Assert.Contains(
            frame.Overlays.Overlays,
            o => o.OverlayId == MapOverlayIds.Weather && o.Status == MapOverlayStatus.Available);
    }

    [Fact]
    public void PreparedLayerKinds_AreDocumented_WithoutProviders()
    {
        Assert.True(Enum.IsDefined(MapWeatherLayerKind.PrecipitationRadar));
        Assert.True(Enum.IsDefined(MapWeatherLayerKind.CloudCover));
        Assert.True(Enum.IsDefined(MapWeatherLayerKind.StormCells));
        Assert.True(Enum.IsDefined(MapWeatherLayerKind.Wind));
        Assert.True(Enum.IsDefined(MapWeatherLayerKind.OpenWeather));
        Assert.True(Enum.IsDefined(MapWeatherLayerKind.Metar));
        Assert.True(Enum.IsDefined(MapWeatherLayerKind.SimulatorNative));
    }

    [Fact]
    public void Core_HasNoForbiddenMapDependencies()
    {
        var assembly = typeof(MapWeatherSource).Assembly;
        var referenced = assembly.GetReferencedAssemblies().Select(a => a.Name).ToImmutableHashSet(StringComparer.OrdinalIgnoreCase);
        Assert.DoesNotContain("Microsoft.Web.WebView2.Core", referenced);
        Assert.DoesNotContain("Microsoft.Web.WebView2.WinUI", referenced);
        Assert.DoesNotContain("MapLibre", referenced);
        Assert.DoesNotContain("MFDConnect.UI", referenced);
        Assert.DoesNotContain("MFDConnect.SimConnect", referenced);
    }

    private static MapWeatherFeature PointFeature(string id, double lat, double lon, DateTimeOffset at) =>
        new(
            id,
            MapWeatherLayerKind.Generic,
            "Point",
            [ImmutableArray.Create(lon, lat)],
            ObservedAtUtc: at);

    private static MapTrackingState ValidTracking(double lat, double lon, DateTimeOffset at, long sequence) =>
        new(
            lat, lon, 10, null, 100, at,
            MapPositionFreshness.Current,
            MapPositionQuality.Current,
            MapPositionValidity.Valid,
            MapFollowMode.Follow,
            false, lat, lon, sequence, "Ownship available");

    private static FlightTrailState EmptyTrail() =>
        new(ImmutableArray<FlightTrailSegment>.Empty, 0, true, false, "TRAIL EMPTY", 1);
}
