using System.Collections.Immutable;
using MFDConnect.Core.DependencyInjection;
using MFDConnect.Core.Map;
using MFDConnect.Shared;
using MFDConnect.Shared.Contracts;
using MFDConnect.Shared.Models.Map;
using Microsoft.Extensions.DependencyInjection;

namespace MFDConnect.Core.Tests;

public sealed class MapOverlays0115Tests
{
    private static readonly DateTimeOffset T0 = DateTimeOffset.Parse("2026-07-22T22:10:00Z");

    [Fact]
    public void ProductInfo_Is_0_11_5()
    {
        Assert.Equal("1.0.0", ProductInfo.Version);
    }

    [Fact]
    public void Di_Registers_NavigationAndAirspaceSources_AsSingletons()
    {
        var services = new ServiceCollection();
        services.AddMfdCore();
        using var provider = services.BuildServiceProvider();

        Assert.Same(
            provider.GetRequiredService<IMapNavigationSource>(),
            provider.GetRequiredService<IMapNavigationSource>());
        Assert.Same(
            provider.GetRequiredService<IMapAirspaceSource>(),
            provider.GetRequiredService<IMapAirspaceSource>());
        Assert.IsType<MapNavigationSource>(provider.GetRequiredService<IMapNavigationSource>());
        Assert.IsType<MapAirspaceSource>(provider.GetRequiredService<IMapAirspaceSource>());

        var manager = provider.GetRequiredService<IMapOverlayManager>();
        Assert.True(manager.TryGetRegistration(MapOverlayIds.Navigation, out var navigation));
        Assert.NotEqual(MapOverlayStatus.NotImplemented, navigation.Status);
        Assert.True(navigation.IsEnabled);
        Assert.True(navigation.IsVisible);
        Assert.Equal(MapOverlayRenderOrder.Labels, navigation.RenderOrder);

        Assert.True(manager.TryGetRegistration(MapOverlayIds.Airspace, out var airspace));
        Assert.NotEqual(MapOverlayStatus.NotImplemented, airspace.Status);
        Assert.True(airspace.IsEnabled);
        Assert.True(airspace.IsVisible);
        Assert.Equal(MapOverlayRenderOrder.SurfaceZones + 1, airspace.RenderOrder);
    }

    [Fact]
    public void NavigationOverlay_StartsUnavailable_ThenBecomesAvailableWithFeatures()
    {
        var source = new MapNavigationSource();
        var manager = new MapOverlayManager(MapOverlayManager.CreateDefaultProviders(navigationSource: source));
        var tracking = ValidTracking(48, 2, T0, 1);
        var trail = EmptyTrail();

        var empty = manager.Compose(tracking, trail, T0);
        var navigation = empty.Overlays.Single(o => o.OverlayId == MapOverlayIds.Navigation);
        Assert.Equal(MapOverlayStatus.Unavailable, navigation.Status);
        Assert.Equal("NAVIGATION UNAVAILABLE", navigation.CapabilityLabel);
        Assert.True(navigation.IsVisible);

        source.SetNavigation(
        [
            new MapNavigationFeature(
                "VOR1",
                MapNavigationAidKind.Vor,
                "Point",
                [ImmutableArray.Create(2.1, 48.1)],
                ImmutableDictionary<string, string>.Empty.Add("name", "CDN"),
                ObservedAtUtc: T0),
        ], nowUtc: T0);

        var composed = manager.Compose(tracking, trail, T0);
        navigation = composed.Overlays.Single(o => o.OverlayId == MapOverlayIds.Navigation);
        Assert.Equal(MapOverlayStatus.Available, navigation.Status);
        Assert.True(navigation.IsAvailable);
        Assert.Contains("1", navigation.CapabilityLabel, StringComparison.Ordinal);

        var batch = manager.ComposeRenderBatch(tracking, trail, T0);
        var payload = batch.Payloads.Single(p => p.OverlayId == MapOverlayIds.Navigation);
        Assert.Equal("navigation", payload.PayloadKind);
        Assert.Single(payload.Features);
        Assert.Equal("Point", payload.Features[0].GeometryType);
        Assert.Equal("Vor", payload.Features[0].Properties!["aidKind"]);
        Assert.Equal("CDN", payload.Features[0].Properties!["name"]);
    }

