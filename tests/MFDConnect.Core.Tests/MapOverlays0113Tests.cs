using System.Collections.Immutable;
using MFDConnect.Core.DependencyInjection;
using MFDConnect.Core.Map;
using MFDConnect.Shared;
using MFDConnect.Shared.Contracts;
using MFDConnect.Shared.Models.Map;
using Microsoft.Extensions.DependencyInjection;

namespace MFDConnect.Core.Tests;

public sealed class MapOverlays0113Tests
{
    private static readonly DateTimeOffset T0 = DateTimeOffset.Parse("2026-07-22T20:30:00Z");

    [Fact]
    public void ProductInfo_Is_0_11_3()
    {
        Assert.Equal("2.0.0", ProductInfo.Version);
    }

    [Fact]
    public void Di_Registers_TrafficSource_AndLiveOverlay_AsSingletons()
    {
        var services = new ServiceCollection();
        services.AddMfdCore();
        using var provider = services.BuildServiceProvider();

        Assert.Same(
            provider.GetRequiredService<IMapTrafficSource>(),
            provider.GetRequiredService<IMapTrafficSource>());
        Assert.IsType<MapTrafficSource>(provider.GetRequiredService<IMapTrafficSource>());

        var manager = provider.GetRequiredService<IMapOverlayManager>();
        Assert.True(manager.TryGetRegistration(MapOverlayIds.Traffic, out var traffic));
        Assert.NotEqual(MapOverlayStatus.NotImplemented, traffic.Status);
        Assert.True(traffic.IsEnabled);
        Assert.True(traffic.IsVisible);
        Assert.Equal(MapOverlayRenderOrder.Traffic, traffic.RenderOrder);
    }

    [Fact]
    public void TrafficOverlay_StartsUnavailable_ThenBecomesAvailableWithContacts()
    {
        var source = new MapTrafficSource();
        var manager = new MapOverlayManager(MapOverlayManager.CreateDefaultProviders(trafficSource: source));
        var tracking = ValidTracking(48, 2, T0, 1);
        var trail = EmptyTrail();

        var empty = manager.Compose(tracking, trail, T0);
        var traffic = empty.Overlays.Single(o => o.OverlayId == MapOverlayIds.Traffic);
        Assert.Equal(MapOverlayStatus.Unavailable, traffic.Status);
        Assert.Equal("TRAFFIC UNAVAILABLE", traffic.CapabilityLabel);
        Assert.True(traffic.IsVisible);

        source.SetTraffic(
        [
            new MapTrafficContact(
                "T1",
                48.1,
                2.1,
                HeadingTrueDegrees: 90,
                AltitudeFeet: 3500,
                GroundSpeedKnots: 120,
                Callsign: "AFR123",
                ObservedAtUtc: T0),
        ], nowUtc: T0);

        var composed = manager.Compose(tracking, trail, T0);
        traffic = composed.Overlays.Single(o => o.OverlayId == MapOverlayIds.Traffic);
        Assert.Equal(MapOverlayStatus.Available, traffic.Status);
        Assert.True(traffic.IsAvailable);
        Assert.Contains("1", traffic.CapabilityLabel, StringComparison.Ordinal);

        var batch = manager.ComposeRenderBatch(tracking, trail, T0);
        var payload = batch.Payloads.Single(p => p.OverlayId == MapOverlayIds.Traffic);
        Assert.Equal("traffic", payload.PayloadKind);
        Assert.Single(payload.Features);
        Assert.Equal("Point", payload.Features[0].GeometryType);
        Assert.Equal(2.1, payload.Features[0].Coordinates[0][0]);
        Assert.Equal(48.1, payload.Features[0].Coordinates[0][1]);
        Assert.Equal("AFR123", payload.Features[0].Properties!["callsign"]);
        Assert.Equal("90", payload.Features[0].Properties!["heading"]);
        Assert.Equal("3500", payload.Features[0].Properties!["altitude"]);
        Assert.Equal("120", payload.Features[0].Properties!["speed"]);
    }

