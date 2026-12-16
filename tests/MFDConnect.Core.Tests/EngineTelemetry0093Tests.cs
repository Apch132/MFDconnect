using MFDConnect.Core.Aircraft;
using MFDConnect.Core.Telemetry;
using MFDConnect.Shared.Models.AircraftState;
using MFDConnect.Shared.Models.Telemetry;
using MFDConnect.Shared.Models.Telemetry.Raw;

namespace MFDConnect.Core.Tests;

/// <summary>009.3 — real engine telemetry mapping / honesty / multi-engine.</summary>
public sealed class EngineTelemetry0093Tests
{
    private static readonly DateTimeOffset T0 = DateTimeOffset.Parse("2026-07-21T12:00:00Z");
    private static readonly TimeSpan Freshness = TimeSpan.FromMilliseconds(250);

    private static RawTelemetryFrame BaseFrame() =>
        new(
            FrameSequence: 1,
            SourceTimestampUtc: T0,
            SimulatorPresent: true,
            SessionTitle: RawTelemetryValue<string>.Received("Session", T0),
            AircraftTitle: RawTelemetryValue<string>.Received("AC", T0),
            AtcId: RawTelemetryValue<string>.Received("N1", T0),
            IsReplay: RawTelemetryValue<bool>.Received(false, T0),
            ZuluTime: RawTelemetryValue<DateTimeOffset>.Unsupported(),
            LocalTime: RawTelemetryValue<DateTimeOffset>.Unsupported(),
            LatitudeDegrees: RawTelemetryValue<double>.Received(47, T0),
            LongitudeDegrees: RawTelemetryValue<double>.Received(-122, T0),
            AltitudeFeet: RawTelemetryValue<double>.Received(1000, T0),
            PitchDegrees: RawTelemetryValue<double>.Received(0, T0),
            BankDegrees: RawTelemetryValue<double>.Received(0, T0),
            HeadingTrueDegrees: RawTelemetryValue<double>.Received(90, T0),
            HeadingMagneticDegrees: RawTelemetryValue<double>.Received(88, T0),
            IndicatedAirspeedKnots: RawTelemetryValue<double>.Received(100, T0),
            TrueAirspeedKnots: RawTelemetryValue<double>.Received(105, T0),
            GroundSpeedKnots: RawTelemetryValue<double>.Received(98, T0),
            VerticalSpeedFeetPerMinute: RawTelemetryValue<double>.Received(0, T0),
            IndicatedAltitudeFeet: RawTelemetryValue<double>.Received(1000, T0),
            RadioAltitudeFeet: RawTelemetryValue<double>.Received(900, T0),
            PressureAltitudeFeet: RawTelemetryValue<double>.Unsupported(),
            WindVelocityKnots: RawTelemetryValue<double>.Unsupported(),
            WindDirectionDegreesTrue: RawTelemetryValue<double>.Unsupported(),
            AmbientTemperatureCelsius: RawTelemetryValue<double>.Received(15, T0),
            SeaLevelPressureMillibars: RawTelemetryValue<double>.Received(1013, T0),
            OnGround: RawTelemetryValue<bool>.Received(false, T0),
            EngineCount: RawTelemetryValue<int>.Absent(),
            ThrottleNormalized: RawTelemetryValue<double>.Absent(),
            EngineRpmOrN1Normalized: RawTelemetryValue<double>.Absent(),
            ElevatorNormalized: RawTelemetryValue<double>.Absent(),
            AileronNormalized: RawTelemetryValue<double>.Absent(),
            RudderNormalized: RawTelemetryValue<double>.Absent(),
            ElevatorTrimNormalized: RawTelemetryValue<double>.Absent(),
            NextWaypointIdent: RawTelemetryValue<string>.Unsupported(),
            DistanceToWaypointNauticalMiles: RawTelemetryValue<double>.Unsupported(),
            GpsModeLabel: RawTelemetryValue<string>.Unsupported());

