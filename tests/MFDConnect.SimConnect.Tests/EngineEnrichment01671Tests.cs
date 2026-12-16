using MFDConnect.Shared.Models.SimConnectCatalog;
using MFDConnect.Shared.Models.Telemetry.Raw;
using MFDConnect.SimConnect;

namespace MFDConnect.SimConnect.Tests;

/// <summary>016.7.1 — additive engine enrichment must not break frame publish.</summary>
public sealed class EngineEnrichment01671Tests
{
    [Fact]
    public void Missing_Engine_Detail_SimVars_Do_Not_Block_Frame()
    {
        var at = DateTimeOffset.UtcNow;
        var sample = new SimConnectAircraftSample(
            CapturedAtUtc: at,
            Title: "Test",
            AtcId: "T1",
            LatitudeDegrees: 0,
            LongitudeDegrees: 0,
            AltitudeFeet: 0,
            PitchDegrees: 0,
            BankDegrees: 0,
            HeadingTrueDegrees: 0,
            HeadingMagneticDegrees: 0,
            IndicatedAirspeedKnots: 0,
            TrueAirspeedKnots: 0,
            GroundSpeedKnots: 0,
            VerticalSpeedFeetPerMinute: 0,
            IndicatedAltitudeFeet: 0,
            RadioAltitudeFeet: 0,
            AmbientTemperatureCelsius: 15,
            SeaLevelPressureMillibars: 1013,
            OnGround: true,
            ThrottleNormalized: 0.3,
            ElevatorNormalized: 0,
            AileronNormalized: 0,
            RudderNormalized: 0,
            ElevatorTrimNormalized: 0,
            EngineCount: 1,
            EngineType: 1,
            EngineGroupLabel: "engine-kernel:turbine",
            Engines:
            [
                new SimConnectEngineSample(
                    PowerNormalized: 0.4,
                    ThrottleNormalized: 0.3,
                    Combustion: 1.0)
                // all enriched fields default NaN / null — must still publish
            ]);

        var frame = SimConnectRawFrameBuilder.ToFrame(1, sample, "session");
        Assert.Equal(1, frame.EngineCount.Value);
        Assert.NotNull(frame.EngineDetailChannels);
        Assert.Single(frame.EngineDetailChannels!);
        Assert.Equal(RawTelemetryValuePresence.Absent, frame.EngineDetailChannels[0].N2Percent.Presence);
        Assert.Equal(RawTelemetryValuePresence.Absent, frame.EngineDetailChannels[0].Afterburner.Presence);
    }

    [Fact]
    public void Catalog_Still_Lists_Engine_Enrichment_Ids()
    {
        Assert.Equal("engines.turb-n2", SimVarIds.TurbEngN2);
        Assert.Equal("engines.afterburner", SimVarIds.TurbEngAfterburner);
        Assert.Equal("engines.torque", SimVarIds.TurbEngTorque);
        Assert.Equal("electrical.apu-generator-active", SimVarIds.ApuGeneratorActive);
    }
}
