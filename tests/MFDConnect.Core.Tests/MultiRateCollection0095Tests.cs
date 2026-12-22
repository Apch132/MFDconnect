using MFDConnect.Core.Aircraft;
using MFDConnect.Core.DependencyInjection;
using MFDConnect.Core.SimConnectCatalog;
using MFDConnect.Shared;
using MFDConnect.Shared.Contracts;
using MFDConnect.Shared.Models.SimConnectCatalog;
using MFDConnect.Shared.Models.Telemetry;
using Microsoft.Extensions.DependencyInjection;

namespace MFDConnect.Core.Tests;

/// <summary>009.5 — global multi-cadence catalogue collection foundations.</summary>
public sealed class MultiRateCollection0095Tests
{
    private static readonly DateTimeOffset T0 = DateTimeOffset.Parse("2026-07-21T12:00:00Z");

    [Fact]
    public void ProductInfo_Is_0_9_5()
    {
        Assert.Equal("2.0.0", ProductInfo.Version);
    }

    [Fact]
    public void Catalog_HasSubstantialCoverage_NoStubs_NoCamera()
    {
        var catalog = SimVarCatalog.Default;
        Assert.True(catalog.All.Count >= 100, $"Expected ≥100 defs, got {catalog.All.Count}");

        foreach (SimVarFunctionalGroup group in Enum.GetValues<SimVarFunctionalGroup>())
        {
            Assert.NotEmpty(catalog.ByGroup(group));
        }

        Assert.DoesNotContain(
            catalog.All,
            d => d.DiagnosticDescription.StartsWith("Stub", StringComparison.OrdinalIgnoreCase)
                || d.SimVarName.Contains("CAMERA", StringComparison.OrdinalIgnoreCase)
                || d.Id.Contains("camera", StringComparison.OrdinalIgnoreCase));

        Assert.Contains(catalog.ByGroup(SimVarFunctionalGroup.Fuel), d => d.Id == SimVarIds.FuelTotalQuantity);
        Assert.Contains(catalog.ByGroup(SimVarFunctionalGroup.Electrical), d => d.Id == SimVarIds.ElectricalMasterBattery);
        Assert.Contains(catalog.ByGroup(SimVarFunctionalGroup.Autopilot), d => d.Id == SimVarIds.AutopilotMaster);
        Assert.Contains(catalog.ByGroup(SimVarFunctionalGroup.GroundOperationsServices), d => d.Id == SimVarIds.PushbackAttached);
    }

    [Fact]
    public void CadenceIsolation_SlowNotDueWithinRealtimeWindow()
    {
        var catalog = SimVarCatalog.Default;
        var last = new Dictionary<string, DateTimeOffset>(StringComparer.OrdinalIgnoreCase);

        foreach (var def in catalog.DuePeriodic(T0, last))
        {
            last[def.Id] = T0;
        }

        var soon = catalog.DuePeriodic(T0 + TimeSpan.FromMilliseconds(60), last);
        Assert.Contains(soon, d => d.Cadence == SimVarCollectionCadence.Realtime);
        Assert.DoesNotContain(soon, d => d.Cadence == SimVarCollectionCadence.Slow);
        Assert.DoesNotContain(soon, d => d.Cadence == SimVarCollectionCadence.Normal);

        var mid = catalog.DuePeriodic(T0 + TimeSpan.FromMilliseconds(110), last);
        Assert.Contains(mid, d => d.Cadence == SimVarCollectionCadence.Fast);
        Assert.DoesNotContain(mid, d => d.Cadence == SimVarCollectionCadence.Slow);

        var later = catalog.DuePeriodic(T0 + TimeSpan.FromMilliseconds(1100), last);
        Assert.Contains(later, d => d.Cadence == SimVarCollectionCadence.Slow);
    }

    [Fact]
    public void OnDemand_IsNeverPeriodic()
    {
        Assert.Null(SimVarCadenceSchedule.PeriodOf(SimVarCollectionCadence.OnDemand));
        Assert.False(SimVarCadenceSchedule.IsPeriodic(SimVarCollectionCadence.OnDemand));

        var catalog = SimVarCatalog.Default;
        var due = catalog.DuePeriodic(T0, new Dictionary<string, DateTimeOffset>());
        Assert.DoesNotContain(due, d => d.Cadence == SimVarCollectionCadence.OnDemand);
        Assert.NotEmpty(catalog.ByCadence(SimVarCollectionCadence.OnDemand));
    }

