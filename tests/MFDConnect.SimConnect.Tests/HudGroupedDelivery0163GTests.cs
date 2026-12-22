using System.Reflection;
using MFDConnect.Shared;
using MFDConnect.Shared.Models.SimConnectCatalog;
using MFDConnect.SimConnect;
using SimConnect.NET;

namespace MFDConnect.SimConnect.Tests;

/// <summary>
/// 016.3G — repair grouped SimConnect delivery after the 016.3F blackout.
/// </summary>
public sealed class HudGroupedDelivery0163GTests
{
    [Fact]
    public void ProductInfo_Is_Current()
    {
        Assert.Equal("2.0.0", ProductInfo.Version);
    }

    [Fact]
    public void Structs_ContainOnlyDoubleFields_NoBoolUnits()
    {
        SimConnectHudGroupReader.AssertStructContract(typeof(HudRealtimeBlock));
        SimConnectHudGroupReader.AssertStructContract(typeof(HudFastBlock));
        SimConnectHudGroupReader.AssertStructContract(typeof(HudEnvironmentBlock));
        SimConnectHudGroupReader.AssertStructContract(typeof(HudRealtimeMinimalBlock));
    }

    [Fact]
    public void RealtimeBlock_HasNoBoolSimVars()
    {
        Assert.DoesNotContain(
            typeof(HudRealtimeBlock).GetFields(BindingFlags.Instance | BindingFlags.Public),
            f =>
            {
                var a = f.GetCustomAttribute<SimConnectAttribute>();
                return string.Equals(a?.Unit, "bool", StringComparison.OrdinalIgnoreCase);
            });
    }

