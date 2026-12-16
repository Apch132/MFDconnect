using MFDConnect.Core.SimConnectCatalog;
using MFDConnect.Shared.Models.SimConnectCatalog;
using MFDConnect.Shared.Models.Telemetry.Raw;
using MFDConnect.SimConnect;

namespace MFDConnect.SimConnect.Tests;

/// <summary>009.5 — multi-rate collector lifecycle and systems projection.</summary>
public sealed class MultiRateCollector0095Tests
{
    private static readonly DateTimeOffset T0 = DateTimeOffset.Parse("2026-07-21T15:00:00Z");

    // Lock down the observed failure before replacing the selector. Do not copy
    // this expected coverage into the new acquisition contract.
    [Theory]
    [InlineData(true, 500, 20)]
    [InlineData(true, 1000, 14)]
    [InlineData(false, 500, 38)]
    [InlineData(false, 1000, 32)]
    public void HistoricalSelection_ReplaysStarvation(bool discover, int intervalMs, int expected)
    {
        const System.Reflection.BindingFlags flags = System.Reflection.BindingFlags.Instance |
            System.Reflection.BindingFlags.NonPublic;
        var type = typeof(SimConnectMultiRateCollector);
        var collector = new SimConnectMultiRateCollector(SimVarCatalog.Default, null,
            SimVarIndexLimits.Default, TimeProvider.System);
        collector.NotifyConnected();
        bool Pending(string field) => (bool)type.GetField(field, flags)!.GetValue(collector)!;
        var selected = new HashSet<string>();
        for (var i = 0; i < 120; i++)
        {
            var now = T0.AddMilliseconds(i * intervalMs);
            var due = (List<SimVarDefinition>)type.GetMethod("BuildDueList", flags)!.Invoke(
                collector, [now, Pending("_onConnectPending"), discover && Pending("_onAircraftChangedPending")])!;
            due.RemoveAll(d => SimConnectHudGroupReader.CoveredCatalogIds.Contains(d.Id));
            var (batch, _) = SimConnectMultiRateCollector.SelectDueBatch(due, 32);
            selected.UnionWith(batch.Select(d => d.Id));
            collector.MarkCollected(batch.Select(d => d.Id), now);
            type.GetMethod("RefreshPendingCadenceFlags", flags)!.Invoke(collector, null);
        }
        Assert.Equal(expected, SimVarCatalog.Default.All.Count(d =>
            SimVarCadenceSchedule.IsPeriodic(d.Cadence) && selected.Contains(d.Id)));
        if (discover)
        {
            Assert.True(Pending("_onAircraftChangedPending"));
            Assert.Equal(18, selected.Count - expected);
            Assert.DoesNotContain(SimVarIds.PayloadStationCount, selected);
        }
    }

    [Fact]
    public void Collector_Reset_ClearsMetricsAndBag()
    {
        var time = new ManualTimeProvider(T0);
        var tracker = new SimVarAvailabilityTracker(time);
        var collector = new SimConnectMultiRateCollector(
            SimVarCatalog.Default,
            tracker,
            SimVarIndexLimits.Default,
            time);

        collector.NotifyConnected();
        collector.ValueBag.Set(new SimConnectCatalogCachedValue(
            SimVarIds.FuelTotalQuantity,
            "FUEL TOTAL QUANTITY",
            null,
            42.0,
            T0,
            TimedOut: false,
            Fault: null));
        tracker.ObserveReceived(SimVarIds.FuelTotalQuantity, "FUEL TOTAL QUANTITY", T0);

        collector.NotifyStopped();

        Assert.Empty(collector.ValueBag.Snapshot());
        Assert.Empty(tracker.Snapshot);
        Assert.Equal(0, collector.Metrics.SucceededThisCycle);
    }

    [Fact]
    public void SystemsProjector_DerivesFuelPercent_AndMapsKnownIds()
    {
        var bag = new SimConnectCatalogValueBag();
        bag.Set(new SimConnectCatalogCachedValue(SimVarIds.FuelTotalQuantity, "FUEL TOTAL QUANTITY", null, 25.0, T0, false, null));
        bag.Set(new SimConnectCatalogCachedValue(SimVarIds.FuelTotalCapacity, "FUEL TOTAL CAPACITY", null, 50.0, T0, false, null));
        bag.Set(new SimConnectCatalogCachedValue(SimVarIds.ElectricalMasterBattery, "ELECTRICAL MASTER BATTERY", null, true, T0, false, null));
        bag.Set(new SimConnectCatalogCachedValue(SimVarIds.AutopilotMaster, "AUTOPILOT MASTER", null, 0.0, T0, false, null));
        bag.Set(new SimConnectCatalogCachedValue(SimVarIds.GpsWpNextId, "GPS WP NEXT ID", null, "ABCDE", T0, false, null));
        bag.Set(new SimConnectCatalogCachedValue(SimVarIds.ParkingBrake, "BRAKE PARKING POSITION", null, 1.0, T0, false, null));

        var systems = SimConnectSystemsProjector.FromBag(bag, T0);
        Assert.Equal(50.0, systems.FuelPercentFull);
        Assert.True(systems.ElectricalMasterBattery);
        Assert.False(systems.AutopilotMaster);
        Assert.Equal("ABCDE", systems.GpsNextWaypoint);
        Assert.True(systems.ParkingBrakeSet);
        Assert.True(double.IsNaN(systems.Mach));
    }

