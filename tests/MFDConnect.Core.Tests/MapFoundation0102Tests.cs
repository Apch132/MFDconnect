using System.Collections.Immutable;
using MFDConnect.Core.DependencyInjection;
using MFDConnect.Core.Map;
using MFDConnect.Core.Navigation;
using MFDConnect.Shared;
using MFDConnect.Shared.Contracts;
using MFDConnect.Shared.Models.AircraftState;
using MFDConnect.Shared.Models.Map;
using MFDConnect.Shared.Models.Mfd;
using MFDConnect.Shared.Models.Telemetry;
using Microsoft.Extensions.DependencyInjection;

namespace MFDConnect.Core.Tests;

public sealed class MapFoundation0102Tests
{
    private static readonly DateTimeOffset T0 = DateTimeOffset.Parse("2026-07-21T12:00:00Z");

    [Fact]
    public void ProductInfo_Is_0_10_2()
    {
        Assert.Equal("1.0.0", ProductInfo.Version);
    }

    [Fact]
    public void ProjectionService_IsRegistered()
    {
        var services = new ServiceCollection();
        services.AddMfdCore();
        using var provider = services.BuildServiceProvider();
        var projection = provider.GetRequiredService<IMapProjectionService>();
        Assert.IsType<MapProjectionService>(projection);
        Assert.Equal(MapProjectionService.UnavailableZoom, projection.DefaultCamera.Zoom);
    }

    [Fact]
    public void Project_NullState_ReportsUnavailable()
    {
        var projection = new MapProjectionService();
        var snapshot = projection.Project(null);
        Assert.False(snapshot.Ownship.IsAvailable);
        Assert.Equal("No AircraftState", snapshot.StatusLabel);
        Assert.True(snapshot.Camera.FollowOwnship);
    }

    [Fact]
    public void Project_WithPosition_CentersOnOwnship()
    {
        var projection = new MapProjectionService();
        var state = CreateState(lat: 48.8566, lon: 2.3522, heading: 90);
        var snapshot = projection.Project(state);

        Assert.True(snapshot.Ownship.IsAvailable);
        Assert.Equal(48.8566, snapshot.Ownship.LatitudeDegrees, 5);
        Assert.Equal(2.3522, snapshot.Ownship.LongitudeDegrees, 5);
        Assert.Equal(90, snapshot.Ownship.HeadingTrueDegrees);
        Assert.Equal(48.8566, snapshot.Camera.CenterLatitudeDegrees, 5);
        Assert.Equal(MapProjectionService.DefaultZoom, snapshot.Camera.Zoom);
        Assert.Equal("Ownship available", snapshot.StatusLabel);
        Assert.Equal(7, snapshot.Sequence);
    }

    [Fact]
    public void Project_MissingPosition_DoesNotInventCoordinates()
    {
        var projection = new MapProjectionService();
        var state = CreateState(lat: null, lon: null, heading: 12);
        var snapshot = projection.Project(state);

        Assert.False(snapshot.Ownship.IsAvailable);
        Assert.Equal(0, snapshot.Ownship.LatitudeDegrees);
        Assert.Equal(0, snapshot.Ownship.LongitudeDegrees);
        Assert.Equal(12, snapshot.Ownship.HeadingTrueDegrees);
        Assert.Equal("Position unavailable", snapshot.StatusLabel);
    }

    [Fact]
    public void FutureOverlayContracts_Exist_ButAreNotImplemented()
    {
        Assert.True(typeof(IHsiMapOverlayContract).IsInterface);
        Assert.True(typeof(IFuelRangeMapOverlayContract).IsInterface);
        Assert.True(typeof(IWeatherRadarMapOverlayContract).IsInterface);
        Assert.True(typeof(ITrafficMapOverlayContract).IsInterface);
        Assert.True(typeof(IFlightPlanMapOverlayContract).IsInterface);
        Assert.True(typeof(IWaypointMapOverlayContract).IsInterface);
        Assert.True(typeof(IAirspaceMapOverlayContract).IsInterface);
        Assert.True(typeof(IAirportMapOverlayContract).IsInterface);
        Assert.True(typeof(IUserLayerMapOverlayContract).IsInterface);
    }

    [Fact]
    public void ActionCatalog_IncludesMap_AndPageMapIntent()
    {
        var catalog = new MfdPageActionCatalog();
        var surface = Assert.Single(catalog.Surfaces, s => s.Page == MfdPageKey.Map);
        Assert.Contains(surface.Actions, a => a.ActionId == MapActionIds.Reload);
        Assert.True(catalog.TryResolveFunction(MfdNavigationFunctionIds.PageMap, out var intent));
        Assert.Equal(MfdNavigationIntentKind.NavigatePage, intent.Kind);
        Assert.Equal(MfdPageKey.Map, intent.Page);
    }

    private static AircraftState CreateState(double? lat, double? lon, double? heading)
    {
        return new AircraftState(
            Metadata: new AircraftStateMetadata(7, T0, T0, T0, 10),
            Meta: new AircraftStateMeta(
                SimulatorConnectionState.Connected,
                AircraftStateAvailability.Partial,
                AircraftDegradationLevel.None),
            Identity: new AircraftIdentity(
                TelemetryValue<string>.Current("MAP", T0),
                TelemetryValue<string>.Current("MAP", T0),
                TelemetryValue<string>.Current("N1", T0),
                TelemetryValue<bool>.Current(false, T0)),
            Time: new AircraftTime(
                TelemetryValue<DateTimeOffset>.NeverReceived(),
                TelemetryValue<DateTimeOffset>.NeverReceived()),
            Attitude: new AircraftAttitude(D(0), D(0), Opt(heading), Opt(heading)),
            Position: new AircraftPosition(Opt(lat), Opt(lon), D(0)),
            Speeds: new AircraftSpeedGroup(D(0), D(0), D(0), D(0)),
            Altitude: new AircraftAltitudeGroup(D(0), D(0), D(0)),
            Environment: new AircraftEnvironmentGroup(D(0), D(0), D(0), D(0)),
            FlightPhase: new AircraftPhase(
                TelemetryValue<AircraftSurfaceState>.Current(AircraftSurfaceState.Airborne, T0)),
            Engines: new AircraftEngines(
                TelemetryValue<int>.Current(1, T0),
                ImmutableArray.Create(D(0.5))),
            FlightControls: new AircraftFlightControls(D(0), D(0), D(0), D(0)),
            Navigation: new AircraftNavigation(
                TelemetryValue<string>.NeverReceived(),
                TelemetryValue<double>.NeverReceived(),
                TelemetryValue<string>.NeverReceived()));
    }

    private static TelemetryValue<double> D(double v) => TelemetryValue<double>.Current(v, T0);

    private static TelemetryValue<double> Opt(double? v) =>
        v is { } x ? TelemetryValue<double>.Current(x, T0) : TelemetryValue<double>.NeverReceived();
}