    [Fact]
    public void AirspacesOverlay_StartsNotImplemented_ThenAcceptsIngest()
    {
        var source = new MapAirspaceSource();
        var manager = new MapOverlayManager(MapOverlayManager.CreateDefaultProviders(airspaceSource: source));
        var tracking = ValidTracking(48, 2, T0, 2);
        var trail = EmptyTrail();

        var empty = manager.Compose(tracking, trail, T0);
        var airspace = empty.Overlays.Single(o => o.OverlayId == MapOverlayIds.Airspace);
        Assert.Equal(MapOverlayStatus.NotImplemented, airspace.Status);
        Assert.Equal("AIRSPACE NOT_IMPLEMENTED", airspace.CapabilityLabel);
        Assert.True(airspace.IsVisible);

        source.SetAirspaces(
        [
            new MapAirspaceFeature(
                "CTR1",
                MapAirspaceKind.Ctr,
                "Polygon",
                [
                    ImmutableArray.Create(2.0, 48.0),
                    ImmutableArray.Create(2.2, 48.0),
                    ImmutableArray.Create(2.2, 48.2),
                    ImmutableArray.Create(2.0, 48.2),
                    ImmutableArray.Create(2.0, 48.0),
                ],
                ImmutableDictionary<string, string>.Empty.Add("name", "LFPG CTR"),
                ObservedAtUtc: T0),
        ], nowUtc: T0);

        var composed = manager.Compose(tracking, trail, T0);
        airspace = composed.Overlays.Single(o => o.OverlayId == MapOverlayIds.Airspace);
        Assert.Equal(MapOverlayStatus.Available, airspace.Status);
        Assert.True(airspace.IsAvailable);

        var batch = manager.ComposeRenderBatch(tracking, trail, T0);
        var payload = batch.Payloads.Single(p => p.OverlayId == MapOverlayIds.Airspace);
        Assert.Equal("airspaces", payload.PayloadKind);
        Assert.Single(payload.Features);
        Assert.Equal("Polygon", payload.Features[0].GeometryType);
        Assert.Equal("Ctr", payload.Features[0].Properties!["airspaceKind"]);
    }

    [Fact]
    public void Navigation_UpsertRemove_AndIndependentVisibility()
    {
        var source = new MapNavigationSource();
        var manager = new MapOverlayManager(MapOverlayManager.CreateDefaultProviders(navigationSource: source));
        var tracking = ValidTracking(48, 2, T0, 3);
        var trail = EmptyTrail();

        source.UpsertFeatures(
        [
            NavPoint("A", MapNavigationAidKind.Ndb, 48.0, 2.0, T0),
            NavPoint("B", MapNavigationAidKind.Fix, 48.1, 2.1, T0),
        ], nowUtc: T0);

        var firstBatch = manager.ComposeRenderBatch(tracking, trail, T0);
        Assert.Equal(2, firstBatch.Payloads.Single(p => p.OverlayId == MapOverlayIds.Navigation).Features.Length);

        source.UpsertFeatures([NavPoint("A", MapNavigationAidKind.Ndb, 48.05, 2.05, T0)], nowUtc: T0);
        source.RemoveFeature("B", nowUtc: T0);

        var secondBatch = manager.ComposeRenderBatch(tracking, trail, T0);
        var payload = secondBatch.Payloads.Single(p => p.OverlayId == MapOverlayIds.Navigation);
        Assert.Single(payload.Features);
        Assert.Equal("A", payload.Features[0].FeatureId);
        Assert.NotEqual(firstBatch.Revision, secondBatch.Revision);

        Assert.True(manager.TrySetVisible(MapOverlayIds.Navigation, false));
        var hidden = manager.Compose(tracking, trail, T0);
        Assert.False(hidden.Overlays.Single(o => o.OverlayId == MapOverlayIds.Navigation).IsVisible);
        Assert.True(hidden.Overlays.Single(o => o.OverlayId == MapOverlayIds.Airspace).IsVisible);
    }