    [Fact]
    public void Traffic_UpsertRemove_AndIndependentVisibility()
    {
        var source = new MapTrafficSource();
        var manager = new MapOverlayManager(MapOverlayManager.CreateDefaultProviders(trafficSource: source));
        var tracking = ValidTracking(48, 2, T0, 2);
        var trail = EmptyTrail();

        source.UpsertContacts(
        [
            new MapTrafficContact("A", 48.0, 2.0, Callsign: "ONE", ObservedAtUtc: T0),
            new MapTrafficContact("B", 48.1, 2.1, Callsign: "TWO", ObservedAtUtc: T0),
        ], nowUtc: T0);

        var firstBatch = manager.ComposeRenderBatch(tracking, trail, T0);
        Assert.Equal(2, firstBatch.Payloads.Single(p => p.OverlayId == MapOverlayIds.Traffic).Features.Length);

        source.UpsertContacts(
        [
            new MapTrafficContact("A", 48.05, 2.05, Callsign: "ONE-UPD", ObservedAtUtc: T0),
        ], nowUtc: T0);
        source.RemoveContact("B", nowUtc: T0);

        var secondBatch = manager.ComposeRenderBatch(tracking, trail, T0);
        var payload = secondBatch.Payloads.Single(p => p.OverlayId == MapOverlayIds.Traffic);
        Assert.Single(payload.Features);
        Assert.Equal("A", payload.Features[0].FeatureId);
        Assert.Equal("ONE-UPD", payload.Features[0].Properties!["callsign"]);
        Assert.NotEqual(firstBatch.Revision, secondBatch.Revision);

        Assert.True(manager.TrySetVisible(MapOverlayIds.Traffic, false));
        var hidden = manager.Compose(tracking, trail, T0);
        Assert.False(hidden.Overlays.Single(o => o.OverlayId == MapOverlayIds.Traffic).IsVisible);
        Assert.True(hidden.Overlays.Single(o => o.OverlayId == MapOverlayIds.FlightPlan).IsVisible);
    }

    [Fact]
    public void Traffic_ExpiresStaleContacts_AndReportsDegradedStates()
    {
        var options = new MapTrafficOptions
        {
            SoftStaleAfter = TimeSpan.FromSeconds(2),
            ExpireAfter = TimeSpan.FromSeconds(5),
        };
        var source = new MapTrafficSource(options);
        var manager = new MapOverlayManager(MapOverlayManager.CreateDefaultProviders(trafficSource: source));
        var tracking = ValidTracking(48, 2, T0, 3);
        var trail = EmptyTrail();

        source.SetTraffic(
        [
            new MapTrafficContact("OLD", 48.0, 2.0, Callsign: "OLD", ObservedAtUtc: T0),
            new MapTrafficContact("FRESH", 48.2, 2.2, Callsign: "NEW", ObservedAtUtc: T0.AddSeconds(3)),
        ], nowUtc: T0.AddSeconds(3));

        var staleAt = T0.AddSeconds(3.5);
        var degraded = manager.Compose(tracking, trail, staleAt);
        var traffic = degraded.Overlays.Single(o => o.OverlayId == MapOverlayIds.Traffic);
        Assert.Equal(MapOverlayStatus.Degraded, traffic.Status);
        Assert.Equal("TRAFFIC DEGRADED", traffic.CapabilityLabel);

        var allStaleAt = T0.AddSeconds(5.5);
        source.UpsertContacts(
        [
            new MapTrafficContact("FRESH", 48.2, 2.2, Callsign: "NEW", ObservedAtUtc: T0.AddSeconds(3)),
        ], nowUtc: allStaleAt);
        var stale = manager.Compose(tracking, trail, allStaleAt);
        traffic = stale.Overlays.Single(o => o.OverlayId == MapOverlayIds.Traffic);
        Assert.Equal(MapOverlayStatus.Degraded, traffic.Status);
        Assert.Equal("TRAFFIC STALE", traffic.CapabilityLabel);

        var expiredAt = T0.AddSeconds(9);
        source.RefreshFreshness(expiredAt);
        Assert.False(source.Traffic.IsAvailable);
        Assert.Equal(MapOverlayStatus.Unavailable, source.Traffic.Status);
        Assert.Empty(source.Traffic.Contacts);
    }

