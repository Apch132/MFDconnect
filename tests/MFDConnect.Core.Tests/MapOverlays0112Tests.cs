using System.Collections.Immutable;
using MFDConnect.Core.DependencyInjection;
using MFDConnect.Core.Map;
using MFDConnect.Shared;
using MFDConnect.Shared.Contracts;
using MFDConnect.Shared.Models.Map;
using Microsoft.Extensions.DependencyInjection;

namespace MFDConnect.Core.Tests;

public sealed class MapOverlays0112Tests
{
    private static readonly DateTimeOffset T0 = DateTimeOffset.Parse("2026-07-22T20:00:00Z");

    [Fact]
    public void ProductInfo_Is_0_11_2()
    {
        Assert.Equal("2.0.0", ProductInfo.Version);
    }

    [Fact]
    public void Di_Registers_FlightPlanSource_AndOverlayProviders_AsSingletons()
    {
        var services = new ServiceCollection();
        services.AddMfdCore();
        using var provider = services.BuildServiceProvider();

        Assert.Same(
            provider.GetRequiredService<IMapFlightPlanSource>(),
            provider.GetRequiredService<IMapFlightPlanSource>());
        Assert.IsType<MapFlightPlanSource>(provider.GetRequiredService<IMapFlightPlanSource>());

        var manager = provider.GetRequiredService<IMapOverlayManager>();
        Assert.True(manager.TryGetRegistration(MapOverlayIds.FlightPlan, out var fpl));
        Assert.True(manager.TryGetRegistration(MapOverlayIds.Waypoint, out var wpt));
        Assert.NotEqual(MapOverlayStatus.NotImplemented, fpl.Status);
        Assert.NotEqual(MapOverlayStatus.NotImplemented, wpt.Status);
        Assert.True(fpl.IsEnabled);
        Assert.True(wpt.IsEnabled);
    }

    [Fact]
    public void FlightPlanOverlay_StartsUnavailable_ThenBecomesAvailableWithOrderedSegments()
    {
        var source = new MapFlightPlanSource();
        var manager = new MapOverlayManager(MapOverlayManager.CreateDefaultProviders(source));
        var tracking = ValidTracking(48, 2, T0, 1);
        var trail = EmptyTrail();

        var empty = manager.Compose(tracking, trail, T0);
        var fpl = empty.Overlays.Single(o => o.OverlayId == MapOverlayIds.FlightPlan);
        Assert.Equal(MapOverlayStatus.Unavailable, fpl.Status);
        Assert.Equal("FPL UNAVAILABLE", fpl.CapabilityLabel);
        Assert.True(fpl.IsVisible);

        source.SetFlightPlan(
        [
            new MapFlightPlanPoint("B", 48.2, 2.2, Ident: "WPTB", PointType: "FIX", Sequence: 2),
            new MapFlightPlanPoint("A", 48.0, 2.0, Ident: "WPTA", PointType: "AIRPORT", Sequence: 1),
            new MapFlightPlanPoint("C", 48.4, 2.4, Ident: "WPTC", Sequence: 3),
        ]);

        var composed = manager.Compose(tracking, trail, T0);
        fpl = composed.Overlays.Single(o => o.OverlayId == MapOverlayIds.FlightPlan);
        Assert.Equal(MapOverlayStatus.Available, fpl.Status);
        Assert.True(fpl.IsAvailable);
        Assert.Contains("3", fpl.CapabilityLabel, StringComparison.Ordinal);

        var batch = manager.ComposeRenderBatch(tracking, trail, T0);
        var payload = batch.Payloads.Single(p => p.OverlayId == MapOverlayIds.FlightPlan);
        Assert.Equal("flightplan", payload.PayloadKind);
        Assert.Single(payload.Features);
        Assert.Equal("LineString", payload.Features[0].GeometryType);
        Assert.Equal(3, payload.Features[0].Coordinates.Length);
        // Ordered by Sequence: A → B → C
        Assert.Equal(2.0, payload.Features[0].Coordinates[0][0]);
        Assert.Equal(48.0, payload.Features[0].Coordinates[0][1]);
        Assert.Equal(2.4, payload.Features[0].Coordinates[2][0]);
    }