    [Fact]
    public void FastBlock_HasNoAutopilotBools()
    {
        var names = typeof(HudFastBlock).GetFields(BindingFlags.Instance | BindingFlags.Public)
            .Select(f => f.GetCustomAttribute<SimConnectAttribute>()!.Name)
            .ToArray();
        Assert.DoesNotContain(names, n => n.Contains("AUTOPILOT", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void RealtimeBlock_OwnsLatitudeLongitude()
    {
        var fields = typeof(HudRealtimeBlock).GetFields(BindingFlags.Instance | BindingFlags.Public);
        Assert.Contains(fields, f => f.GetCustomAttribute<SimConnectAttribute>()!.Name == "PLANE LATITUDE");
        Assert.Contains(fields, f => f.GetCustomAttribute<SimConnectAttribute>()!.Name == "PLANE LONGITUDE");
        var env = typeof(HudEnvironmentBlock).GetFields(BindingFlags.Instance | BindingFlags.Public);
        Assert.DoesNotContain(env, f => f.GetCustomAttribute<SimConnectAttribute>()!.Name == "PLANE LATITUDE");
    }

    [Fact]
    public void EnvironmentFailure_DoesNotClearRealtimeBag()
    {
        var bag = new SimConnectCatalogValueBag();
        var now = DateTimeOffset.Parse("2026-07-24T12:00:00Z");
        var result = new HudGroupReadResult(
            Foundation: new SimConnectAircraftFoundationReader.FoundationSample(
                44, 2, 10000, double.NaN, 1, -2, 180, 175, 250, 255, double.NaN, 500, null),
            Realtime: new HudRealtimeBlock
            {
                PitchDegrees = 1,
                BankDegrees = -2,
                HeadingTrueDegrees = 180,
                HeadingMagneticDegrees = 175,
                IndicatedAirspeedKnots = 250,
                TrueAirspeedKnots = 255,
                AltitudeFeet = 10000,
                IndicatedAltitudeFeet = 10000,
                VerticalSpeedFeetPerMinute = 500,
                AngleOfAttackDegrees = 2.5,
                GForce = 1.1,
                LatitudeDegrees = 44,
                LongitudeDegrees = 2,
            },
            Fast: null,
            Environment: null, // failed independently
            RoundTrips: 2,
            CycleMilliseconds: 10,
            HasAoa: true,
            HasWind: false,
            HasOat: false,
            HasLocal: false,
            HasZulu: false);

        SimConnectHudGroupReader.WriteToBag(bag, result, now);

        Assert.True(bag.TryGet(SimVarIds.AngleOfAttack, out var aoa));
        Assert.Equal(2.5, (double)aoa.Value!);
        Assert.True(bag.TryGet(SimVarIds.IndicatedAltitude, out var alt));
        Assert.Equal(10000d, (double)alt.Value!);
        Assert.False(bag.TryGet(SimVarIds.AmbientWindVelocity, out _));
        Assert.False(bag.TryGet(SimVarIds.ZuluTime, out _));
    }

    [Fact]
    public void EnvironmentSuccess_WritesWindOatClocks()
    {
        var bag = new SimConnectCatalogValueBag();
        var now = DateTimeOffset.Parse("2026-07-24T12:00:00Z");
        var result = new HudGroupReadResult(
            Foundation: new SimConnectAircraftFoundationReader.FoundationSample(
                44, 2, 10000, 9000, 0, 0, 90, 90, 200, 200, 190, 0, null),
            Realtime: new HudRealtimeBlock
            {
                IndicatedAirspeedKnots = 200,
                IndicatedAltitudeFeet = 10000,
                LatitudeDegrees = 44,
                LongitudeDegrees = 2,
            },
            Fast: new HudFastBlock { Mach = 0.4, GroundSpeedKnots = 190, RadioHeightFeet = 9000 },
            Environment: new HudEnvironmentBlock
            {
                WindVelocityKnots = 12,
                WindDirectionDegreesTrue = 270,
                AmbientTemperatureCelsius = -5,
                SeaLevelPressureMillibars = 1013,
                LocalTimeSeconds = 3600,
                ZuluTimeSeconds = 7200,
            },
            RoundTrips: 3,
            CycleMilliseconds: 12,
            HasAoa: false,
            HasWind: true,
            HasOat: true,
            HasLocal: true,
            HasZulu: true);

        SimConnectHudGroupReader.WriteToBag(bag, result, now);
        Assert.True(bag.TryGet(SimVarIds.AmbientWindVelocity, out var w));
        Assert.Equal(12d, (double)w.Value!);
        Assert.True(bag.TryGet(SimVarIds.AmbientTemperature, out var t));
        Assert.Equal(-5d, (double)t.Value!);
        Assert.True(bag.TryGet(SimVarIds.LocalTime, out _));
        Assert.True(bag.TryGet(SimVarIds.ZuluTime, out _));
        Assert.True(bag.TryGet(SimVarIds.Mach, out var m));
        Assert.Equal(0.4, (double)m.Value!);
    }

    [Fact]
    public void CoveredCatalogIds_DoNotIncludeAutopilotBools()
    {
        Assert.DoesNotContain(SimVarIds.AutopilotMaster, SimConnectHudGroupReader.CoveredCatalogIds);
        Assert.DoesNotContain(SimVarIds.AutothrottleActive, SimConnectHudGroupReader.CoveredCatalogIds);
    }

    [Fact]
    public void LayoutSize_IsMultipleOfEight()
    {
        // Natural double packing — each field 8 bytes, no Pack=1.
        Assert.Equal(0, System.Runtime.InteropServices.Marshal.SizeOf<HudRealtimeBlock>() % 8);
        Assert.Equal(0, System.Runtime.InteropServices.Marshal.SizeOf<HudFastBlock>() % 8);
        Assert.Equal(0, System.Runtime.InteropServices.Marshal.SizeOf<HudEnvironmentBlock>() % 8);
        Assert.Equal(13 * 8, System.Runtime.InteropServices.Marshal.SizeOf<HudRealtimeBlock>());
        Assert.Equal(5 * 8, System.Runtime.InteropServices.Marshal.SizeOf<HudFastBlock>());
        Assert.Equal(6 * 8, System.Runtime.InteropServices.Marshal.SizeOf<HudEnvironmentBlock>());
    }
}