    [Fact]
    public void SystemsProjector_TimedOutValue_IsAbsentNotZero()
    {
        var bag = new SimConnectCatalogValueBag();
        bag.Set(new SimConnectCatalogCachedValue(
            SimVarIds.FuelTotalQuantity,
            "FUEL TOTAL QUANTITY",
            null,
            0.0,
            T0,
            TimedOut: true,
            Fault: "timed out"));

        var systems = SimConnectSystemsProjector.FromBag(bag, T0);
        Assert.True(double.IsNaN(systems.FuelTotalQuantity));
        Assert.True(double.IsNaN(systems.FuelPercentFull));
    }

    [Fact]
    public void SystemsProjector_AggregatesFuelFlowAndSelectedQuantity_0097A()
    {
        var bag = new SimConnectCatalogValueBag();
        bag.Set(new SimConnectCatalogCachedValue(SimVarIds.EngFuelFlowPph, "ENG FUEL FLOW PPH:1", 1, 100.0, T0, false, null));
        bag.Set(new SimConnectCatalogCachedValue(SimVarIds.EngFuelFlowPph, "ENG FUEL FLOW PPH:2", 2, 50.0, T0, false, null));
        bag.Set(new SimConnectCatalogCachedValue(SimVarIds.EngFuelFlowPph, "ENG FUEL FLOW PPH:3", 3, -1.0, T0, false, null));
        bag.Set(new SimConnectCatalogCachedValue(SimVarIds.FuelSelectedQuantity, "FUEL SELECTED QUANTITY", null, 30.0, T0, false, null));
        bag.Set(new SimConnectCatalogCachedValue(SimVarIds.FuelTankLeftMainQuantity, "FUEL TANK LEFT MAIN QUANTITY", null, 12.0, T0, false, null));
        bag.Set(new SimConnectCatalogCachedValue(SimVarIds.FuelCrossfeed, "FUEL CROSS FEED", null, 1, T0, false, null));
        bag.Set(new SimConnectCatalogCachedValue(SimVarIds.EngFuelPumpOn, "GENERAL ENG FUEL PUMP ON:1", 1, true, T0, false, null));

        var systems = SimConnectSystemsProjector.FromBag(bag, T0);
        Assert.Equal(150.0, systems.FuelTotalFlowPph);
        Assert.Equal(30.0, systems.FuelSelectedQuantity);
        Assert.Equal(12.0, systems.FuelLeftMainQuantity);
        Assert.Equal(1, systems.FuelCrossfeed);
        Assert.True(systems.AnyFuelPumpOn);
        Assert.Null(systems.UnlimitedFuel);
    }

    [Fact]
    public void SystemsProjector_NoFlowSamples_AggregateIsNaN()
    {
        var systems = SimConnectSystemsProjector.FromBag(new SimConnectCatalogValueBag(), T0);
        Assert.True(double.IsNaN(systems.FuelTotalFlowPph));
    }

    [Fact]
    public void IndexedEngineNames_RespectMaxEnginesLimit()
    {
        Assert.True(SimVarCatalog.Default.TryGet(SimVarIds.GeneralEngRpm, out var rpm));
        Assert.Equal("GENERAL ENG RPM:4", rpm.ResolveSimVarName(SimVarIndexLimits.Default.MaxEngines));
        Assert.Equal(4, SimVarIndexLimits.Default.MaxEngines);
    }

    [Fact]
    public void RawFrameBuilder_MapsSystems_WithoutInventingZeros()
    {
        var sample = new SimConnectAircraftSample(
            CapturedAtUtc: T0,
            Title: "C172",
            AtcId: "N1",
            LatitudeDegrees: 48,
            LongitudeDegrees: 2,
            AltitudeFeet: 3000,
            PitchDegrees: 0,
            BankDegrees: 0,
            HeadingTrueDegrees: 90,
            HeadingMagneticDegrees: 90,
            IndicatedAirspeedKnots: 100,
            TrueAirspeedKnots: 105,
            GroundSpeedKnots: 98,
            VerticalSpeedFeetPerMinute: 0,
            IndicatedAltitudeFeet: 3000,
            RadioAltitudeFeet: 50,
            AmbientTemperatureCelsius: 15,
            SeaLevelPressureMillibars: 1013,
            OnGround: false,
            ThrottleNormalized: 0.5,
            ElevatorNormalized: 0,
            AileronNormalized: 0,
            RudderNormalized: 0,
            ElevatorTrimNormalized: 0.1,
            EngineCount: 1,
            EngineType: 0,
            EngineGroupLabel: "engine-kernel:piston",
            Engines: [new SimConnectEngineSample(0.4, 0.5, 1.0)],
            Systems: SimConnectSystemsProjector.FromBag(new SimConnectCatalogValueBag(), T0));

        var frame = SimConnectRawFrameBuilder.ToFrame(1, sample, "MFDConnect");
        Assert.NotNull(frame.Systems);
        Assert.False(frame.Systems!.FuelTotalQuantityGallons.HasReceivedValue);
        Assert.True(frame.EngineCount.HasReceivedValue);
        Assert.Equal(1, frame.EngineCount.Value);
    }

    private sealed class ManualTimeProvider : TimeProvider
    {
        private DateTimeOffset _utc;

        public ManualTimeProvider(DateTimeOffset utc) => _utc = utc;

        public override DateTimeOffset GetUtcNow() => _utc;

        public void Advance(TimeSpan delta) => _utc += delta;
    }
}