    [Fact]
    public void WaypointsOverlay_IndependentVisibility_AndIncrementalUpdates()
    {
        var source = new MapFlightPlanSource();
        var manager = new MapOverlayManager(MapOverlayManager.CreateDefaultProviders(source));
        var tracking = ValidTracking(48, 2, T0, 2);
        var trail = EmptyTrail();

        source.SetWaypoints(
        [
            new MapWaypointItem("wp1", 49.0, 2.5, Name: "ALPHA", WaypointType: "VOR"),
            new MapWaypointItem("wp2", 49.1, 2.6, Name: "BRAVO"),
        ]);

        var first = manager.Compose(tracking, trail, T0);
        var wpt = first.Overlays.Single(o => o.OverlayId == MapOverlayIds.Waypoint);
        Assert.Equal(MapOverlayStatus.Available, wpt.Status);
        Assert.True(wpt.IsVisible);

        Assert.True(manager.TrySetVisible(MapOverlayIds.Waypoint, false));
        Assert.True(manager.TrySetVisible(MapOverlayIds.FlightPlan, true));

        var second = manager.Compose(tracking, trail, T0);
        Assert.False(second.Overlays.Single(o => o.OverlayId == MapOverlayIds.Waypoint).IsVisible);
        Assert.True(second.Overlays.Single(o => o.OverlayId == MapOverlayIds.FlightPlan).IsVisible);
        Assert.NotEqual(first.Revision, second.Revision);

        var batch = manager.ComposeRenderBatch(tracking, trail, T0);
        var payload = batch.Payloads.Single(p => p.OverlayId == MapOverlayIds.Waypoint);
        Assert.False(payload.IsVisible);
        Assert.Equal(2, payload.Features.Length);
        Assert.Equal("ALPHA", payload.Features[0].Properties!["name"]);
        Assert.Equal("VOR", payload.Features[0].Properties!["type"]);

        var revBefore = source.Revision;
        source.SetWaypoints([new MapWaypointItem("wp3", 50, 3, Name: "CHARLIE", WaypointType: "NDB")]);
        Assert.True(source.Revision > revBefore);

        var thirdBatch = manager.ComposeRenderBatch(tracking, trail, T0);
        var third = thirdBatch.Payloads.Single(p => p.OverlayId == MapOverlayIds.Waypoint);
        Assert.Single(third.Features);
        Assert.Equal("CHARLIE", third.Features[0].Properties!["name"]);
        Assert.NotEqual(payload.Revision, third.Revision);
    }

    [Fact]
    public void OverlayManager_RenderOrder_FlightPlanBeforeWaypointsBeforeTrail()
    {
        var manager = new MapOverlayManager();
        var composition = manager.Compose(ValidTracking(48, 2, T0, 3), EmptyTrail(), T0);
        var fpl = composition.Overlays.Single(o => o.OverlayId == MapOverlayIds.FlightPlan);
        var wpt = composition.Overlays.Single(o => o.OverlayId == MapOverlayIds.Waypoint);
        var trail = composition.Overlays.Single(o => o.OverlayId == MapOverlayIds.Trail);
        var ownship = composition.Overlays.Single(o => o.OverlayId == MapOverlayIds.Ownship);

        Assert.Equal(MapOverlayRenderOrder.Routes, fpl.RenderOrder);
        Assert.Equal(MapOverlayRenderOrder.Routes + 1, wpt.RenderOrder);
        Assert.True(fpl.RenderOrder < wpt.RenderOrder);
        Assert.True(wpt.RenderOrder < trail.RenderOrder);
        Assert.True(trail.RenderOrder < ownship.RenderOrder);

        var orders = composition.Overlays.Select(o => o.RenderOrder).ToArray();
        Assert.Equal(orders.OrderBy(x => x).ToArray(), orders);
    }

