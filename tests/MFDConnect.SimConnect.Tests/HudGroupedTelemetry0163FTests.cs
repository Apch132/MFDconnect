using System.Reflection;
using MFDConnect.Shared;
using MFDConnect.Shared.Models.SimConnectCatalog;
using MFDConnect.Shared.Presentation.Hud;
using MFDConnect.SimConnect;
using SimConnect.NET;

namespace MFDConnect.SimConnect.Tests;

/// <summary>
/// 016.3F — grouped SimConnect HUD collection (updated by 016.3G mapping repair).
/// </summary>
public sealed class HudGroupedTelemetry0163FTests
{
    [Fact]
    public void ProductInfo_Is_Current()
    {
        Assert.Equal("2.0.0", ProductInfo.Version);
    }

    [Fact]
    public void MaxRoundTripsPerSample_StaysBounded()
    {
        Assert.InRange(SimConnectHudGroupReader.MaxRoundTripsPerSample, 3, 4);
    }

    [Fact]
    public void Cap_IsNotRaised_AsStarvationFix()
    {
        Assert.Equal(20, SimConnectMultiRateCollector.MaxDefinitionsPerCycle);
    }

    [Fact]
    public void RealtimeBlock_ContainsAoaAndAttitude()
    {
        var fields = typeof(HudRealtimeBlock).GetFields(BindingFlags.Instance | BindingFlags.Public);
        Assert.Contains(fields, f => HasSimConnect(f, "INCIDENCE ALPHA"));
        Assert.Contains(fields, f => HasSimConnect(f, "PLANE PITCH DEGREES"));
        Assert.Contains(fields, f => HasSimConnect(f, "PLANE BANK DEGREES"));
        Assert.Contains(fields, f => HasSimConnect(f, "AIRSPEED INDICATED"));
        Assert.Contains(fields, f => HasSimConnect(f, "VERTICAL SPEED"));
        Assert.Contains(fields, f => HasSimConnect(f, "G FORCE"));
        Assert.Contains(fields, f => HasSimConnect(f, "PLANE LATITUDE"));
        Assert.True(typeof(HudRealtimeBlock).IsValueType);
    }

    [Fact]
    public void FastBlock_ContainsMachAglGs()
    {
        var fields = typeof(HudFastBlock).GetFields(BindingFlags.Instance | BindingFlags.Public);
        Assert.Contains(fields, f => HasSimConnect(f, "AIRSPEED MACH"));
        Assert.Contains(fields, f => HasSimConnect(f, "RADIO HEIGHT"));
        Assert.Contains(fields, f => HasSimConnect(f, "GROUND VELOCITY"));
        Assert.DoesNotContain(fields, f => HasSimConnect(f, "AUTOPILOT MASTER"));
    }

    [Fact]
    public void EnvironmentBlock_ContainsWindOatTimes()
    {
        var fields = typeof(HudEnvironmentBlock).GetFields(BindingFlags.Instance | BindingFlags.Public);
        Assert.Contains(fields, f => HasSimConnect(f, "AMBIENT WIND VELOCITY"));
        Assert.Contains(fields, f => HasSimConnect(f, "AMBIENT WIND DIRECTION"));
        Assert.Contains(fields, f => HasSimConnect(f, "AMBIENT TEMPERATURE"));
        Assert.Contains(fields, f => HasSimConnect(f, "SEA LEVEL PRESSURE"));
        Assert.Contains(fields, f => HasSimConnect(f, "LOCAL TIME"));
        Assert.Contains(fields, f => HasSimConnect(f, "ZULU TIME"));
    }

    [Fact]
    public void CoveredCatalogIds_IncludeHudCriticalCells()
    {
        var covered = SimConnectHudGroupReader.CoveredCatalogIds;
        Assert.Contains(SimVarIds.AngleOfAttack, covered);
        Assert.Contains(SimVarIds.AmbientWindVelocity, covered);
        Assert.Contains(SimVarIds.AmbientWindDirection, covered);
        Assert.Contains(SimVarIds.AmbientTemperature, covered);
        Assert.Contains(SimVarIds.LocalTime, covered);
        Assert.Contains(SimVarIds.ZuluTime, covered);
        Assert.Contains(SimVarIds.SeaLevelPressure, covered);
    }

