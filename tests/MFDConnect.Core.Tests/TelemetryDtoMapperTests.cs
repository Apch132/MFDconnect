using MFDConnect.Core.Fakes;
using MFDConnect.Core.Telemetry;
using MFDConnect.Shared.Models.Telemetry;
using MFDConnect.Shared.Models.Telemetry.Raw;

namespace MFDConnect.Core.Tests;

public sealed class TelemetryDtoMapperTests
{
    private static readonly DateTimeOffset T0 = DateTimeOffset.Parse("2026-07-20T01:00:00Z");
    private static readonly TimeSpan Freshness = TimeSpan.FromMilliseconds(250);

    private static RawTelemetryFrame NominalFrame(DateTimeOffset at, long seq = 1) =>
        new(
            FrameSequence: seq,
            SourceTimestampUtc: at,
            SimulatorPresent: true,
            SessionTitle: RawTelemetryValue<string>.Received("Session", at),
            AircraftTitle: RawTelemetryValue<string>.Received("C172", at),
            AtcId: RawTelemetryValue<string>.Received("N1", at),
            IsReplay: RawTelemetryValue<bool>.Received(false, at),
            ZuluTime: RawTelemetryValue<DateTimeOffset>.Received(at, at),
            LocalTime: RawTelemetryValue<DateTimeOffset>.Received(at.ToOffset(TimeSpan.FromHours(-8)), at),
            LatitudeDegrees: RawTelemetryValue<double>.Received(47.45, at),
            LongitudeDegrees: RawTelemetryValue<double>.Received(-122.30, at),
            AltitudeFeet: RawTelemetryValue<double>.Received(1200, at),
            PitchDegrees: RawTelemetryValue<double>.Received(2.5, at),
            BankDegrees: RawTelemetryValue<double>.Received(-1.0, at),
            HeadingTrueDegrees: RawTelemetryValue<double>.Received(90, at),
            HeadingMagneticDegrees: RawTelemetryValue<double>.Received(88, at),
            IndicatedAirspeedKnots: RawTelemetryValue<double>.Received(110, at),
            TrueAirspeedKnots: RawTelemetryValue<double>.Received(115, at),
            GroundSpeedKnots: RawTelemetryValue<double>.Received(108, at),
            VerticalSpeedFeetPerMinute: RawTelemetryValue<double>.Received(500, at),
            IndicatedAltitudeFeet: RawTelemetryValue<double>.Received(1200, at),
            RadioAltitudeFeet: RawTelemetryValue<double>.TemporarilyUnavailable(at),
            PressureAltitudeFeet: RawTelemetryValue<double>.Received(1150, at),
            WindVelocityKnots: RawTelemetryValue<double>.Received(12, at),
            WindDirectionDegreesTrue: RawTelemetryValue<double>.Received(270, at),
            AmbientTemperatureCelsius: RawTelemetryValue<double>.Received(15, at),
            SeaLevelPressureMillibars: RawTelemetryValue<double>.Received(1013.25, at),
            OnGround: RawTelemetryValue<bool>.Received(false, at),
            EngineCount: RawTelemetryValue<int>.Received(1, at),
            ThrottleNormalized: RawTelemetryValue<double>.Received(0.7, at),
            EngineRpmOrN1Normalized: RawTelemetryValue<double>.Received(0.65, at),
            ElevatorNormalized: RawTelemetryValue<double>.Received(0.0, at),
            AileronNormalized: RawTelemetryValue<double>.Received(0.0, at),
            RudderNormalized: RawTelemetryValue<double>.Received(0.0, at),
            ElevatorTrimNormalized: RawTelemetryValue<double>.Received(0.1, at),
            NextWaypointIdent: RawTelemetryValue<string>.Received("SEA", at),
            DistanceToWaypointNauticalMiles: RawTelemetryValue<double>.Received(10, at),
            GpsModeLabel: RawTelemetryValue<string>.Received("GPS", at));

