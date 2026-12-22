using Microsoft.Extensions.DependencyInjection;
using MFDConnect.Core.Aircraft;
using MFDConnect.Core.DependencyInjection;
using MFDConnect.Core.Navigation;
using MFDConnect.Shared;
using MFDConnect.Shared.Contracts;
using MFDConnect.Shared.Models.AircraftState;
using MFDConnect.Shared.Models.Fuel;
using MFDConnect.Shared.Models.Mfd;
using MFDConnect.Shared.Models.Telemetry;

namespace MFDConnect.Core.Tests;

public sealed class FuelRange0097ATests
{
    private static readonly DateTimeOffset T0 = new(2026, 7, 21, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public void ProductInfo_Remains_0_9_7()
    {
        Assert.Equal("2.0.0", ProductInfo.Version);
    }

    [Fact]
    public void FuelRangeEstimate_Contract_UnavailableDefaults()
    {
        var e = FuelRangeEstimate.Unavailable(T0, TimeSpan.FromSeconds(5));
        Assert.False(e.IsAvailable);
        Assert.Null(e.Endurance);
        Assert.Null(e.RangeNauticalMiles);
        Assert.Equal(FuelRangeEstimateBasis.None, e.Basis);
        Assert.Equal(FuelRangeEstimateConfidence.None, e.Confidence);
        Assert.False(e.IsUnlimitedFuel);
        Assert.Equal(UnlimitedFuelKnowledge.Unknown, e.UnlimitedKnowledge);
    }

    [Fact]
    public void Tracker_SlidingAverage_AndMinObservation()
    {
        using var tracker = new FuelConsumptionTracker(new FuelConsumptionOptions
        {
            ShortWindow = TimeSpan.FromSeconds(30),
            StabilizedWindow = TimeSpan.FromSeconds(180),
            MinObservationForEndurance = TimeSpan.FromSeconds(20),
            MinGroundSpeedKnotsForRange = 30,
        });

        // Below min observation — no endurance.
        tracker.Observe(CreateState(T0, flowPph: 100, usableGal: 40, weightLb: 240, qtyGal: 40, gsKt: 100));
        Assert.False(tracker.CurrentEstimate.IsAvailable);
        Assert.Equal(100.0, tracker.Snapshot.InstantFlowPoundsPerHour);

        // Advance past min observation with stable flow.
        tracker.Observe(CreateState(T0.AddSeconds(25), flowPph: 100, usableGal: 40, weightLb: 240, qtyGal: 40, gsKt: 100));
        var estimate = tracker.CurrentEstimate;
        Assert.True(estimate.IsAvailable);
        Assert.NotNull(estimate.Endurance);
        // density = 240/40 = 6 lb/gal · flow = 100 pph = 100/6 gal/h · endurance = 40 / (100/6) = 2.4 h
        Assert.Equal(2.4, estimate.Endurance!.Value.TotalHours, 3);
        // Prefer stabilized mean whenever samples exist in that window (includes short span).
        Assert.Equal(FuelRangeEstimateBasis.AvgStabilized, estimate.Basis);
        Assert.Equal(FuelRangeEstimateConfidence.Estimated, estimate.Confidence);
        Assert.NotNull(estimate.RangeNauticalMiles);
        Assert.Equal(2.4 * 100.0, estimate.RangeNauticalMiles!.Value, 3);
        Assert.Equal(UnlimitedFuelKnowledge.Unknown, estimate.UnlimitedKnowledge);
    }

    [Fact]
    public void Tracker_ZeroGroundSpeed_NoRange()
    {
        using var tracker = new FuelConsumptionTracker(new FuelConsumptionOptions
        {
            MinObservationForEndurance = TimeSpan.FromSeconds(5),
            MinGroundSpeedKnotsForRange = 30,
        });

        tracker.Observe(CreateState(T0, flowPph: 60, usableGal: 30, weightLb: 180, qtyGal: 30, gsKt: 0));
        tracker.Observe(CreateState(T0.AddSeconds(10), flowPph: 60, usableGal: 30, weightLb: 180, qtyGal: 30, gsKt: 0));

        Assert.True(tracker.CurrentEstimate.IsAvailable);
        Assert.NotNull(tracker.CurrentEstimate.Endurance);
        Assert.Null(tracker.CurrentEstimate.RangeNauticalMiles);
    }

    [Fact]
    public void Tracker_ZeroFlow_NoEndurance_NoDivideByZero()
    {
        using var tracker = new FuelConsumptionTracker(new FuelConsumptionOptions
        {
            MinObservationForEndurance = TimeSpan.FromSeconds(5),
        });

        tracker.Observe(CreateState(T0, flowPph: 0, usableGal: 40, weightLb: 240, qtyGal: 40, gsKt: 100));
        tracker.Observe(CreateState(T0.AddSeconds(10), flowPph: 0, usableGal: 40, weightLb: 240, qtyGal: 40, gsKt: 100));

        Assert.False(tracker.CurrentEstimate.IsAvailable);
        Assert.Null(tracker.CurrentEstimate.Endurance);
    }

    [Fact]
    public void Tracker_NoDensity_NoEndurance_MassVolumeUnits()
    {
        using var tracker = new FuelConsumptionTracker(new FuelConsumptionOptions
        {
            MinObservationForEndurance = TimeSpan.FromSeconds(5),
        });

        // Flow in lb/h, usable in gal, but weight missing → no density → unavailable.
        tracker.Observe(CreateState(T0, flowPph: 100, usableGal: 40, weightLb: null, qtyGal: 40, gsKt: 100));
        tracker.Observe(CreateState(T0.AddSeconds(10), flowPph: 100, usableGal: 40, weightLb: null, qtyGal: 40, gsKt: 100));

        Assert.False(tracker.CurrentEstimate.IsAvailable);
    }

    [Fact]
    public void Tracker_ResetsOnAircraftIdentityChange()
    {
        using var tracker = new FuelConsumptionTracker(new FuelConsumptionOptions
        {
            MinObservationForEndurance = TimeSpan.FromSeconds(5),
        });

        tracker.Observe(CreateState(T0, flowPph: 100, usableGal: 40, weightLb: 240, qtyGal: 40, gsKt: 100, title: "A"));
        tracker.Observe(CreateState(T0.AddSeconds(10), flowPph: 100, usableGal: 40, weightLb: 240, qtyGal: 40, gsKt: 100, title: "A"));
        Assert.True(tracker.CurrentEstimate.IsAvailable);

        tracker.Observe(CreateState(T0.AddSeconds(11), flowPph: 100, usableGal: 40, weightLb: 240, qtyGal: 40, gsKt: 100, title: "B"));
        Assert.False(tracker.CurrentEstimate.IsAvailable);
        Assert.Equal(TimeSpan.Zero, tracker.Snapshot.SampleDuration);
    }

    [Fact]
    public void Tracker_ResetsOnStoppedSession()
    {
        using var tracker = new FuelConsumptionTracker(new FuelConsumptionOptions
        {
            MinObservationForEndurance = TimeSpan.FromSeconds(5),
        });

        tracker.Observe(CreateState(T0, flowPph: 100, usableGal: 40, weightLb: 240, qtyGal: 40, gsKt: 100));
        tracker.Observe(CreateState(T0.AddSeconds(10), flowPph: 100, usableGal: 40, weightLb: 240, qtyGal: 40, gsKt: 100));
        Assert.True(tracker.CurrentEstimate.IsAvailable);

        tracker.Observe(CreateState(
            T0.AddSeconds(11),
            flowPph: 100,
            usableGal: 40,
            weightLb: 240,
            qtyGal: 40,
            gsKt: 100,
            connection: SimulatorConnectionState.Stopped));
        Assert.False(tracker.CurrentEstimate.IsAvailable);
    }

    [Fact]
    public void Projector_UsableSelected_RangeRows_UnlimitedUnknown()
    {
        var fuel = new AircraftFuel(
            TelemetryValue<double>.Current(40, T0),
            TelemetryValue<double>.Current(80, T0),
            TelemetryValue<double>.Current(240, T0),
            TelemetryValue<double>.Current(50, T0),
            TelemetryValue<double>.Current(0.5, T0),
            TelemetryValue<double>.Current(0.5, T0),
            TelemetryValue<double>.NeverReceived(),
            TelemetryValue<double>.Current(35, T0),
            TelemetryValue<double>.Current(120, T0),
            TelemetryValue<double>.Current(18, T0),
            TelemetryValue<double>.Current(17, T0),
            TelemetryValue<double>.NeverReceived(),
            TelemetryValue<int>.NeverReceived(),
            TelemetryValue<bool>.Current(true, T0),
            TelemetryValue<bool>.Unsupported());

        var systems = CreateSystems(fuel);
        var snapshot = new FuelConsumptionSnapshot(
            UpdatedAt: T0,
            InstantFlowPoundsPerHour: 120,
            ShortAverageFlowPoundsPerHour: 110,
            StabilizedAverageFlowPoundsPerHour: 100,
            GroundSpeedAverageKnots: 90,
            SampleDuration: TimeSpan.FromSeconds(60),
            RangeEstimate: new FuelRangeEstimate(
                IsAvailable: true,
                Endurance: TimeSpan.FromHours(2.1),
                RangeNauticalMiles: 189,
                Basis: FuelRangeEstimateBasis.AvgStabilized,
                Confidence: FuelRangeEstimateConfidence.Estimated,
                SampleDuration: TimeSpan.FromSeconds(60),
                IsUnlimitedFuel: false,
                UpdatedAt: T0,
                UnlimitedKnowledge: UnlimitedFuelKnowledge.Unknown));

        var p = FuelSystemsProjector.Project(systems, snapshot);
        Assert.True(p.UsableQuantity.IsAvailable);
        Assert.Contains("35.0", p.UsableQuantity.ValueText, StringComparison.Ordinal);
        Assert.True(p.InstantConsumption.IsAvailable);
        Assert.Contains("lb/h", p.InstantConsumption.ValueText, StringComparison.Ordinal);
        Assert.Contains("gal/h", p.InstantConsumption.ValueText, StringComparison.Ordinal);
        Assert.True(p.Endurance.IsAvailable);
        Assert.Contains("EST", p.Endurance.ValueText, StringComparison.Ordinal);
        Assert.True(p.RangeEstimate.IsAvailable);
        Assert.NotEmpty(p.RangeRows);
        Assert.Contains(p.RangeRows, r => r.Label == "UNLIMITED FUEL" && r.ValueText == "UNKNOWN");
        Assert.Contains(p.Tanks, t => t.Label == "LEFT MAIN" && t.Rows.Any(r => r.Label.Contains("QTY", StringComparison.Ordinal)));
        Assert.Equal("ON", p.PumpTransfer.ValueText);
    }

    [Fact]
    public void Navigation_FuelRange_ActionRegistered()
    {
        var catalog = new MfdPageActionCatalog();
        Assert.True(catalog.TryResolveFunction(MfdNavigationFunctionIds.FuelRange, out var intent));
        Assert.Equal(MfdNavigationIntentKind.InvokePageAction, intent.Kind);
        Assert.Equal(FuelSystemsActionIds.Range, intent.ActionId);

        var surface = catalog.ForPage(MfdPageKey.Fuel);
        Assert.NotNull(surface);
        Assert.Contains(surface!.Actions, a => a.ActionId == FuelSystemsActionIds.Range);
        surface.EnsureHardwareFree();
    }

    [Fact]
    public void AddMfdCore_RegistersFuelConsumptionTracker()
    {
        var services = new ServiceCollection();
        services.AddMfdCore();
        using var provider = services.BuildServiceProvider();

        var tracker = provider.GetRequiredService<IFuelConsumptionTracker>();
        var estimate = provider.GetRequiredService<IFuelRangeEstimateProvider>();
        Assert.Same(tracker, estimate);
        Assert.Equal(UnlimitedFuelKnowledge.Unknown, estimate.Current.UnlimitedKnowledge);
    }

    private static AircraftSystems CreateSystems(AircraftFuel fuel) =>
        new(
            Fuel: fuel,
            Electrical: new AircraftElectrical(
                TelemetryValue<bool>.NeverReceived(),
                TelemetryValue<bool>.NeverReceived(),
                TelemetryValue<bool>.NeverReceived(),
                TelemetryValue<double>.NeverReceived(),
                TelemetryValue<double>.NeverReceived(),
                TelemetryValue<bool>.NeverReceived(),
                TelemetryValue<bool>.NeverReceived(),
                TelemetryValue<double>.NeverReceived()),
            Hydraulics: new AircraftSystemsHydraulics(
                TelemetryValue<double>.NeverReceived(),
                TelemetryValue<double>.NeverReceived(),
                TelemetryValue<double>.NeverReceived(),
                TelemetryValue<double>.NeverReceived(),
                TelemetryValue<double>.NeverReceived()),
            GearBrakes: new AircraftGearBrakes(
                TelemetryValue<bool>.NeverReceived(),
                TelemetryValue<double>.NeverReceived(),
                TelemetryValue<double>.NeverReceived(),
                TelemetryValue<double>.NeverReceived(),
                TelemetryValue<bool>.NeverReceived(),
                TelemetryValue<bool>.NeverReceived(),
                TelemetryValue<double>.NeverReceived(),
                TelemetryValue<double>.NeverReceived()),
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
            Dynamics: new AircraftDynamicsExtras(
                TelemetryValue<double>.NeverReceived(),
                TelemetryValue<double>.NeverReceived(),
                TelemetryValue<double>.NeverReceived(),
                TelemetryValue<double>.NeverReceived(),
                TelemetryValue<double>.NeverReceived(),
                TelemetryValue<double>.NeverReceived()));

    private static AircraftState CreateState(
        DateTimeOffset at,
        double flowPph,
        double usableGal,
        double? weightLb,
        double qtyGal,
        double gsKt,
        string title = "C172",
        SimulatorConnectionState connection = SimulatorConnectionState.Connected)
    {
        var fuel = new AircraftFuel(
            TelemetryValue<double>.Current(qtyGal, at),
            TelemetryValue<double>.Current(qtyGal * 2, at),
            weightLb is { } w
                ? TelemetryValue<double>.Current(w, at)
                : TelemetryValue<double>.NeverReceived(),
            TelemetryValue<double>.Current(50, at),
            TelemetryValue<double>.NeverReceived(),
            TelemetryValue<double>.NeverReceived(),
            TelemetryValue<double>.NeverReceived(),
            TelemetryValue<double>.Current(usableGal, at),
            TelemetryValue<double>.Current(flowPph, at),
            TelemetryValue<double>.NeverReceived(),
            TelemetryValue<double>.NeverReceived(),
            TelemetryValue<double>.NeverReceived(),
            TelemetryValue<int>.NeverReceived(),
            TelemetryValue<bool>.NeverReceived(),
            TelemetryValue<bool>.Unsupported());

        return new AircraftState(
            Metadata: new AircraftStateMetadata(1, at, at, at, 10),
            Meta: new AircraftStateMeta(
                connection,
                connection == SimulatorConnectionState.Connected
                    ? AircraftStateAvailability.Partial
                    : AircraftStateAvailability.None,
                AircraftDegradationLevel.None),
            Identity: new AircraftIdentity(
                TelemetryValue<string>.Current(title, at),
                TelemetryValue<string>.Current(title, at),
                TelemetryValue<string>.Current("N1", at),
                TelemetryValue<bool>.Current(false, at)),
            Time: new AircraftTime(
                TelemetryValue<DateTimeOffset>.Unsupported(),
                TelemetryValue<DateTimeOffset>.Unsupported()),
            Attitude: new AircraftAttitude(
                TelemetryValue<double>.Current(0, at),
                TelemetryValue<double>.Current(0, at),
                TelemetryValue<double>.Current(0, at),
                TelemetryValue<double>.Current(0, at)),
            Position: new AircraftPosition(
                TelemetryValue<double>.Current(0, at),
                TelemetryValue<double>.Current(0, at),
                TelemetryValue<double>.Current(0, at)),
            Speeds: new AircraftSpeedGroup(
                TelemetryValue<double>.Current(gsKt, at),
                TelemetryValue<double>.Current(gsKt, at),
                TelemetryValue<double>.Current(gsKt, at),
                TelemetryValue<double>.Current(0, at)),
            Altitude: new AircraftAltitudeGroup(
                TelemetryValue<double>.Current(0, at),
                TelemetryValue<double>.Current(0, at),
                TelemetryValue<double>.NeverReceived()),
            Environment: new AircraftEnvironmentGroup(
                TelemetryValue<double>.Current(0, at),
                TelemetryValue<double>.Current(0, at),
                TelemetryValue<double>.Current(0, at),
                TelemetryValue<double>.Current(1013, at)),
            FlightPhase: new AircraftPhase(
                TelemetryValue<AircraftSurfaceState>.Current(
                    gsKt > 0 ? AircraftSurfaceState.Airborne : AircraftSurfaceState.OnGround,
                    at)),
            Engines: new AircraftEngines(
                TelemetryValue<int>.Current(1, at),
                [TelemetryValue<double>.Current(0, at)],
                EngineGroupLabel: "test"),
            FlightControls: new AircraftFlightControls(
                TelemetryValue<double>.Current(0, at),
                TelemetryValue<double>.Current(0, at),
                TelemetryValue<double>.Current(0, at),
                TelemetryValue<double>.Current(0, at)),
            Navigation: new AircraftNavigation(
                TelemetryValue<string>.NeverReceived(),
                TelemetryValue<double>.NeverReceived(),
                TelemetryValue<string>.Unsupported()),
            Systems: CreateSystems(fuel));
    }
}