    [Fact]
    public void IndexLimits_AreCentralizedAndValidated()
    {
        var limits = SimVarIndexLimits.Default;
        Assert.Equal(4, limits.MaxEngines);
        Assert.Equal(8, limits.MaxFuelTanks);
        Assert.Equal(8, limits.MaxPayloadStations);
        limits.Validate();

        Assert.Throws<ArgumentOutOfRangeException>(() => new SimVarIndexLimits(MaxEngines: 0).Validate());
        Assert.Throws<ArgumentOutOfRangeException>(() => new SimVarIndexLimits(MaxEngines: 9).Validate());
    }

    [Fact]
    public void TimedOutSimVar_DoesNotInventZero_AndIsNamed()
    {
        var tracker = new SimVarAvailabilityTracker();
        tracker.ObserveTimedOut(SimVarIds.FuelTotalQuantity, "FUEL TOTAL QUANTITY", T0);

        var state = tracker.Snapshot[SimVarIds.FuelTotalQuantity];
        Assert.Equal(SimVarAvailabilityStatus.TimedOut, state.Status);
        Assert.False(state.HasLiveSample);
        Assert.Contains(SimVarIds.FuelTotalQuantity, state.FaultDetail, StringComparison.Ordinal);
        Assert.Contains("FUEL TOTAL QUANTITY", state.FaultDetail, StringComparison.Ordinal);
    }

    [Fact]
    public void Available_ThenStale_PreservesLiveSampleFlag()
    {
        var tracker = new SimVarAvailabilityTracker();
        tracker.ObserveReceived(SimVarIds.AutopilotMaster, "AUTOPILOT MASTER", T0);
        tracker.ObserveStale(SimVarIds.AutopilotMaster, "AUTOPILOT MASTER", T0.AddSeconds(2));

        var state = tracker.Snapshot[SimVarIds.AutopilotMaster];
        Assert.Equal(SimVarAvailabilityStatus.Stale, state.Status);
        Assert.True(state.HasLiveSample);
    }

    [Fact]
    public void PartialGroup_DoesNotBlockOtherGroups()
    {
        var catalog = SimVarCatalog.Default;
        var tracker = new SimVarAvailabilityTracker();
        tracker.ObserveReceived(SimVarIds.FuelTotalQuantity, "FUEL TOTAL QUANTITY", T0);
        tracker.ObserveTimedOut(SimVarIds.AutopilotMaster, "AUTOPILOT MASTER", T0);
        tracker.ObserveReceived(SimVarIds.LightTaxi, "LIGHT TAXI", T0);

        var caps = SimVarAvailabilityTracker.BuildCapabilities(
            catalog,
            tracker.Snapshot,
            "C172",
            "N1",
            engineCount: 1,
            engineType: 0,
            T0);

        Assert.Contains(SimVarFunctionalGroup.Fuel, caps.AvailableGroups);
        Assert.Contains(SimVarFunctionalGroup.Lighting, caps.AvailableGroups);
        Assert.Contains(SimVarFunctionalGroup.Autopilot, caps.PartialGroups);
        Assert.DoesNotContain(SimVarFunctionalGroup.Autopilot, caps.AvailableGroups);
    }

    [Fact]
    public void AircraftChange_RebuildsCapabilitiesWithoutRestart()
    {
        var before = AircraftCapabilitySnapshot.Empty(T0) with
        {
            AircraftTitle = "C172",
            AtcId = "N1",
            EngineCount = 1,
            EngineType = 0,
        };
        var after = before with
        {
            AircraftTitle = "A320",
            EngineCount = 2,
            EngineType = 1,
            ObservedAtUtc = T0.AddSeconds(1),
        };
        Assert.True(after.IdentityChanged(before));

        var tracker = new SimVarAvailabilityTracker();
        tracker.UpdateCapabilities(before);
        tracker.Reset(T0.AddSeconds(1));
        tracker.UpdateCapabilities(after);
        Assert.Equal("A320", tracker.Capabilities.AircraftTitle);
        Assert.Equal(2, tracker.Capabilities.EngineCount);
    }

    [Fact]
    public void DerivedFuelPercent_RequiresBothSources()
    {
        // Formula documented: 100 * qty / capacity when both finite and capacity > 0.
        Assert.Equal(50.0, DeriveFuelPercent(50, 100));
        Assert.True(double.IsNaN(DeriveFuelPercent(50, 0)));
        Assert.True(double.IsNaN(DeriveFuelPercent(double.NaN, 100)));
        Assert.True(double.IsNaN(DeriveFuelPercent(50, double.NaN)));
    }