    [Fact]
    public void Map_Nominal_ProducesCurrentKernel()
    {
        var snap = TelemetryDtoMapper.Map(NominalFrame(T0), 1, T0, 20, T0, Freshness);

        Assert.Equal(1, snap.Metadata.Sequence);
        Assert.Equal(T0, snap.Metadata.CapturedAtUtc);
        Assert.Equal(T0, snap.Metadata.SourceTimestampUtc);
        Assert.Equal(TelemetryValueQuality.Current, snap.Position.LatitudeDegrees.Quality);
        Assert.Equal(47.45, snap.Position.LatitudeDegrees.Value);
        Assert.Equal(-122.30, snap.Position.LongitudeDegrees.Value);
        Assert.Equal(2.5, snap.Position.PitchDegrees.Value);
        Assert.Equal(-1.0, snap.Position.BankDegrees.Value);
        Assert.Equal(90, snap.Position.HeadingTrueDegrees.Value);
        Assert.Equal(110, snap.Speeds.IndicatedAirspeedKnots.Value);
        Assert.Equal(108, snap.Speeds.GroundSpeedKnots.Value);
        Assert.Equal(500, snap.Speeds.VerticalSpeedFeetPerMinute.Value);
        Assert.Equal(1200, snap.Altitude.IndicatedAltitudeFeet.Value);
        Assert.Equal(TelemetryValueQuality.Unavailable, snap.Altitude.RadioAltitudeFeet.Quality);
        Assert.Equal(12, snap.Environment.WindVelocityKnots.Value);
        Assert.Equal(270, snap.Environment.WindDirectionDegreesTrue.Value);
        Assert.Equal(AircraftSurfaceState.Airborne, snap.FlightPhase.SurfaceState.Value);
        Assert.Equal(0.65, snap.Engines.GenericPowerNormalized[0].Value);
        Assert.False(double.IsNaN(snap.Position.LatitudeDegrees.Value));
        Assert.False(double.IsInfinity(snap.Speeds.IndicatedAirspeedKnots.Value));
    }

    [Fact]
    public void Map_OnGround_MapsSurfaceState()
    {
        var frame = NominalFrame(T0) with { OnGround = RawTelemetryValue<bool>.Received(true, T0) };
        var snap = TelemetryDtoMapper.Map(frame, 1, T0, null, T0, Freshness);
        Assert.Equal(AircraftSurfaceState.OnGround, snap.FlightPhase.SurfaceState.Value);
    }

    [Fact]
    public void Map_Absent_IsNeverReceived()
    {
        var frame = NominalFrame(T0) with
        {
            IndicatedAltitudeFeet = RawTelemetryValue<double>.Absent(),
        };
        var snap = TelemetryDtoMapper.Map(frame, 1, T0, null, T0, Freshness);
        Assert.Equal(TelemetryValueQuality.NeverReceived, snap.Altitude.IndicatedAltitudeFeet.Quality);
        Assert.False(snap.Altitude.IndicatedAltitudeFeet.HasValue);
    }

    [Fact]
    public void Map_Invalid_IsUnavailable_NotZero()
    {
        var frame = NominalFrame(T0) with
        {
            LatitudeDegrees = RawTelemetryValue<double>.Invalid(T0),
        };
        var snap = TelemetryDtoMapper.Map(frame, 1, T0, null, T0, Freshness);
        Assert.Equal(TelemetryValueQuality.Unavailable, snap.Position.LatitudeDegrees.Quality);
        Assert.False(snap.Position.LatitudeDegrees.HasValue);
        Assert.Equal(0.0, snap.Position.LatitudeDegrees.Value); // default, must not be treated as live
    }

    [Fact]
    public void Map_NaN_BecomesUnavailable()
    {
        var frame = NominalFrame(T0) with
        {
            IndicatedAirspeedKnots = RawTelemetryValue<double>.Received(double.NaN, T0),
        };
        var snap = TelemetryDtoMapper.Map(frame, 1, T0, null, T0, Freshness);
        Assert.Equal(TelemetryValueQuality.Unavailable, snap.Speeds.IndicatedAirspeedKnots.Quality);
        Assert.False(snap.Speeds.IndicatedAirspeedKnots.HasValue);
    }

    [Fact]
    public void Map_Infinity_BecomesUnavailable()
    {
        var frame = NominalFrame(T0) with
        {
            AltitudeFeet = RawTelemetryValue<double>.Received(double.PositiveInfinity, T0),
        };
        var snap = TelemetryDtoMapper.Map(frame, 1, T0, null, T0, Freshness);
        Assert.Equal(TelemetryValueQuality.Unavailable, snap.Position.AltitudeFeet.Quality);
    }

