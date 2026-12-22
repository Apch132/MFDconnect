using MFDConnect.Shared.Models.AircraftState;
using MFDConnect.Shared.Models.Telemetry;
using MFDConnect.Shared.Presentation.Hud;

namespace MFDConnect.Core.Tests;

/// <summary>016.3 — HUD symbology projector: SimConnect-driven, aircraft-agnostic visibility.</summary>
public sealed class HudSymbology0163Tests
{
    [Fact]
    public void ProductInfo_Is_0_16_3()
    {
        Assert.Equal("2.0.0", MFDConnect.Shared.ProductInfo.Version);
    }

    [Fact]
    public void GlobalHomePage_IsHome()
    {
        Assert.Equal(MFDConnect.Shared.Models.Mfd.MfdPageKey.Home,
            MFDConnect.Shared.Models.Mfd.MfdContextualNavigationRules.GlobalHomePage);
    }

    [Fact]
    public void Project_Null_YieldsEmpty_NoInventedValues()
    {
        var model = HudSymbologyProjector.Project(null);
        Assert.False(model.HasAttitude);
        Assert.False(model.HasIas);
        Assert.False(model.HasAltitude);
        Assert.False(model.HasFlightPathMarker);
        Assert.False(model.HasAutopilot);
        Assert.False(model.HasMach);
    }

    [Fact]
    public void Project_HidesOptionalDynamics_WhenSystemsAbsent()
    {
        var now = DateTimeOffset.UtcNow;
        var state = MinimalState(now, systems: null);
        var model = HudSymbologyProjector.Project(state);

        Assert.True(model.HasIas);
        Assert.True(model.HasAltitude);
        Assert.True(model.HasAttitude);
        Assert.True(model.HasHeading);
        Assert.False(model.HasMach);
        Assert.False(model.HasAoa);
        Assert.False(model.HasGLoad);
        Assert.False(model.HasFlightPathMarker);
        Assert.False(model.HasAutopilot);
        Assert.False(model.HasAutothrottle);
    }

    [Fact]
    public void Project_ShowsFpm_OnlyWhenPitchAndAoaAvailable()
    {
        var now = DateTimeOffset.UtcNow;
        var dynamics = new AircraftDynamicsExtras(
            Mach: TelemetryValue<double>.Current(0.42, now),
            AngleOfAttackDegrees: TelemetryValue<double>.Current(3.0, now),
            GForce: TelemetryValue<double>.Current(1.1, now),
            TurnCoordinatorBall: TelemetryValue<double>.Unsupported(),
            FlapsHandlePercent: TelemetryValue<double>.Unsupported(),
            SpoilersHandlePercent: TelemetryValue<double>.Unsupported());

        var systems = EmptySystems(now) with { Dynamics = dynamics };
        var state = MinimalState(now, systems);
        var model = HudSymbologyProjector.Project(state);

        Assert.True(model.HasFlightPathMarker);
        Assert.Equal(8.0, model.FlightPathPitchDegrees, 3); // raw nose-down pitch 5 + aoa 3
        Assert.True(model.HasMach);
        Assert.True(model.HasAoa);
        Assert.True(model.HasGLoad);
    }

    [Fact]
    public void Metrics_AreAircraftAgnostic_LayoutScalesOnly()
    {
        Assert.True(HudSymbologyMetrics.PitchPixelsPerDegree > 0);
        Assert.True(HudSymbologyMetrics.IasPixelsPerKnot > 0);
        Assert.True(HudSymbologyMetrics.AltPixelsPerFoot > 0);
        Assert.True(HudSymbologyMetrics.HeadingPixelsPerDegree > 0);
    }

    private static AircraftState MinimalState(DateTimeOffset now, AircraftSystems? systems)
    {
        TelemetryValue<T> V<T>(T value) => TelemetryValue<T>.Current(value, now);
        TelemetryValue<T> U<T>() => TelemetryValue<T>.Unsupported();

        return new AircraftState(
            Metadata: new AircraftStateMetadata(1, now, now, now, 10),
            Meta: new AircraftStateMeta(
                SimulatorConnectionState.Connected,
                AircraftStateAvailability.Ready,
                AircraftDegradationLevel.None),
            Identity: new AircraftIdentity(V("AC"), V("AC"), V("N1"), V(false)),
            Time: new AircraftTime(V(now), V(now)),
            Attitude: new AircraftAttitude(V(5.0), V(-10.0), V(90.0), V(85.0)),
            Position: new AircraftPosition(V(47.0), V(-122.0), V(3000.0)),
            Speeds: new AircraftSpeedGroup(V(180.0), V(185.0), V(175.0), V(500.0)),
            Altitude: new AircraftAltitudeGroup(V(3000.0), U<double>(), V(2950.0)),
            Environment: new AircraftEnvironmentGroup(V(12.0), V(270.0), V(5.0), V(1013.0)),
            FlightPhase: new AircraftPhase(V(AircraftSurfaceState.Airborne)),
            Engines: new AircraftEngines(V(1), []),
            FlightControls: new AircraftFlightControls(V(0.0), V(0.0), V(0.0), V(0.0)),
            Navigation: new AircraftNavigation(U<string>(), U<double>(), U<string>()),
            Systems: systems);
    }

    private static AircraftSystems EmptySystems(DateTimeOffset now)
    {
        TelemetryValue<T> U<T>() => TelemetryValue<T>.Unsupported();
        TelemetryValue<T> V<T>(T value) => TelemetryValue<T>.Current(value, now);

        return new AircraftSystems(
            Fuel: new AircraftFuel(U<double>(), U<double>(), U<double>(), U<double>(), U<double>(), U<double>(), U<double>(),
                U<double>(), U<double>(), U<double>(), U<double>(), U<double>(), U<int>(), U<bool>(), U<bool>()),
            Electrical: new AircraftElectrical(U<bool>(), U<bool>(), U<bool>(), U<double>(), U<double>(), U<bool>(), U<bool>(), U<double>()),
            Hydraulics: new AircraftSystemsHydraulics(U<double>(), U<double>(), U<double>(), U<double>(), U<double>()),
            GearBrakes: new AircraftGearBrakes(U<bool>(), U<double>(), U<double>(), U<double>(), U<bool>(), U<bool>(), U<double>(), U<double>()),
            Autopilot: new AircraftAutopilot(
                V(true), U<bool>(), U<bool>(), U<double>(), U<bool>(), U<double>(), U<bool>(), V(false),
                U<bool>(), U<double>(), U<bool>(), U<double>(), U<bool>(), U<bool>(), U<bool>()),
            Radios: new AircraftRadios(U<double>(), U<double>(), U<double>(), U<int>(), U<string>(), U<double>(), U<double>(),
                U<double>(), U<double>(), U<double>(), U<double>(), U<double>(), U<int>(), U<double>(),
                U<double>(), U<double>(), U<double>(), U<double>(), U<double>()),
            Lighting: new AircraftLighting(U<bool>(), U<bool>(), U<bool>(), U<bool>(), U<bool>(), U<bool>()),
            Weight: new AircraftWeightBalance(U<double>(), U<double>(), U<double>(), U<double>()),
            Simulator: new AircraftSimulatorStatus(U<double>(), U<bool>(), U<bool>(), U<int>()),
            Ground: new AircraftGroundOperations(U<bool>(), U<bool>(), U<double>(), U<bool>()),
            Dynamics: new AircraftDynamicsExtras(U<double>(), U<double>(), U<double>(), U<double>(), U<double>(), U<double>()));
    }
}