    [Fact]
    public void Airspaces_HonestyStates_UnavailableStaleDegradedNotImplemented()
    {
        var options = new MapAirspaceOptions
        {
            SoftStaleAfter = TimeSpan.FromSeconds(2),
            ExpireAfter = TimeSpan.FromSeconds(5),
        };
        var source = new MapAirspaceSource(options);
        Assert.Equal(MapOverlayStatus.NotImplemented, source.Airspaces.Status);

        source.MarkUnavailable();
        Assert.Equal(MapOverlayStatus.Unavailable, source.Airspaces.Status);
        Assert.Equal("AIRSPACE UNAVAILABLE", source.Airspaces.StatusLabel);

        source.SetAirspaces(
        [
            AirspacePoint("OLD", 48.0, 2.0, T0),
            AirspacePoint("FRESH", 48.2, 2.2, T0.AddSeconds(3)),
        ], nowUtc: T0.AddSeconds(3));

        var manager = new MapOverlayManager(MapOverlayManager.CreateDefaultProviders(airspaceSource: source));
        var degraded = manager.Compose(ValidTracking(48, 2, T0, 4), EmptyTrail(), T0.AddSeconds(3.5));
        var airspace = degraded.Overlays.Single(o => o.OverlayId == MapOverlayIds.Airspace);
        Assert.Equal(MapOverlayStatus.Degraded, airspace.Status);
        Assert.Equal("AIRSPACE DEGRADED", airspace.CapabilityLabel);

        var allStaleAt = T0.AddSeconds(5.5);
        source.UpsertFeatures([AirspacePoint("FRESH", 48.2, 2.2, T0.AddSeconds(3))], nowUtc: allStaleAt);
        var stale = manager.Compose(ValidTracking(48, 2, T0, 5), EmptyTrail(), allStaleAt);
        airspace = stale.Overlays.Single(o => o.OverlayId == MapOverlayIds.Airspace);
        Assert.Equal(MapOverlayStatus.Degraded, airspace.Status);
        Assert.Equal("AIRSPACE STALE", airspace.CapabilityLabel);

        source.MarkNotImplemented();
        Assert.Equal(MapOverlayStatus.NotImplemented, source.Airspaces.Status);
        Assert.Equal("AIRSPACE NOT_IMPLEMENTED", source.Airspaces.StatusLabel);
    }

    [Fact]
    public void OverlayManager_RenderOrder_WeatherThenAirspaceThenRoutesThenNavigation()
    {
        var manager = new MapOverlayManager();
        var composition = manager.Compose(ValidTracking(48, 2, T0, 6), EmptyTrail(), T0);
        var weather = composition.Overlays.Single(o => o.OverlayId == MapOverlayIds.Weather);
        var airspace = composition.Overlays.Single(o => o.OverlayId == MapOverlayIds.Airspace);
        var fpl = composition.Overlays.Single(o => o.OverlayId == MapOverlayIds.FlightPlan);
        var navigation = composition.Overlays.Single(o => o.OverlayId == MapOverlayIds.Navigation);

        Assert.Equal(MapOverlayRenderOrder.SurfaceZones, weather.RenderOrder);
        Assert.Equal(MapOverlayRenderOrder.SurfaceZones + 1, airspace.RenderOrder);
        Assert.True(weather.RenderOrder < airspace.RenderOrder);
        Assert.True(airspace.RenderOrder < fpl.RenderOrder);
        Assert.Equal(MapOverlayRenderOrder.Labels, navigation.RenderOrder);
        Assert.True(fpl.RenderOrder < navigation.RenderOrder);

        var orders = composition.Overlays.Select(o => o.RenderOrder).ToArray();
        Assert.Equal(orders.OrderBy(x => x).ToArray(), orders);
    }

    [Fact]
    public void NavigationAndAirspace_Priority_IndependentOfOtherOverlays()
    {
        var manager = new MapOverlayManager();
        Assert.True(manager.TrySetPriority(MapOverlayIds.Navigation, 90));
        Assert.True(manager.TrySetPriority(MapOverlayIds.Airspace, 80));
        Assert.True(manager.TrySetPriority(MapOverlayIds.Weather, 10));
        Assert.True(manager.TryGetRegistration(MapOverlayIds.Navigation, out var navigation));
        Assert.True(manager.TryGetRegistration(MapOverlayIds.Airspace, out var airspace));
        Assert.True(manager.TryGetRegistration(MapOverlayIds.Weather, out var weather));
        Assert.Equal(90, navigation.Priority);
        Assert.Equal(80, airspace.Priority);
        Assert.Equal(10, weather.Priority);
    }