    [Fact]
    public void Map_OutOfRange_BecomesUnavailable()
    {
        var frame = NominalFrame(T0) with
        {
            LatitudeDegrees = RawTelemetryValue<double>.Received(95, T0),
            VerticalSpeedFeetPerMinute = RawTelemetryValue<double>.Received(50_000, T0),
        };
        var snap = TelemetryDtoMapper.Map(frame, 1, T0, null, T0, Freshness);
        Assert.Equal(TelemetryValueQuality.Unavailable, snap.Position.LatitudeDegrees.Quality);
        Assert.Equal(TelemetryValueQuality.Unavailable, snap.Speeds.VerticalSpeedFeetPerMinute.Quality);
    }

    [Fact]
    public void Map_Unsupported_Preserved()
    {
        var frame = NominalFrame(T0) with
        {
            NextWaypointIdent = RawTelemetryValue<string>.Unsupported(),
            DistanceToWaypointNauticalMiles = RawTelemetryValue<double>.Unsupported(),
            GpsModeLabel = RawTelemetryValue<string>.Unsupported(),
        };
        var snap = TelemetryDtoMapper.Map(frame, 1, T0, null, T0, Freshness);
        Assert.Equal(TelemetryValueQuality.Unsupported, snap.Navigation.NextWaypointIdent.Quality);
        Assert.Equal(TelemetryValueQuality.Unsupported, snap.Navigation.DistanceToWaypointNauticalMiles.Quality);
        Assert.Equal(TelemetryValueQuality.Unsupported, snap.Navigation.GpsModeLabel.Quality);
    }

    [Fact]
    public void Map_TemporarilyUnavailable_IsUnavailable()
    {
        var frame = NominalFrame(T0) with
        {
            IndicatedAltitudeFeet = RawTelemetryValue<double>.TemporarilyUnavailable(T0),
        };
        var snap = TelemetryDtoMapper.Map(frame, 1, T0, null, T0, Freshness);
        Assert.Equal(TelemetryValueQuality.Unavailable, snap.Altitude.IndicatedAltitudeFeet.Quality);
    }

    [Fact]
    public void Map_Stale_WhenOlderThanFreshnessWindow()
    {
        var received = T0;
        var now = T0 + Freshness + TimeSpan.FromMilliseconds(1);
        var frame = NominalFrame(received);
        var snap = TelemetryDtoMapper.Map(frame, 1, now, null, now, Freshness);
        Assert.Equal(TelemetryValueQuality.Stale, snap.Position.LatitudeDegrees.Quality);
        Assert.True(snap.Position.LatitudeDegrees.HasValue);
        Assert.Equal(47.45, snap.Position.LatitudeDegrees.Value);
    }

    [Fact]
    public void Map_NormalizesHeadingInto0_360()
    {
        var frame = NominalFrame(T0) with
        {
            HeadingTrueDegrees = RawTelemetryValue<double>.Received(-45, T0),
            WindDirectionDegreesTrue = RawTelemetryValue<double>.Received(450, T0),
        };
        var snap = TelemetryDtoMapper.Map(frame, 1, T0, null, T0, Freshness);
        Assert.Equal(315, snap.Position.HeadingTrueDegrees.Value);
        Assert.Equal(90, snap.Environment.WindDirectionDegreesTrue.Value);
    }

    [Fact]
    public void Map_WrapsLongitude()
    {
        var frame = NominalFrame(T0) with
        {
            LongitudeDegrees = RawTelemetryValue<double>.Received(190, T0),
        };
        var snap = TelemetryDtoMapper.Map(frame, 1, T0, null, T0, Freshness);
        Assert.Equal(TelemetryValueQuality.Current, snap.Position.LongitudeDegrees.Quality);
        Assert.Equal(-170, snap.Position.LongitudeDegrees.Value);
    }

    [Fact]
    public void Map_Timestamps_Propagate()
    {
        var source = T0.AddSeconds(3);
        var captured = T0.AddSeconds(3.04);
        var frame = NominalFrame(source);
        var snap = TelemetryDtoMapper.Map(frame, 7, captured, 20, captured, Freshness);
        Assert.Equal(7, snap.Metadata.Sequence);
        Assert.Equal(captured, snap.Metadata.CapturedAtUtc);
        Assert.Equal(source, snap.Metadata.SourceTimestampUtc);
        Assert.Equal(source, snap.Position.LatitudeDegrees.ReceivedAtUtc);
    }