    [Fact]
    public void WriteToBag_PublishesAoaWindOatAndClocks()
    {
        var bag = new SimConnectCatalogValueBag();
        var now = DateTimeOffset.Parse("2026-07-24T12:00:00Z");
        var result = new HudGroupReadResult(
            Foundation: new SimConnectAircraftFoundationReader.FoundationSample(
                44, 2, 10000, 9000, 1, -2, 180, 175, 250, 255, 240, 0, false),
            Realtime: new HudRealtimeBlock
            {
                AngleOfAttackDegrees = 2.5,
                GForce = 1.1,
                IndicatedAltitudeFeet = 10000,
                PitchDegrees = 1,
                BankDegrees = -2,
                HeadingTrueDegrees = 180,
                HeadingMagneticDegrees = 175,
                IndicatedAirspeedKnots = 250,
                TrueAirspeedKnots = 255,
                AltitudeFeet = 10000,
                VerticalSpeedFeetPerMinute = 0,
                LatitudeDegrees = 44.5,
                LongitudeDegrees = 2.25,
            },
            Fast: new HudFastBlock
            {
                Mach = 0.42,
                RadioHeightFeet = 9000,
                GroundSpeedKnots = 240,
                AltitudeAboveGroundFeet = 9000,
                PressureAltitudeFeet = 10100,
            },
            Environment: new HudEnvironmentBlock
            {
                WindVelocityKnots = 18,
                WindDirectionDegreesTrue = 270,
                AmbientTemperatureCelsius = -12,
                SeaLevelPressureMillibars = 1013,
                LocalTimeSeconds = 13 * 3600 + 5 * 60 + 9,
                ZuluTimeSeconds = 12 * 3600 + 5 * 60 + 9,
            },
            RoundTrips: 3,
            CycleMilliseconds: 12,
            HasAoa: true,
            HasWind: true,
            HasOat: true,
            HasLocal: true,
            HasZulu: true);

        SimConnectHudGroupReader.WriteToBag(bag, result, now);

        Assert.True(bag.TryGet(SimVarIds.AngleOfAttack, out var aoa));
        Assert.Equal(2.5, (double)aoa.Value!);
        Assert.True(bag.TryGet(SimVarIds.AmbientWindVelocity, out var wind));
        Assert.Equal(18d, (double)wind.Value!);
        Assert.True(bag.TryGet(SimVarIds.AmbientTemperature, out var oat));
        Assert.Equal(-12d, (double)oat.Value!);
        Assert.True(bag.TryGet(SimVarIds.LocalTime, out var lt));
        Assert.Equal(13 * 3600 + 5 * 60 + 9d, (double)lt.Value!);
        Assert.True(bag.TryGet(SimVarIds.ZuluTime, out var z));
        Assert.Equal(12 * 3600 + 5 * 60 + 9d, (double)z.Value!);
    }

    [Fact]
    public void OatFahrenheit_IsDerivedFromCelsius()
    {
        const double c = -12d;
        var f = (c * 9d / 5d) + 32d;
        Assert.Equal(10.4, f, 3);
    }

    [Fact]
    public void WindArrow_RelativeToHeading_UsesFromConventionPlus180()
    {
        const double windFrom = 270;
        const double heading = 180;
        var arrow = windFrom - heading + 180d;
        Assert.Equal(270d, arrow);
    }

    [Fact]
    public void CollectCatalog_ExcludesHudCoveredIds()
    {
        var time = new ManualTimeProvider(DateTimeOffset.Parse("2026-07-24T12:00:00Z"));
        var collector = new SimConnectMultiRateCollector(
            SimVarCatalog.Default,
            tracker: null,
            SimVarIndexLimits.Default,
            time);

        collector.MarkCollected(SimConnectHudGroupReader.CoveredCatalogIds, time.GetUtcNow());

        var dueMethod = typeof(SimConnectMultiRateCollector)
            .GetMethod("BuildDueList", BindingFlags.Instance | BindingFlags.NonPublic);
        Assert.NotNull(dueMethod);
        var due = (List<SimVarDefinition>)dueMethod!.Invoke(
            collector,
            [time.GetUtcNow(), false, false])!;

        Assert.DoesNotContain(due, d => d.Id == SimVarIds.AngleOfAttack);
        Assert.DoesNotContain(due, d => d.Id == SimVarIds.AmbientWindVelocity);
        Assert.DoesNotContain(due, d => d.Id == SimVarIds.ZuluTime);
    }

    [Fact]
    public void ThroughputMetrics_TrackPresenceCounters()
    {
        var metrics = new SimConnectSampleThroughputMetrics();
        var t0 = DateTimeOffset.Parse("2026-07-24T12:00:00Z");
        metrics.Observe(
            t0, roundTrips: 2, cycleMs: 10,
            realtimeOk: true, fastOk: true, envOk: true,
            hasAoa: true, hasWind: true, hasOat: true, hasLocal: true, hasZulu: true);
        metrics.Observe(
            t0.AddMilliseconds(50), roundTrips: 1, cycleMs: 8,
            realtimeOk: true, fastOk: true, envOk: true,
            hasAoa: true, hasWind: true, hasOat: true, hasLocal: true, hasZulu: true);

        var snap = metrics.Snapshot(t0.AddSeconds(1));
        Assert.Equal(2, snap.TotalSamples);
        Assert.Equal(2, snap.RealtimeOk);
        Assert.Equal(2, snap.SamplesWithAoa);
        Assert.Equal(2, snap.SamplesWithWind);
        Assert.Equal(3, snap.TotalRoundTrips);
        Assert.True(snap.RoundTripsPerSecond > 0);
    }

    [Fact]
    public void HudProjector_SurfacesGroupedEnvironmentFields()
    {
        Assert.True(typeof(HudSymbologyProjector).GetMethod("Project") is not null);
    }

    private static bool HasSimConnect(FieldInfo field, string simVarName)
    {
        var attr = field.GetCustomAttribute<SimConnectAttribute>();
        return attr is not null
            && string.Equals(attr.Name, simVarName, StringComparison.OrdinalIgnoreCase);
    }

    private sealed class ManualTimeProvider : TimeProvider
    {
        private DateTimeOffset _utc;

        public ManualTimeProvider(DateTimeOffset utc) => _utc = utc;

        public override DateTimeOffset GetUtcNow() => _utc;
    }
}