    [Fact]
    public void Traffic_MarkUnavailable_OnTelemetryLoss()
    {
        var source = new MapTrafficSource();
        source.SetTraffic(
        [
            new MapTrafficContact("T1", 48, 2, ObservedAtUtc: T0),
        ], nowUtc: T0);
        Assert.True(source.Traffic.IsAvailable);

        source.MarkUnavailable();
        Assert.False(source.Traffic.IsAvailable);
        Assert.Equal("TRAFFIC UNAVAILABLE", source.Traffic.StatusLabel);
        Assert.Empty(source.Traffic.Contacts);
    }

    [Fact]
    public void OverlayManager_RenderOrder_TrailBeforeTrafficBeforeOwnship()
    {
        var manager = new MapOverlayManager();
        var composition = manager.Compose(ValidTracking(48, 2, T0, 4), EmptyTrail(), T0);
        var trail = composition.Overlays.Single(o => o.OverlayId == MapOverlayIds.Trail);
        var traffic = composition.Overlays.Single(o => o.OverlayId == MapOverlayIds.Traffic);
        var ownship = composition.Overlays.Single(o => o.OverlayId == MapOverlayIds.Ownship);

        Assert.Equal(MapOverlayRenderOrder.Traffic, traffic.RenderOrder);
        Assert.True(trail.RenderOrder < traffic.RenderOrder);
        Assert.True(traffic.RenderOrder < ownship.RenderOrder);

        var orders = composition.Overlays.Select(o => o.RenderOrder).ToArray();
        Assert.Equal(orders.OrderBy(x => x).ToArray(), orders);
    }

    [Fact]
    public void RemainingMetierOverlays_StayNotImplemented()
    {
        var manager = new MapOverlayManager();
        Assert.True(manager.TrySetEnabled(MapOverlayIds.Airspace, true));
        Assert.True(manager.TrySetVisible(MapOverlayIds.Airspace, true));
        Assert.True(manager.TrySetVisible(MapOverlayIds.Weather, true));
        Assert.False(manager.TrySetEnabled(MapOverlayIds.Airport, true));
        Assert.False(manager.TrySetVisible(MapOverlayIds.Airport, true));
        Assert.True(manager.TryGetRegistration(MapOverlayIds.Airport, out var airport));
        Assert.Equal(MapOverlayStatus.NotImplemented, airport.Status);
    }

    [Fact]
    public void Coordinator_PublishesOverlayRender_WhenTrafficIngested()
    {
        var source = new MapTrafficSource();
        var tracker = new AircraftMapTracker();
        var trail = new FlightTrailRecorder();
        var manager = new MapOverlayManager(MapOverlayManager.CreateDefaultProviders(trafficSource: source));
        var composer = new MapOverlayComposer(manager);
        var coordinator = new MapRuntimeCoordinator(
            tracker,
            trail,
            composer,
            new MapProjectionService(),
            traffic: source);

        var now = DateTimeOffset.UtcNow;
        source.SetTraffic(
        [
            new MapTrafficContact("T1", 48, 2, Callsign: "TEST", ObservedAtUtc: now),
        ], nowUtc: now);

        var frame = coordinator.Refresh();
        Assert.NotNull(frame.OverlayRender);
        Assert.Contains(frame.OverlayRender!.Payloads, p => p.OverlayId == MapOverlayIds.Traffic);
        Assert.Contains(
            frame.Overlays.Overlays,
            o => o.OverlayId == MapOverlayIds.Traffic && o.Status == MapOverlayStatus.Available);
    }

    [Fact]
    public void Core_HasNoForbiddenMapDependencies()
    {
        var assembly = typeof(MapTrafficSource).Assembly;
        var referenced = assembly.GetReferencedAssemblies().Select(a => a.Name).ToImmutableHashSet(StringComparer.OrdinalIgnoreCase);
        Assert.DoesNotContain("Microsoft.Web.WebView2.Core", referenced);
        Assert.DoesNotContain("Microsoft.Web.WebView2.WinUI", referenced);
        Assert.DoesNotContain("MapLibre", referenced);
        Assert.DoesNotContain("MFDConnect.UI", referenced);
        Assert.DoesNotContain("MFDConnect.SimConnect", referenced);
    }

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