    [Fact]
    public void Map_IsPure_SameInputSameOutput()
    {
        var frame = NominalFrame(T0);
        var a = TelemetryDtoMapper.Map(frame, 1, T0, 20, T0, Freshness);
        var b = TelemetryDtoMapper.Map(frame, 1, T0, 20, T0, Freshness);
        Assert.Equal(a.Metadata, b.Metadata);
        Assert.Equal(a.Position, b.Position);
        Assert.Equal(a.Speeds, b.Speeds);
        Assert.Equal(a.Altitude, b.Altitude);
        Assert.Equal(a.Environment, b.Environment);
        Assert.Equal(a.FlightPhase, b.FlightPhase);
        Assert.Equal(a.Engines.EngineCount, b.Engines.EngineCount);
        Assert.Equal(a.Engines.GenericPowerNormalized[0], b.Engines.GenericPowerNormalized[0]);
        Assert.Equal(a.Navigation, b.Navigation);
    }

    [Fact]
    public void FakeFactory_ReusesSharedMapper()
    {
        var options = new FakeTelemetryOptions
        {
            AutoPublishSnapshots = false,
            AutoGenerateSamples = false,
            SnapshotPeriod = Timeout.InfiniteTimeSpan,
            GenerationPeriod = Timeout.InfiniteTimeSpan,
        };
        var working = new FakeTelemetryWorkingState();
        working.ApplyDeterministicMotion(5, options);
        working.ReceivedAtUtc = T0;

        var viaFactory = FakeAircraftSnapshotFactory.CreateFromWorking(3, T0, options, working, 20, T0);
        var frame = FakeRawTelemetryFrameFactory.Create(5, working, options);
        var viaMapper = TelemetryDtoMapper.Map(frame, 3, T0, 20, T0, options.FreshnessWindow);

        Assert.Equal(viaMapper.Metadata, viaFactory.Metadata);
        Assert.Equal(viaMapper.Position, viaFactory.Position);
        Assert.Equal(viaMapper.Speeds, viaFactory.Speeds);
        Assert.Equal(viaMapper.Altitude, viaFactory.Altitude);
        Assert.Equal(viaMapper.Engines.GenericPowerNormalized[0], viaFactory.Engines.GenericPowerNormalized[0]);
        Assert.Equal(viaMapper.FlightPhase, viaFactory.FlightPhase);
        Assert.Equal(viaMapper.Navigation, viaFactory.Navigation);
    }

    [Fact]
    public async Task FakeProvider_UsesSameMapperPath()
    {
        var options = new FakeTelemetryOptions
        {
            SimulatorAvailableOnStart = true,
            AutoPublishSnapshots = false,
            AutoGenerateSamples = false,
            AutoReconnectOnLoss = false,
            AutoWaitForSimulator = false,
            SnapshotPeriod = Timeout.InfiniteTimeSpan,
            GenerationPeriod = Timeout.InfiniteTimeSpan,
            StartingDelay = TimeSpan.Zero,
            ConnectingDelay = TimeSpan.Zero,
            TimeProvider = new ControllableTimeProvider(T0),
        };

        await using var provider = new FakeTelemetryProvider(options);
        await provider.StartAsync();

        provider.GenerateNextSample(T0);
        var published = provider.PublishCurrentWorkingSnapshot(T0);
        Assert.NotNull(published);

        var working = new FakeTelemetryWorkingState();
        working.ApplyDeterministicMotion(1, options);
        working.ReceivedAtUtc = T0;
        // Connect publishes generation 1 then GenerateNextSample is generation 2.
        working.ApplyDeterministicMotion(provider.GenerationSequence, options);
        working.ReceivedAtUtc = T0;
        var expected = FakeAircraftSnapshotFactory.CreateFromWorking(
            published!.Metadata.Sequence,
            T0,
            options,
            working,
            published.Metadata.SourcePublishHz,
            T0);

        Assert.Equal(expected.Position.LatitudeDegrees, published.Position.LatitudeDegrees);
        Assert.Equal(expected.Speeds.IndicatedAirspeedKnots, published.Speeds.IndicatedAirspeedKnots);
        Assert.Equal(expected.FlightPhase.SurfaceState, published.FlightPhase.SurfaceState);
    }

    [Fact]
    public void Normalizer_DoesNotReplaceInvalidWithZero()
    {
        var raw = RawTelemetryValue<double>.Received(double.NaN, T0);
        var frame = NominalFrame(T0) with { IndicatedAirspeedKnots = raw };
        var normalized = RawTelemetryNormalizer.Normalize(frame);
        Assert.Equal(RawTelemetryValuePresence.Invalid, normalized.IndicatedAirspeedKnots.Presence);
        Assert.False(normalized.IndicatedAirspeedKnots.HasReceivedValue);
    }
}