    [Fact]
    public void RemainingMetierOverlays_StayNotImplemented()
    {
        var manager = new MapOverlayManager();
        Assert.True(manager.TrySetEnabled(MapOverlayIds.Airspace, true));
        Assert.True(manager.TrySetVisible(MapOverlayIds.Airspace, true));
        Assert.False(manager.TrySetEnabled(MapOverlayIds.Airport, true));
        Assert.False(manager.TrySetVisible(MapOverlayIds.Airport, true));
        Assert.True(manager.TryGetRegistration(MapOverlayIds.Airport, out var airport));
        Assert.Equal(MapOverlayStatus.NotImplemented, airport.Status);
        Assert.True(manager.TryGetRegistration(MapOverlayIds.Traffic, out var traffic));
        Assert.NotEqual(MapOverlayStatus.NotImplemented, traffic.Status);
        Assert.True(manager.TryGetRegistration(MapOverlayIds.Weather, out var weather));
        Assert.NotEqual(MapOverlayStatus.NotImplemented, weather.Status);
    }

    [Fact]
    public void Coordinator_PublishesOverlayRender_WhenPlanIngested()
    {
        var source = new MapFlightPlanSource();
        var tracker = new AircraftMapTracker();
        var trail = new FlightTrailRecorder();
        var manager = new MapOverlayManager(MapOverlayManager.CreateDefaultProviders(source));
        var composer = new MapOverlayComposer(manager);
        var coordinator = new MapRuntimeCoordinator(
            tracker,
            trail,
            composer,
            new MapProjectionService(),
            flightPlan: source);

        source.SetFlightPlan(
        [
            new MapFlightPlanPoint("1", 48, 2, Sequence: 1),
            new MapFlightPlanPoint("2", 49, 3, Sequence: 2),
        ]);
        source.SetWaypoints([new MapWaypointItem("1", 48, 2, Name: "A")]);

        var frame = coordinator.Refresh();
        Assert.NotNull(frame.OverlayRender);
        Assert.Contains(frame.OverlayRender!.Payloads, p => p.OverlayId == MapOverlayIds.FlightPlan);
        Assert.Contains(frame.OverlayRender.Payloads, p => p.OverlayId == MapOverlayIds.Waypoint);
        Assert.Contains(
            frame.Overlays.Overlays,
            o => o.OverlayId == MapOverlayIds.FlightPlan && o.Status == MapOverlayStatus.Available);
    }

    [Fact]
    public void Core_HasNoForbiddenMapDependencies()
    {
        var assembly = typeof(MapFlightPlanSource).Assembly;
        var referenced = assembly.GetReferencedAssemblies().Select(a => a.Name).ToImmutableHashSet(StringComparer.OrdinalIgnoreCase);
        Assert.DoesNotContain("Microsoft.Web.WebView2.Core", referenced);
        Assert.DoesNotContain("Microsoft.Web.WebView2.WinUI", referenced);
        Assert.DoesNotContain("MapLibre", referenced);
        Assert.DoesNotContain("MFDConnect.UI", referenced);
        Assert.DoesNotContain("MFDConnect.SimConnect", referenced);
    }

    private static MapTrackingState ValidTracking(double lat, double lon, DateTimeOffset at, long sequence) =>
        new(
            lat, lon, 90, null, 120, at,
            MapPositionFreshness.Current,
            MapPositionQuality.Current,
            MapPositionValidity.Valid,
            MapFollowMode.Follow,
            false, lat, lon, sequence, "Ownship available");

    private static FlightTrailState EmptyTrail() =>
        new(ImmutableArray<FlightTrailSegment>.Empty, 0, true, false, "TRAIL EMPTY", 1);
}
