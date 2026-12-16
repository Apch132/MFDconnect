using MFDConnect.Core.Aircraft;
using MFDConnect.Core.Navigation;
using MFDConnect.Shared;
using MFDConnect.Shared.Models.AircraftState;
using MFDConnect.Shared.Models.Mfd;
using MFDConnect.Shared.Models.Telemetry;
using MFDConnect.Shared.Presentation;

namespace MFDConnect.Core.Tests;

public sealed class SystemsPages0097Tests
{
    private static readonly DateTimeOffset T0 = new(2026, 7, 21, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public void ProductInfo_Is_0_9_7()
    {
        Assert.Equal("1.0.0", ProductInfo.Version);
    }

    [Fact]
    public void Fuel_FullProjection_PercentAndTanks()
    {
        var systems = CreateSystems(
            fuel: new AircraftFuel(
                TelemetryValue<double>.Current(40, T0),
                TelemetryValue<double>.Current(80, T0),
                TelemetryValue<double>.Current(240, T0),
                TelemetryValue<double>.Current(50, T0),
                TelemetryValue<double>.Current(0.6, T0),
                TelemetryValue<double>.Current(0.4, T0),
                TelemetryValue<double>.NeverReceived(),
                TelemetryValue<double>.NeverReceived(),
                TelemetryValue<double>.NeverReceived(),
                TelemetryValue<double>.NeverReceived(),
                TelemetryValue<double>.NeverReceived(),
                TelemetryValue<double>.NeverReceived(),
                TelemetryValue<int>.NeverReceived(),
                TelemetryValue<bool>.NeverReceived(),
                TelemetryValue<bool>.Unsupported()));

        var p = FuelSystemsProjector.Project(systems);
        Assert.Equal(SystemsFacetStatus.Available, p.Status);
        Assert.True(p.TotalQuantity.IsAvailable);
        Assert.Equal("40.0 gal", p.TotalQuantity.ValueText);
        Assert.True(p.PercentFull.IsAvailable);
        Assert.Equal(2, p.Tanks.Count);
        Assert.Contains(p.Tanks, t => t.Label == "LEFT MAIN");
        Assert.False(p.UsableQuantity.IsAvailable);
        Assert.False(p.TotalFlow.IsAvailable);
        Assert.False(p.Endurance.IsAvailable);
        Assert.DoesNotContain(p.OverviewRows, r => r.ValueText == "0" && !r.IsAvailable);
    }

    [Fact]
    public void Fuel_Partial_AndDerivedPercent_NoDivideByZero()
    {
        var systems = CreateSystems(
            fuel: new AircraftFuel(
                TelemetryValue<double>.Current(20, T0),
                TelemetryValue<double>.Current(0, T0),
                TelemetryValue<double>.NeverReceived(),
                TelemetryValue<double>.NeverReceived(),
                TelemetryValue<double>.NeverReceived(),
                TelemetryValue<double>.NeverReceived(),
                TelemetryValue<double>.NeverReceived(),
                TelemetryValue<double>.NeverReceived(),
                TelemetryValue<double>.NeverReceived(),
                TelemetryValue<double>.NeverReceived(),
                TelemetryValue<double>.NeverReceived(),
                TelemetryValue<double>.NeverReceived(),
                TelemetryValue<int>.NeverReceived(),
                TelemetryValue<bool>.NeverReceived(),
                TelemetryValue<bool>.Unsupported()));

        var p = FuelSystemsProjector.Project(systems);
        Assert.Equal(SystemsFacetStatus.Partial, p.Status);
        Assert.False(p.PercentFull.IsAvailable);

        var derived = CreateSystems(
            fuel: new AircraftFuel(
                TelemetryValue<double>.Current(25, T0),
                TelemetryValue<double>.Current(50, T0),
                TelemetryValue<double>.NeverReceived(),
                TelemetryValue<double>.NeverReceived(),
                TelemetryValue<double>.NeverReceived(),
                TelemetryValue<double>.NeverReceived(),
                TelemetryValue<double>.NeverReceived(),
                TelemetryValue<double>.NeverReceived(),
                TelemetryValue<double>.NeverReceived(),
                TelemetryValue<double>.NeverReceived(),
                TelemetryValue<double>.NeverReceived(),
                TelemetryValue<double>.NeverReceived(),
                TelemetryValue<int>.NeverReceived(),
                TelemetryValue<bool>.NeverReceived(),
                TelemetryValue<bool>.Unsupported()));
        var d = FuelSystemsProjector.Project(derived);
        Assert.True(d.PercentFull.IsAvailable);
        Assert.StartsWith("50.0", d.PercentFull.ValueText, StringComparison.Ordinal);
    }

    [Fact]
    public void Fuel_Endurance_OnlyWhenFlowValid()
    {
        var hours = SystemsAvailability.TryEnduranceHours(
            TelemetryValue<double>.Current(40, T0),
            TelemetryValue<double>.Current(10, T0));
        Assert.True(hours.HasValue);
        Assert.Equal(4.0, hours.Value);

        var zeroFlow = SystemsAvailability.TryEnduranceHours(
            TelemetryValue<double>.Current(40, T0),
            TelemetryValue<double>.Current(0, T0));
        Assert.False(zeroFlow.HasValue);

        var missing = SystemsAvailability.TryEnduranceHours(
            TelemetryValue<double>.Current(40, T0),
            TelemetryValue<double>.NeverReceived());
        Assert.False(missing.HasValue);
    }

    [Fact]
    public void Fuel_NullSystems_UnavailableNotZero()
    {
        var p = FuelSystemsProjector.Project(null);
        Assert.Equal(SystemsFacetStatus.Unavailable, p.Status);
        Assert.False(p.TotalQuantity.IsAvailable);
        Assert.NotEqual("0", p.TotalQuantity.ValueText);
        Assert.Empty(p.Tanks);
    }

    [Fact]
    public void Fuel_Stale_SynthesizesStale()
    {
        var systems = CreateSystems(
            fuel: new AircraftFuel(
                TelemetryValue<double>.Stale(40, T0),
                TelemetryValue<double>.Stale(80, T0),
                TelemetryValue<double>.Stale(240, T0),
                TelemetryValue<double>.Stale(50, T0),
                TelemetryValue<double>.NeverReceived(),
                TelemetryValue<double>.NeverReceived(),
                TelemetryValue<double>.NeverReceived(),
                TelemetryValue<double>.NeverReceived(),
                TelemetryValue<double>.NeverReceived(),
                TelemetryValue<double>.NeverReceived(),
                TelemetryValue<double>.NeverReceived(),
                TelemetryValue<double>.NeverReceived(),
                TelemetryValue<int>.NeverReceived(),
                TelemetryValue<bool>.NeverReceived(),
                TelemetryValue<bool>.Unsupported()));

        var p = FuelSystemsProjector.Project(systems);
        Assert.Equal(SystemsFacetStatus.Stale, p.Status);
    }

    [Fact]
    public void Electrical_Full_AndExternalSource()
    {
        var systems = CreateSystems(
            electrical: new AircraftElectrical(
                TelemetryValue<bool>.Current(true, T0),
                TelemetryValue<bool>.Current(true, T0),
                TelemetryValue<bool>.Current(true, T0),
                TelemetryValue<double>.Current(24.1, T0),
                TelemetryValue<double>.Current(28.0, T0),
                TelemetryValue<bool>.Current(true, T0),
                TelemetryValue<bool>.Current(true, T0),
                TelemetryValue<double>.Current(12.5, T0)));

        var p = ElectricalSystemsProjector.Project(systems);
        Assert.Equal(SystemsFacetStatus.Available, p.Status);
        Assert.True(p.MasterBattery.IsAvailable);
        Assert.True(p.BusVoltage.IsAvailable);
        Assert.True(p.CurrentLoad.IsAvailable);
        Assert.Equal("12.5 A", p.CurrentLoad.ValueText);
        Assert.Contains(p.Sources, s => s.Id == "external");
        Assert.NotEmpty(p.Buses);
    }

    [Fact]
    public void Electrical_DynamicBuses_PartialWithoutBusVoltage()
    {
        var systems = CreateSystems(
            electrical: new AircraftElectrical(
                TelemetryValue<bool>.Current(true, T0),
                TelemetryValue<bool>.NeverReceived(),
                TelemetryValue<bool>.NeverReceived(),
                TelemetryValue<double>.Current(24, T0),
                TelemetryValue<double>.NeverReceived(),
                TelemetryValue<bool>.NeverReceived(),
                TelemetryValue<bool>.NeverReceived(),
                TelemetryValue<double>.NeverReceived()));

        var p = ElectricalSystemsProjector.Project(systems);
        Assert.Equal(SystemsFacetStatus.Partial, p.Status);
        Assert.True(p.MasterBattery.IsAvailable);
        Assert.False(p.BusVoltage.IsAvailable);
    }

    [Fact]
    public void Hydraulics_WithPressure_AndWithoutHydraulics()
    {
        var with = CreateSystems(
            hydraulics: new AircraftSystemsHydraulics(
                TelemetryValue<double>.Current(1500, T0),
                TelemetryValue<double>.NeverReceived(),
                TelemetryValue<double>.NeverReceived(),
                TelemetryValue<double>.NeverReceived(),
                TelemetryValue<double>.Current(0.87, T0)));
        var p = HydraulicsSystemsProjector.Project(with);
        Assert.True(p.HasAnyCircuit);
        Assert.Single(p.Circuits);
        Assert.NotEqual(SystemsFacetStatus.Unavailable, p.Status);
        Assert.Contains(p.OverviewRows, r => r.Label == "LEVEL" && r.IsAvailable);
        Assert.Contains(p.StatusRows, r => r.Label == "RESERVOIR" && r.IsAvailable);
        Assert.Contains(p.Circuits[0].Rows, r => r.Label == "LEVEL" && r.IsAvailable);

        var none = CreateSystems(
            hydraulics: new AircraftSystemsHydraulics(
                TelemetryValue<double>.NeverReceived(),
                TelemetryValue<double>.NeverReceived(),
                TelemetryValue<double>.NeverReceived(),
                TelemetryValue<double>.NeverReceived(),
                TelemetryValue<double>.NeverReceived()));
        var empty = HydraulicsSystemsProjector.Project(none);
        Assert.Equal(SystemsFacetStatus.Unavailable, empty.Status);
        Assert.False(empty.HasAnyCircuit);
        Assert.Empty(empty.Circuits);
    }

    [Fact]
    public void Gear_PartialPositions_BrakesAndSpoilers()
    {
        var state = CreateAircraftState(
            CreateSystems(
                gear: new AircraftGearBrakes(
                    TelemetryValue<bool>.Current(true, T0),
                    TelemetryValue<double>.Current(1.0, T0),
                    TelemetryValue<double>.NeverReceived(),
                    TelemetryValue<double>.Current(0.95, T0),
                    TelemetryValue<bool>.Current(true, T0),
                    TelemetryValue<bool>.NeverReceived(),
                    TelemetryValue<double>.Current(0.4, T0),
                    TelemetryValue<double>.Current(0.6, T0)),
                dynamics: new AircraftDynamicsExtras(
                    TelemetryValue<double>.NeverReceived(),
                    TelemetryValue<double>.NeverReceived(),
                    TelemetryValue<double>.NeverReceived(),
                    TelemetryValue<double>.NeverReceived(),
                    TelemetryValue<double>.NeverReceived(),
                    TelemetryValue<double>.Current(0.25, T0))),
            surface: TelemetryValue<AircraftSurfaceState>.Current(AircraftSurfaceState.OnGround, T0));

        var p = GearSystemsProjector.Project(state);
        Assert.NotEqual(SystemsFacetStatus.Unavailable, p.Status);
        Assert.Equal(2, p.Legs.Count);
        Assert.True(p.ParkingBrake.IsAvailable);
        Assert.True(p.BrakeLeft.IsAvailable);
        Assert.True(p.BrakeRight.IsAvailable);
        Assert.Equal("40%", p.BrakeLeft.ValueText);
        Assert.Equal("60%", p.BrakeRight.ValueText);
        // The two-column BRAKES page consumes this order directly.
        Assert.Equal(p.BrakeLeft, p.BrakeRows[0]);
        Assert.Equal(p.BrakeRight, p.BrakeRows[1]);
        Assert.Equal(p.ParkingBrake, p.BrakeRows[2]);
        Assert.False(p.GearWarning.IsAvailable);
        Assert.True(p.Spoilers.IsAvailable);
        Assert.Equal("GND", p.OnGround.ValueText);
        Assert.Equal("ALL DOWN", p.GlobalState.ValueText);
    }

    [Fact]
    public void Brake_rows_keep_left_right_order_when_unavailable()
    {
        var p = GearSystemsProjector.Project(null);
        Assert.Equal("BRAKE L", p.BrakeRows[0].Label);
        Assert.Equal("BRAKE R", p.BrakeRows[1].Label);
        Assert.Equal("PARKING BRK", p.BrakeRows[2].Label);
        Assert.False(p.BrakeRows[0].IsAvailable);
        Assert.False(p.BrakeRows[1].IsAvailable);
    }

    [Fact]
    public void Navigation_FourSystemsPages_HomeBack_NoHid()
    {
        var catalog = new MfdPageActionCatalog();
        foreach (var key in new[] { MfdPageKey.Fuel, MfdPageKey.Electrical, MfdPageKey.Hydraulics, MfdPageKey.Gear })
        {
            var surface = catalog.ForPage(key);
            Assert.NotNull(surface);
            surface!.EnsureHardwareFree();
        }

        Assert.True(catalog.TryResolveFunction(MfdNavigationFunctionIds.PageFuel, out var fuel));
        Assert.Equal(MfdPageKey.Fuel, fuel.Page);
        Assert.True(catalog.TryResolveFunction(MfdNavigationFunctionIds.PageElectrical, out var elec));
        Assert.Equal(MfdPageKey.Electrical, elec.Page);
        Assert.True(catalog.TryResolveFunction(MfdNavigationFunctionIds.PageHydraulics, out var hyd));
        Assert.Equal(MfdPageKey.Hydraulics, hyd.Page);
        Assert.True(catalog.TryResolveFunction(MfdNavigationFunctionIds.PageGear, out var gear));
        Assert.Equal(MfdPageKey.Gear, gear.Page);

        Assert.True(catalog.TryResolveFunction(MfdNavigationFunctionIds.Home, out var home));
        Assert.Equal(MfdNavigationIntentKind.GoHome, home.Kind);
        Assert.True(catalog.TryResolveFunction(MfdNavigationFunctionIds.Back, out var back));
        Assert.Equal(MfdNavigationIntentKind.GoBack, back.Kind);

        Assert.True(catalog.TryResolveFunction(MfdNavigationFunctionIds.FuelTanks, out var tanks));
        Assert.Equal(MfdNavigationIntentKind.InvokePageAction, tanks.Kind);
        Assert.Equal(FuelSystemsActionIds.Tanks, tanks.ActionId);

        Assert.False(catalog.TryResolveFunction("carrierace.button.right1", out _));
    }

    private static AircraftSystems CreateSystems(
        AircraftFuel? fuel = null,
        AircraftElectrical? electrical = null,
        AircraftSystemsHydraulics? hydraulics = null,
        AircraftGearBrakes? gear = null,
        AircraftDynamicsExtras? dynamics = null) =>
        new(
            Fuel: fuel ?? EmptyFuel(),
            Electrical: electrical ?? EmptyElectrical(),
            Hydraulics: hydraulics ?? EmptyHydraulics(),
            GearBrakes: gear ?? EmptyGear(),
            Autopilot: new AircraftAutopilot(
                TelemetryValue<bool>.NeverReceived(),
                TelemetryValue<bool>.NeverReceived(),
                TelemetryValue<bool>.NeverReceived(),
                TelemetryValue<double>.NeverReceived(),
                TelemetryValue<bool>.NeverReceived(),
                TelemetryValue<double>.NeverReceived(),
                TelemetryValue<bool>.NeverReceived(),
                TelemetryValue<bool>.NeverReceived(),
                TelemetryValue<bool>.NeverReceived(),
                TelemetryValue<double>.NeverReceived(),
                TelemetryValue<bool>.NeverReceived(),
                TelemetryValue<double>.NeverReceived(),
                TelemetryValue<bool>.NeverReceived(),
                TelemetryValue<bool>.NeverReceived(),
                TelemetryValue<bool>.NeverReceived()),
            Radios: new AircraftRadios(
                TelemetryValue<double>.NeverReceived(),
                TelemetryValue<double>.NeverReceived(),
                TelemetryValue<double>.NeverReceived(),
                TelemetryValue<int>.NeverReceived(),
                TelemetryValue<string>.NeverReceived(),
                TelemetryValue<double>.NeverReceived(),
                TelemetryValue<double>.NeverReceived(),
                TelemetryValue<double>.NeverReceived(),
                TelemetryValue<double>.NeverReceived(),
                TelemetryValue<double>.NeverReceived(),
                TelemetryValue<double>.NeverReceived(),
                TelemetryValue<double>.NeverReceived(),
                TelemetryValue<int>.NeverReceived(),
                TelemetryValue<double>.NeverReceived(),
                TelemetryValue<double>.NeverReceived(),
                TelemetryValue<double>.NeverReceived(),
                TelemetryValue<double>.NeverReceived(),
                TelemetryValue<double>.NeverReceived(),
                TelemetryValue<double>.NeverReceived()),
            Lighting: new AircraftLighting(
                TelemetryValue<bool>.NeverReceived(),
                TelemetryValue<bool>.NeverReceived(),
                TelemetryValue<bool>.NeverReceived(),
                TelemetryValue<bool>.NeverReceived(),
                TelemetryValue<bool>.NeverReceived(),
                TelemetryValue<bool>.NeverReceived()),
            Weight: new AircraftWeightBalance(
                TelemetryValue<double>.NeverReceived(),
                TelemetryValue<double>.NeverReceived(),
                TelemetryValue<double>.NeverReceived(),
                TelemetryValue<double>.NeverReceived()),
            Simulator: new AircraftSimulatorStatus(
                TelemetryValue<double>.NeverReceived(),
                TelemetryValue<bool>.NeverReceived(),
                TelemetryValue<bool>.NeverReceived(),
                TelemetryValue<int>.NeverReceived()),
            Ground: new AircraftGroundOperations(
                TelemetryValue<bool>.NeverReceived(),
                TelemetryValue<bool>.NeverReceived(),
                TelemetryValue<double>.NeverReceived(),
                TelemetryValue<bool>.NeverReceived()),
            Dynamics: dynamics ?? new AircraftDynamicsExtras(
                TelemetryValue<double>.NeverReceived(),
                TelemetryValue<double>.NeverReceived(),
                TelemetryValue<double>.NeverReceived(),
                TelemetryValue<double>.NeverReceived(),
                TelemetryValue<double>.NeverReceived(),
                TelemetryValue<double>.NeverReceived()));

    private static AircraftState CreateAircraftState(
        AircraftSystems systems,
        TelemetryValue<AircraftSurfaceState> surface) =>
        new(
            Metadata: new AircraftStateMetadata(1, T0, T0, T0, 10),
            Meta: new AircraftStateMeta(
                SimulatorConnectionState.Connected,
                AircraftStateAvailability.Partial,
                AircraftDegradationLevel.None),
            Identity: new AircraftIdentity(
                TelemetryValue<string>.Current("Title", T0),
                TelemetryValue<string>.Current("C172", T0),
                TelemetryValue<string>.Current("N1", T0),
                TelemetryValue<bool>.Current(false, T0)),
            Time: new AircraftTime(
                TelemetryValue<DateTimeOffset>.Unsupported(),
                TelemetryValue<DateTimeOffset>.Unsupported()),
            Attitude: new AircraftAttitude(
                TelemetryValue<double>.Current(0, T0),
                TelemetryValue<double>.Current(0, T0),
                TelemetryValue<double>.Current(0, T0),
                TelemetryValue<double>.Current(0, T0)),
            Position: new AircraftPosition(
                TelemetryValue<double>.Current(0, T0),
                TelemetryValue<double>.Current(0, T0),
                TelemetryValue<double>.Current(0, T0)),
            Speeds: new AircraftSpeedGroup(
                TelemetryValue<double>.Current(0, T0),
                TelemetryValue<double>.Current(0, T0),
                TelemetryValue<double>.Current(0, T0),
                TelemetryValue<double>.Current(0, T0)),
            Altitude: new AircraftAltitudeGroup(
                TelemetryValue<double>.Current(0, T0),
                TelemetryValue<double>.Current(0, T0),
                TelemetryValue<double>.NeverReceived()),
            Environment: new AircraftEnvironmentGroup(
                TelemetryValue<double>.Current(0, T0),
                TelemetryValue<double>.Current(0, T0),
                TelemetryValue<double>.Current(0, T0),
                TelemetryValue<double>.Current(1013, T0)),
            FlightPhase: new AircraftPhase(surface),
            Engines: new AircraftEngines(
                TelemetryValue<int>.Current(1, T0),
                [TelemetryValue<double>.Current(0, T0)],
                EngineGroupLabel: "test"),
            FlightControls: new AircraftFlightControls(
                TelemetryValue<double>.Current(0, T0),
                TelemetryValue<double>.Current(0, T0),
                TelemetryValue<double>.Current(0, T0),
                TelemetryValue<double>.Current(0, T0)),
            Navigation: new AircraftNavigation(
                TelemetryValue<string>.NeverReceived(),
                TelemetryValue<double>.NeverReceived(),
                TelemetryValue<string>.Unsupported()),
            Systems: systems);

    private static AircraftFuel EmptyFuel() => new(
        TelemetryValue<double>.NeverReceived(),
        TelemetryValue<double>.NeverReceived(),
        TelemetryValue<double>.NeverReceived(),
        TelemetryValue<double>.NeverReceived(),
        TelemetryValue<double>.NeverReceived(),
        TelemetryValue<double>.NeverReceived(),
        TelemetryValue<double>.NeverReceived(),
        TelemetryValue<double>.NeverReceived(),
        TelemetryValue<double>.NeverReceived(),
        TelemetryValue<double>.NeverReceived(),
        TelemetryValue<double>.NeverReceived(),
        TelemetryValue<double>.NeverReceived(),
        TelemetryValue<int>.NeverReceived(),
        TelemetryValue<bool>.NeverReceived(),
        TelemetryValue<bool>.Unsupported());

    private static AircraftElectrical EmptyElectrical() => new(
        TelemetryValue<bool>.NeverReceived(),
        TelemetryValue<bool>.NeverReceived(),
        TelemetryValue<bool>.NeverReceived(),
        TelemetryValue<double>.NeverReceived(),
        TelemetryValue<double>.NeverReceived(),
        TelemetryValue<bool>.NeverReceived(),
        TelemetryValue<bool>.NeverReceived(),
        TelemetryValue<double>.NeverReceived());

    private static AircraftSystemsHydraulics EmptyHydraulics() => new(
        TelemetryValue<double>.NeverReceived(),
        TelemetryValue<double>.NeverReceived(),
        TelemetryValue<double>.NeverReceived(),
        TelemetryValue<double>.NeverReceived(),
        TelemetryValue<double>.NeverReceived());

    private static AircraftGearBrakes EmptyGear() => new(
        TelemetryValue<bool>.NeverReceived(),
        TelemetryValue<double>.NeverReceived(),
        TelemetryValue<double>.NeverReceived(),
        TelemetryValue<double>.NeverReceived(),
        TelemetryValue<bool>.NeverReceived(),
        TelemetryValue<bool>.NeverReceived(),
        TelemetryValue<double>.NeverReceived(),
        TelemetryValue<double>.NeverReceived());
}