    [Fact]
    public void Map_ZeroEngines_EmptyPower()
    {
        var frame = BaseFrame() with
        {
            EngineCount = RawTelemetryValue<int>.Received(0, T0),
            EnginePowerChannels = Array.Empty<RawTelemetryValue<double>>(),
            EngineGroupLabel = "engine-kernel:none",
        };

        var snap = TelemetryDtoMapper.Map(frame, 1, T0, 20, T0, Freshness);
        Assert.Equal(0, snap.Engines.EngineCount.Value);
        Assert.Empty(snap.Engines.GenericPowerNormalized);
    }

    [Fact]
    public void Map_SinglePiston_UsesRpmChannel()
    {
        var frame = BaseFrame() with
        {
            EngineCount = RawTelemetryValue<int>.Received(1, T0),
            EnginePowerChannels = [RawTelemetryValue<double>.Received(0.55, T0)],
            EngineThrottleChannels = [RawTelemetryValue<double>.Received(0.7, T0)],
            EngineCombustionChannels = [RawTelemetryValue<bool>.Received(true, T0)],
            EngineGroupLabel = "engine-kernel:piston",
        };

        var snap = TelemetryDtoMapper.Map(frame, 1, T0, 20, T0, Freshness);
        Assert.Equal(1, snap.Engines.EngineCount.Value);
        Assert.Single(snap.Engines.GenericPowerNormalized);
        Assert.Equal(0.55, snap.Engines.GenericPowerNormalized[0].Value);
        Assert.True(snap.Engines.CombustionOrEmpty[0].Value);
        Assert.Equal(0.7, snap.Engines.ThrottleOrEmpty[0].Value);
        Assert.Equal("engine-kernel:piston", snap.Engines.EngineGroupLabel);
    }

    [Fact]
    public void Map_Twin_SeparatesIndex1And2()
    {
        var frame = BaseFrame() with
        {
            EngineCount = RawTelemetryValue<int>.Received(2, T0),
            EnginePowerChannels =
            [
                RawTelemetryValue<double>.Received(0.40, T0),
                RawTelemetryValue<double>.Received(0.80, T0),
            ],
            EngineThrottleChannels =
            [
                RawTelemetryValue<double>.Received(0.35, T0),
                RawTelemetryValue<double>.Received(0.90, T0),
            ],
            EngineCombustionChannels =
            [
                RawTelemetryValue<bool>.Received(true, T0),
                RawTelemetryValue<bool>.Received(false, T0),
            ],
            EngineGroupLabel = "engine-kernel:turbine",
        };

        var snap = TelemetryDtoMapper.Map(frame, 1, T0, 20, T0, Freshness);
        Assert.Equal(2, snap.Engines.EngineCount.Value);
        Assert.Equal(2, snap.Engines.GenericPowerNormalized.Count);
        Assert.Equal(0.40, snap.Engines.GenericPowerNormalized[0].Value);
        Assert.Equal(0.80, snap.Engines.GenericPowerNormalized[1].Value);
        Assert.True(snap.Engines.CombustionOrEmpty[0].Value);
        Assert.False(snap.Engines.CombustionOrEmpty[1].Value);
    }

    [Fact]
    public void Map_UnsupportedPower_FallsBackToThrottle()
    {
        var frame = BaseFrame() with
        {
            EngineCount = RawTelemetryValue<int>.Received(1, T0),
            EngineRpmOrN1Normalized = RawTelemetryValue<double>.Unsupported(),
            ThrottleNormalized = RawTelemetryValue<double>.Received(0.62, T0),
        };

        var snap = TelemetryDtoMapper.Map(frame, 1, T0, 20, T0, Freshness);
        Assert.Single(snap.Engines.GenericPowerNormalized);
        Assert.Equal(0.62, snap.Engines.GenericPowerNormalized[0].Value);
        Assert.Equal(TelemetryValueQuality.Current, snap.Engines.GenericPowerNormalized[0].Quality);
    }