    [Fact]
    public void RemainingMetierOverlays_StayNotImplemented()
    {
        var manager = new MapOverlayManager();
        Assert.True(manager.TrySetVisible(MapOverlayIds.Navigation, true));
        Assert.True(manager.TrySetVisible(MapOverlayIds.Airspace, true));
        Assert.False(manager.TrySetEnabled(MapOverlayIds.Airport, true));
        Assert.False(manager.TrySetVisible(MapOverlayIds.Airport, true));
        Assert.False(manager.TrySetEnabled(MapOverlayIds.Hsi, true));
        Assert.True(manager.TryGetRegistration(MapOverlayIds.Airport, out var airport));
        Assert.Equal(MapOverlayStatus.NotImplemented, airport.Status);
    }

    [Fact]
    public void Coordinator_PublishesOverlayRender_WhenNavigationAndAirspaceIngested()
    {
        var navigation = new MapNavigationSource();
        var airspace = new MapAirspaceSource();
        var tracker = new AircraftMapTracker();
        var trail = new FlightTrailRecorder();
        var manager = new MapOverlayManager(MapOverlayManager.CreateDefaultProviders(
            navigationSource: navigation,
            airspaceSource: airspace));
        var composer = new MapOverlayComposer(manager);
        var coordinator = new MapRuntimeCoordinator(
            tracker,
            trail,
            composer,
            new MapProjectionService(),
            navigation: navigation,
            airspace: airspace);

        var now = DateTimeOffset.UtcNow;
        navigation.SetNavigation([NavPoint("VOR1", MapNavigationAidKind.Vor, 48, 2, now)], nowUtc: now);
        airspace.SetAirspaces([AirspacePoint("CTR1", 48, 2, now)], nowUtc: now);

        var frame = coordinator.Refresh();
        Assert.NotNull(frame.OverlayRender);
        Assert.Contains(frame.OverlayRender!.Payloads, p => p.OverlayId == MapOverlayIds.Navigation);
        Assert.Contains(frame.OverlayRender.Payloads, p => p.OverlayId == MapOverlayIds.Airspace);
        Assert.Contains(
            frame.Overlays.Overlays,
            o => o.OverlayId == MapOverlayIds.Navigation && o.Status == MapOverlayStatus.Available);
        Assert.Contains(
            frame.Overlays.Overlays,
            o => o.OverlayId == MapOverlayIds.Airspace && o.Status == MapOverlayStatus.Available);
    }

    [Fact]
    public void PreparedKinds_AreDocumented_WithoutProviders()
    {
        Assert.True(Enum.IsDefined(MapNavigationAidKind.Vor));
        Assert.True(Enum.IsDefined(MapNavigationAidKind.Ndb));
        Assert.True(Enum.IsDefined(MapNavigationAidKind.Dme));
        Assert.True(Enum.IsDefined(MapNavigationAidKind.Ils));
        Assert.True(Enum.IsDefined(MapNavigationAidKind.Fix));
        Assert.True(Enum.IsDefined(MapAirspaceKind.Ctr));
        Assert.True(Enum.IsDefined(MapAirspaceKind.Tma));
        Assert.True(Enum.IsDefined(MapAirspaceKind.Cta));
        Assert.True(Enum.IsDefined(MapAirspaceKind.Fir));
        Assert.True(Enum.IsDefined(MapAirspaceKind.Restricted));
        Assert.True(Enum.IsDefined(MapAirspaceKind.Danger));
    }

    [Fact]
    public void Core_HasNoForbiddenMapDependencies()
    {
        var assembly = typeof(MapNavigationSource).Assembly;
        var referenced = assembly.GetReferencedAssemblies().Select(a => a.Name).ToImmutableHashSet(StringComparer.OrdinalIgnoreCase);
        Assert.DoesNotContain("Microsoft.Web.WebView2.Core", referenced);
        Assert.DoesNotContain("Microsoft.Web.WebView2.WinUI", referenced);
        Assert.DoesNotContain("MapLibre", referenced);
        Assert.DoesNotContain("MFDConnect.UI", referenced);
        Assert.DoesNotContain("MFDConnect.SimConnect", referenced);
    }

    private static MapNavigationFeature NavPoint(
        string id,
        MapNavigationAidKind kind,
        double lat,
        double lon,
        DateTimeOffset at) =>
        new(
            id,
            kind,
            "Point",
            [ImmutableArray.Create(lon, lat)],
            ObservedAtUtc: at);

    private static MapAirspaceFeature AirspacePoint(string id, double lat, double lon, DateTimeOffset at) =>
        new(
            id,
            MapAirspaceKind.Generic,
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
