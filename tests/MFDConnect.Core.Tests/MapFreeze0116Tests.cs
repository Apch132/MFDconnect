using System.Collections.Immutable;
using MFDConnect.Core.DependencyInjection;
using MFDConnect.Core.Map;
using MFDConnect.Shared;
using MFDConnect.Shared.Contracts;
using MFDConnect.Shared.Models.Map;
using Microsoft.Extensions.DependencyInjection;

namespace MFDConnect.Core.Tests;

/// <summary>011.6 — Structural freeze guards for module 011 MAP & overlays.</summary>
public sealed class MapFreeze0116Tests
{
    private static readonly DateTimeOffset T0 = DateTimeOffset.Parse("2026-07-22T22:50:00Z");

    private static readonly string[] LiveOverlayIds =
    [
        MapOverlayIds.Ownship,
        MapOverlayIds.Trail,
        MapOverlayIds.FlightPlan,
        MapOverlayIds.Waypoint,
        MapOverlayIds.Traffic,
        MapOverlayIds.Weather,
        MapOverlayIds.Navigation,
        MapOverlayIds.Airspace,
    ];

    private static readonly string[] StubOverlayIds =
    [
        MapOverlayIds.Airport,
        MapOverlayIds.Hsi,
        MapOverlayIds.FuelRange,
        MapOverlayIds.User,
    ];

    [Fact]
    public void ProductInfo_Is_0_11_6()
    {
        Assert.Equal("1.0.0", ProductInfo.Version);
    }

    [Fact]
    public void Di_Registers_MapSessionSingletons()
    {
        var services = new ServiceCollection();
        services.AddMfdCore();
        using var provider = services.BuildServiceProvider();

        Assert.Same(
            provider.GetRequiredService<IMapRuntimeCoordinator>(),
            provider.GetRequiredService<IMapRuntimeCoordinator>());
        Assert.Same(
            provider.GetRequiredService<IMapOverlayManager>(),
            provider.GetRequiredService<IMapOverlayManager>());
        Assert.Same(
            provider.GetRequiredService<IMapFlightPlanSource>(),
            provider.GetRequiredService<IMapFlightPlanSource>());
        Assert.Same(
            provider.GetRequiredService<IMapTrafficSource>(),
            provider.GetRequiredService<IMapTrafficSource>());
        Assert.Same(
            provider.GetRequiredService<IMapWeatherSource>(),
            provider.GetRequiredService<IMapWeatherSource>());
        Assert.Same(
            provider.GetRequiredService<IMapNavigationSource>(),
            provider.GetRequiredService<IMapNavigationSource>());
        Assert.Same(
            provider.GetRequiredService<IMapAirspaceSource>(),
            provider.GetRequiredService<IMapAirspaceSource>());
    }

    [Fact]
    public void OverlayManager_RegistersLiveAndStubOverlays_WithDeterministicOrder()
    {
        var manager = new MapOverlayManager(MapOverlayManager.CreateDefaultProviders());
        Assert.Equal(LiveOverlayIds.Length + StubOverlayIds.Length, manager.Registrations.Count);

        foreach (var id in LiveOverlayIds)
        {
            Assert.True(manager.TryGetRegistration(id, out var reg));
            Assert.NotEqual(MapOverlayStatus.NotImplemented, reg.Status);
            Assert.True(reg.IsAvailable);
        }

        foreach (var id in StubOverlayIds)
        {
            Assert.True(manager.TryGetRegistration(id, out var reg));
            Assert.Equal(MapOverlayStatus.NotImplemented, reg.Status);
            Assert.False(reg.IsAvailable);
            Assert.False(reg.IsEnabled);
            Assert.Equal("NOT IMPLEMENTED", reg.CapabilityLabel);
        }

        var regs = manager.Registrations;
        var ordered = regs.Select(r => r.OverlayId).ToArray();
        Assert.Equal(
            ordered,
            regs
                .OrderBy(r => r.RenderOrder)
                .ThenByDescending(r => r.Priority)
                .ThenBy(r => r.OverlayId, StringComparer.Ordinal)
                .Select(r => r.OverlayId)
                .ToArray());
    }

    [Fact]
    public void HonestyModel_StaleMapsToDegraded_StatusLabelCarriesStale()
    {
        Assert.Equal(4, Enum.GetValues<MapOverlayStatus>().Length);

        var options = new MapTrafficOptions
        {
            SoftStaleAfter = TimeSpan.FromSeconds(2),
            ExpireAfter = TimeSpan.FromSeconds(30),
        };
        var traffic = new MapTrafficSource(options);
        traffic.SetTraffic(
        [
            new MapTrafficContact("T1", 48.0, 2.0, Callsign: "TST1", ObservedAtUtc: T0),
        ], nowUtc: T0);

        traffic.UpsertContacts(
        [
            new MapTrafficContact("T1", 48.0, 2.0, Callsign: "TST1", ObservedAtUtc: T0),
        ], nowUtc: T0.AddSeconds(5));

        Assert.Equal(MapOverlayStatus.Degraded, traffic.Traffic.Status);
        Assert.Equal("TRAFFIC STALE", traffic.Traffic.StatusLabel);
    }

    [Fact]
    public void Registration_IsControlPlane_ComposeCarriesLiveHonesty()
    {
        var source = new MapFlightPlanSource();
        var manager = new MapOverlayManager(
            MapOverlayManager.CreateDefaultProviders(flightPlanSource: source));

        Assert.True(manager.TryGetRegistration(MapOverlayIds.FlightPlan, out var registration));
        Assert.Equal(MapOverlayStatus.Available, registration.Status);
        Assert.Equal("AVAILABLE", registration.CapabilityLabel);

        var tracking = new MapTrackingState(
            null, null, null, null, null, null,
            MapPositionFreshness.Unavailable,
            MapPositionQuality.None,
            MapPositionValidity.Invalid,
            MapFollowMode.Follow,
            false, null, null, 1, "POSITION UNAVAILABLE");
        var trail = new FlightTrailState(
            ImmutableArray<FlightTrailSegment>.Empty, 0, true, false, "TRAIL EMPTY", 1);

        var composition = manager.Compose(tracking, trail, DateTimeOffset.UtcNow);
        var fpl = composition.Overlays.Single(o => o.OverlayId == MapOverlayIds.FlightPlan);
        Assert.Equal(MapOverlayStatus.Unavailable, fpl.Status);
        Assert.Equal("FPL UNAVAILABLE", fpl.CapabilityLabel);
    }

    [Fact]
    public void RenderOrderBands_AreStable()
    {
        Assert.Equal(20, MapOverlayRenderOrder.SurfaceZones);
        Assert.Equal(30, MapOverlayRenderOrder.Routes);
        Assert.Equal(40, MapOverlayRenderOrder.Trail);
        Assert.Equal(50, MapOverlayRenderOrder.Traffic);
        Assert.Equal(60, MapOverlayRenderOrder.Ownship);
        Assert.Equal(70, MapOverlayRenderOrder.Labels);
    }
}