    [Fact]
    public void Map_ChannelAbsentPower_FallsBackToThrottle_NoInvention()
    {
        var frame = BaseFrame() with
        {
            EngineCount = RawTelemetryValue<int>.Received(1, T0),
            EnginePowerChannels = [RawTelemetryValue<double>.Absent()],
            EngineThrottleChannels = [RawTelemetryValue<double>.Received(0.33, T0)],
        };

        var snap = TelemetryDtoMapper.Map(frame, 1, T0, 20, T0, Freshness);
        Assert.Equal(0.33, snap.Engines.GenericPowerNormalized[0].Value);
    }

    [Fact]
    public void Map_UnavailablePowerAndThrottle_DoesNotInventZero()
    {
        var frame = BaseFrame() with
        {
            EngineCount = RawTelemetryValue<int>.Received(1, T0),
            EnginePowerChannels = [RawTelemetryValue<double>.Absent()],
            EngineThrottleChannels = [RawTelemetryValue<double>.Absent()],
        };

        var snap = TelemetryDtoMapper.Map(frame, 1, T0, 20, T0, Freshness);
        Assert.Single(snap.Engines.GenericPowerNormalized);
        Assert.False(snap.Engines.GenericPowerNormalized[0].HasValue);
        Assert.Equal(TelemetryValueQuality.NeverReceived, snap.Engines.GenericPowerNormalized[0].Quality);
    }

    [Fact]
    public void Map_CombustionActiveAndInactive()
    {
        var frame = BaseFrame() with
        {
            EngineCount = RawTelemetryValue<int>.Received(2, T0),
            EnginePowerChannels =
            [
                RawTelemetryValue<double>.Received(0.5, T0),
                RawTelemetryValue<double>.Received(0.1, T0),
            ],
            EngineCombustionChannels =
            [
                RawTelemetryValue<bool>.Received(true, T0),
                RawTelemetryValue<bool>.Received(false, T0),
            ],
        };

        var snap = TelemetryDtoMapper.Map(frame, 1, T0, 20, T0, Freshness);
        Assert.True(snap.Engines.CombustionOrEmpty[0].Value);
        Assert.False(snap.Engines.CombustionOrEmpty[1].Value);
    }

    [Fact]
    public void Projector_MapsRawEnginesIntoAircraftState()
    {
        var frame = BaseFrame() with
        {
            EngineCount = RawTelemetryValue<int>.Received(2, T0),
            EnginePowerChannels =
            [
                RawTelemetryValue<double>.Received(0.2, T0),
                RawTelemetryValue<double>.Received(0.9, T0),
            ],
            EngineThrottleChannels =
            [
                RawTelemetryValue<double>.Received(0.25, T0),
                RawTelemetryValue<double>.Received(0.85, T0),
            ],
            EngineCombustionChannels =
            [
                RawTelemetryValue<bool>.Received(true, T0),
                RawTelemetryValue<bool>.Received(true, T0),
            ],
            EngineGroupLabel = "engine-kernel:turboprop",
        };

        var snap = TelemetryDtoMapper.Map(frame, 3, T0, 20, T0, Freshness);
        var domain = AircraftStateProjector.Project(snap, SimulatorConnectionState.Connected, T0);

        Assert.Equal(2, domain.Engines.EngineCount.Value);
        Assert.Equal(2, domain.Engines.GenericPowerNormalized.Length);
        Assert.Equal(0.2, domain.Engines.GenericPowerNormalized[0].Value);
        Assert.Equal(0.9, domain.Engines.GenericPowerNormalized[1].Value);
        Assert.Equal("engine-kernel:turboprop", domain.Engines.EngineGroupLabel);
        Assert.Equal(0.25, domain.Engines.ThrottleOrEmpty[0].Value);
    }

    [Fact]
    public void PreferPowerOrThrottle_NeverUsesUnsupportedPowerOverLiveThrottle()
    {
        var power = TelemetryValue<double>.Unsupported();
        var throttle = TelemetryValue<double>.Current(0.44, T0);
        var preferred = TelemetryDtoMapper.PreferPowerOrThrottle(power, throttle);
        Assert.Equal(0.44, preferred.Value);
        Assert.Equal(TelemetryValueQuality.Current, preferred.Quality);
    }
}