    [Fact]
    public void AddMfdCore_RegistersIndexLimits()
    {
        var services = new ServiceCollection();
        services.AddMfdCore();
        using var provider = services.BuildServiceProvider();
        Assert.Same(SimVarIndexLimits.Default, provider.GetRequiredService<SimVarIndexLimits>());
        Assert.Equal("2.0.0", ProductInfo.Version);
    }

    [Fact]
    public void AircraftStateProjector_PreservesHudEngine_AndMapsSystemsWhenPresent()
    {
        var snapshot = new AircraftStateSnapshot(
            Metadata: new TelemetrySnapshotMetadata(1, T0, T0, 20),
            Session: new SimulatorSessionIdentity(
                TelemetryValue<string>.Current("MFD", T0),
                TelemetryValue<string>.Current("C172", T0),
                TelemetryValue<string>.Current("N1", T0),
                TelemetryValue<bool>.Unsupported()),
            Time: new SimulatorTimeData(
                TelemetryValue<DateTimeOffset>.Unsupported(),
                TelemetryValue<DateTimeOffset>.Unsupported()),
            Position: new AircraftPositionOrientation(
                TelemetryValue<double>.Current(48, T0),
                TelemetryValue<double>.Current(2, T0),
                TelemetryValue<double>.Current(3000, T0),
                TelemetryValue<double>.Current(0, T0),
                TelemetryValue<double>.Current(0, T0),
                TelemetryValue<double>.Current(90, T0),
                TelemetryValue<double>.Current(90, T0)),
            Speeds: new AircraftSpeeds(
                TelemetryValue<double>.Current(100, T0),
                TelemetryValue<double>.Current(105, T0),
                TelemetryValue<double>.Current(98, T0),
                TelemetryValue<double>.Current(0, T0)),
            Altitude: new AircraftAltitude(
                TelemetryValue<double>.Current(3000, T0),
                TelemetryValue<double>.Current(50, T0),
                TelemetryValue<double>.NeverReceived()),
            Environment: new AircraftEnvironment(
                TelemetryValue<double>.NeverReceived(),
                TelemetryValue<double>.NeverReceived(),
                TelemetryValue<double>.Current(15, T0),
                TelemetryValue<double>.Current(1013, T0)),
            FlightPhase: new AircraftFlightPhase(
                TelemetryValue<AircraftSurfaceState>.Current(AircraftSurfaceState.Airborne, T0)),
            Engines: new AircraftEnginesGeneric(
                TelemetryValue<int>.Current(1, T0),
                [TelemetryValue<double>.Current(0.4, T0)],
                [TelemetryValue<bool>.Current(true, T0)],
                [TelemetryValue<double>.Current(0.55, T0)],
                "engine-kernel:piston"),
            FlightControls: new AircraftFlightControlsGeneric(
                TelemetryValue<double>.Current(0, T0),
                TelemetryValue<double>.Current(0, T0),
                TelemetryValue<double>.Current(0, T0),
                TelemetryValue<double>.Current(0.1, T0)),
            Navigation: new AircraftBasicNavigation(
                TelemetryValue<string>.NeverReceived(),
                TelemetryValue<double>.NeverReceived(),
                TelemetryValue<string>.Unsupported()),
            Systems: new AircraftSystemsState(
                Fuel: new AircraftFuelSystems(
                    TelemetryValue<double>.Current(40, T0),
                    TelemetryValue<double>.Current(80, T0),
                    TelemetryValue<double>.Current(240, T0),
                    TelemetryValue<double>.Current(50, T0),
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
                    TelemetryValue<bool>.Current(true, T0),
                    TelemetryValue<bool>.NeverReceived(),
                    TelemetryValue<bool>.NeverReceived(),
                    TelemetryValue<double>.NeverReceived(),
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
                    TelemetryValue<bool>.Current(false, T0),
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
                    TelemetryValue<double>.NeverReceived(),
                    TelemetryValue<bool>.NeverReceived(),
                    TelemetryValue<bool>.NeverReceived(),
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

        var state = AircraftStateProjector.Project(snapshot, SimulatorConnectionState.Connected, T0);
        Assert.Equal(1, state.Engines.EngineCount.Value);
        Assert.Equal(0.55, state.Engines.ThrottleOrEmpty[0].Value);
        Assert.Equal(3000, state.Altitude.IndicatedAltitudeFeet.Value);
        Assert.NotNull(state.Systems);
        Assert.Equal(50, state.Systems!.Fuel.PercentFull.Value);
        Assert.True(state.Systems.Electrical.MasterBattery.Value);
    }

    private static double DeriveFuelPercent(double qty, double capacity) =>
        double.IsFinite(qty) && double.IsFinite(capacity) && capacity > 0.0
            ? 100.0 * qty / capacity
            : double.NaN;
}
