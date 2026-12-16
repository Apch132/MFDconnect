using MFDConnect.Core.Aircraft;
using MFDConnect.Core.SimConnectCatalog;
using MFDConnect.Shared;
using MFDConnect.Shared.Models.AircraftState;
using MFDConnect.Shared.Models.Mfd;
using MFDConnect.Shared.Models.SimConnectCatalog;
using MFDConnect.Shared.Models.Telemetry;
using MFDConnect.Shared.Presentation;

namespace MFDConnect.Core.Tests;

public sealed class SimStatus0096Tests
{
    private static readonly DateTimeOffset T0 = new(2026, 7, 21, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public void ProductInfo_Is_0_9_6()
    {
        Assert.Equal("1.0.0", ProductInfo.Version);
    }

    [Fact]
    public void CountAvailability_BucketsStatuses()
    {
        var tracker = new SimVarAvailabilityTracker();
        tracker.ObserveReceived(SimVarIds.IndicatedAltitude, "INDICATED ALTITUDE", T0);
        tracker.ObserveUnsupported(SimVarIds.TransponderCode, "TRANSPONDER CODE:1", T0);
        tracker.ObserveTimedOut(SimVarIds.ComActiveFrequency, "COM ACTIVE FREQUENCY:1", T0);
        tracker.ObserveFaulted(SimVarIds.FuelTotalQuantity, "FUEL TOTAL QUANTITY", T0, "id=fuel.total · fault");
        tracker.ObserveStale(SimVarIds.AmbientTemperature, "AMBIENT TEMPERATURE", T0);

        var counts = SimStatusProjector.CountAvailability(tracker.Snapshot);
        Assert.Equal(1, counts.Available);
        Assert.Equal(1, counts.Unsupported);
        Assert.Equal(1, counts.TimedOut);
        Assert.Equal(1, counts.Faulted);
        Assert.Equal(1, counts.Stale);
        Assert.Equal(3, counts.Partial);
        Assert.Equal(5, counts.Total);
    }

    [Fact]
    public void SystemsFacetSummary_DoesNotTreatMissingAsZero()
    {
        var snapshot = CreateSnapshotWithSystems(includeFuel: false, includeElectrical: true);
        var state = AircraftStateProjector.Project(snapshot, SimulatorConnectionState.Connected, T0);

        Assert.Equal("Unavailable", SimStatusProjector.SystemsFacetSummary(state, "Fuel"));
        Assert.Equal("Partial", SimStatusProjector.SystemsFacetSummary(state, "Electrical"));
        Assert.Equal("Unavailable", SimStatusProjector.SystemsFacetSummary(null, "Fuel"));
    }

    [Fact]
    public void DetectAircraftChange_AndStaleIdentity()
    {
        Assert.False(SimStatusProjector.DetectAircraftChange(null, null, "A", "N1"));
        Assert.True(SimStatusProjector.DetectAircraftChange("A", "N1", "B", "N1"));
        Assert.True(SimStatusProjector.DetectAircraftChange("A", "N1", "A", "N2"));
        Assert.False(SimStatusProjector.DetectAircraftChange("A", "N1", "A", "N1"));
    }

    [Fact]
    public void GroupSyntheticStatus_UsesCapabilitySets()
    {
        var caps = new AircraftCapabilitySnapshot(
            AircraftTitle: "C172",
            AtcId: "N123",
            EngineCount: 1,
            EngineType: 0,
            FuelTankCount: 2,
            ElectricalCircuitCount: null,
            PayloadStationCount: 0,
            AvailableGroups: new HashSet<SimVarFunctionalGroup> { SimVarFunctionalGroup.Fuel },
            PartialGroups: new HashSet<SimVarFunctionalGroup> { SimVarFunctionalGroup.Radios },
            ObservedAtUtc: T0);

        Assert.Equal("Available", SimStatusProjector.GroupSyntheticStatus(SimVarFunctionalGroup.Fuel, caps));
        Assert.Equal("Partial", SimStatusProjector.GroupSyntheticStatus(SimVarFunctionalGroup.Radios, caps));
        Assert.Equal("Unsupported", SimStatusProjector.GroupSyntheticStatus(SimVarFunctionalGroup.Glider, caps));
    }

    [Fact]
    public void FormatEngineType_IsHonest()
    {
        Assert.Equal(TelemetryDisplay.Placeholder, SimStatusProjector.FormatEngineType(null));
        Assert.Equal("Piston", SimStatusProjector.FormatEngineType(0));
        Assert.Equal("Jet", SimStatusProjector.FormatEngineType(1));
    }

    [Fact]
    public void InfoActions_AreHardwareFree()
    {
        var catalog = new Navigation.MfdPageActionCatalog();
        var surface = catalog.ForPage(MfdPageKey.Info);
        Assert.NotNull(surface);
        surface!.EnsureHardwareFree();

        Assert.True(catalog.TryResolveFunction(MfdNavigationFunctionIds.PageInfo, out var nav));
        Assert.Equal(MfdNavigationIntentKind.NavigatePage, nav.Kind);
        Assert.Equal(MfdPageKey.Info, nav.Page);

        Assert.True(catalog.TryResolveFunction(MfdNavigationFunctionIds.InfoOverview, out var overview));
        Assert.Equal(MfdNavigationIntentKind.InvokePageAction, overview.Kind);
        Assert.Equal(SimStatusActionIds.Overview, overview.ActionId);

        Assert.False(catalog.TryResolveFunction("carrierace.button.left3", out _));
    }

    private static AircraftStateSnapshot CreateSnapshotWithSystems(bool includeFuel, bool includeElectrical)
    {
        TelemetryValue<double> Fuel(double v) =>
            includeFuel ? TelemetryValue<double>.Current(v, T0) : TelemetryValue<double>.NeverReceived();

        TelemetryValue<bool> ElecBool(bool v) =>
            includeElectrical ? TelemetryValue<bool>.Current(v, T0) : TelemetryValue<bool>.NeverReceived();

        TelemetryValue<double> ElecDouble(double v) =>
            includeElectrical ? TelemetryValue<double>.Current(v, T0) : TelemetryValue<double>.NeverReceived();

        return new AircraftStateSnapshot(
            Metadata: new TelemetrySnapshotMetadata(1, T0, T0, 10),
            Session: new SimulatorSessionIdentity(
                TelemetryValue<string>.Current("Title", T0),
                TelemetryValue<string>.Current("C172", T0),
                TelemetryValue<string>.Current("N123", T0),
                TelemetryValue<bool>.Current(false, T0)),
            Time: new SimulatorTimeData(
                TelemetryValue<DateTimeOffset>.Unsupported(),
                TelemetryValue<DateTimeOffset>.Unsupported()),
            Position: new AircraftPositionOrientation(
                TelemetryValue<double>.Current(48, T0),
                TelemetryValue<double>.Current(2, T0),
                TelemetryValue<double>.Current(1000, T0),
                TelemetryValue<double>.Current(0, T0),
                TelemetryValue<double>.Current(0, T0),
                TelemetryValue<double>.Current(90, T0),
                TelemetryValue<double>.Current(90, T0)),
            Speeds: new AircraftSpeeds(
                TelemetryValue<double>.Current(80, T0),
                TelemetryValue<double>.Current(82, T0),
                TelemetryValue<double>.Current(78, T0),
                TelemetryValue<double>.Current(0, T0)),
            Altitude: new AircraftAltitude(
                TelemetryValue<double>.Current(1000, T0),
                TelemetryValue<double>.Current(50, T0),
                TelemetryValue<double>.NeverReceived()),
            Environment: new AircraftEnvironment(
                TelemetryValue<double>.Current(5, T0),
                TelemetryValue<double>.Current(180, T0),
                TelemetryValue<double>.Current(15, T0),
                TelemetryValue<double>.Current(1013, T0)),
            FlightPhase: new AircraftFlightPhase(
                TelemetryValue<AircraftSurfaceState>.Current(AircraftSurfaceState.OnGround, T0)),
            Engines: new AircraftEnginesGeneric(
                TelemetryValue<int>.Current(1, T0),
                [TelemetryValue<double>.Current(0.4, T0)],
                [TelemetryValue<bool>.Current(true, T0)],
                [TelemetryValue<double>.Current(0.5, T0)],
                "engine-kernel:piston"),
            FlightControls: new AircraftFlightControlsGeneric(
                TelemetryValue<double>.Current(0, T0),
                TelemetryValue<double>.Current(0, T0),
                TelemetryValue<double>.Current(0, T0),
                TelemetryValue<double>.Current(0, T0)),
            Navigation: new AircraftBasicNavigation(
                TelemetryValue<string>.NeverReceived(),
                TelemetryValue<double>.NeverReceived(),
                TelemetryValue<string>.Unsupported()),
            Systems: new AircraftSystemsState(
                Fuel: new AircraftFuelSystems(
                    Fuel(40), Fuel(80), Fuel(240), Fuel(50),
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
                    TelemetryValue<bool>.Unsupported()),
                Electrical: new AircraftElectricalSystems(
                    ElecBool(true),
                    TelemetryValue<bool>.NeverReceived(),
                    TelemetryValue<bool>.NeverReceived(),
                    ElecDouble(24),
                    TelemetryValue<double>.NeverReceived(),
                    TelemetryValue<bool>.NeverReceived(),
                    TelemetryValue<bool>.NeverReceived(),
                    TelemetryValue<double>.NeverReceived()),
                Systems: new AircraftHydraulicPressurizationSystems(
                    TelemetryValue<double>.NeverReceived(),
                    TelemetryValue<double>.NeverReceived(),
                    TelemetryValue<double>.NeverReceived(),
                    TelemetryValue<double>.NeverReceived(),
                    TelemetryValue<double>.NeverReceived()),
                GearBrakes: new AircraftGearBrakesSystems(
                    TelemetryValue<bool>.NeverReceived(),
                    TelemetryValue<double>.NeverReceived(),
                    TelemetryValue<double>.NeverReceived(),
                    TelemetryValue<double>.NeverReceived(),
                    TelemetryValue<bool>.NeverReceived(),
                    TelemetryValue<bool>.NeverReceived(),
                    TelemetryValue<double>.NeverReceived(),
                    TelemetryValue<double>.NeverReceived()),
                Autopilot: new AircraftAutopilotSystems(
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
                Radios: new AircraftRadioSystems(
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
                Lighting: new AircraftLightingSystems(
                    TelemetryValue<bool>.NeverReceived(),
                    TelemetryValue<bool>.NeverReceived(),
                    TelemetryValue<bool>.NeverReceived(),
                    TelemetryValue<bool>.NeverReceived(),
                    TelemetryValue<bool>.NeverReceived(),
                    TelemetryValue<bool>.NeverReceived()),
                Weight: new AircraftWeightBalanceSystems(
                    TelemetryValue<double>.NeverReceived(),
                    TelemetryValue<double>.NeverReceived(),
                    TelemetryValue<double>.NeverReceived(),
                    TelemetryValue<double>.NeverReceived()),
                Simulator: new AircraftSimulatorStatusSystems(
                    TelemetryValue<double>.Current(1, T0),
                    TelemetryValue<bool>.Current(false, T0),
                    TelemetryValue<bool>.Current(false, T0),
                    TelemetryValue<int>.NeverReceived()),
                Ground: new AircraftGroundOperationsSystems(
                    TelemetryValue<bool>.NeverReceived(),
                    TelemetryValue<bool>.NeverReceived(),
                    TelemetryValue<double>.NeverReceived(),
                    TelemetryValue<bool>.NeverReceived()),
                Dynamics: new AircraftFlightDynamicsExtras(
                    TelemetryValue<double>.NeverReceived(),
                    TelemetryValue<double>.NeverReceived(),
                    TelemetryValue<double>.NeverReceived(),
                    TelemetryValue<double>.NeverReceived(),
                    TelemetryValue<double>.NeverReceived(),
                    TelemetryValue<double>.NeverReceived())));
    }
}
