using System.Collections.Immutable;
using MFDConnect.Core.Aircraft;
using MFDConnect.Core.Telemetry;
using MFDConnect.Shared.Models.Telemetry;
using DomainAircraftState = MFDConnect.Shared.Models.AircraftState.AircraftState;

namespace MFDConnect.Core.Tests;

public sealed class AircraftStateProjectorTests
{
    private static readonly DateTimeOffset At = DateTimeOffset.Parse("2026-07-20T14:00:00Z");

    [Fact]
    public void Project_CompleteSnapshot_MapsAllFacetsAndPreservesQuality()
    {
        var snapshot = FakeAircraftSnapshotFactory.Create(
            sequence: 42,
            At,
            new FakeTelemetryOptions
            {
                AutoPublishSnapshots = false,
                AutoGenerateSamples = false,
                SnapshotPeriod = Timeout.InfiniteTimeSpan,
                GenerationPeriod = Timeout.InfiniteTimeSpan,
                NominalPublishHz = 20,
            },
            publishHz: 20);

        var state = AircraftStateProjector.Project(snapshot, SimulatorConnectionState.Connected, At);

        Assert.Equal(42, state.Metadata.Sequence);
        Assert.Equal(At, state.Metadata.PublishedAtUtc);
        Assert.Equal(snapshot.Metadata.CapturedAtUtc, state.Metadata.SourceCapturedAtUtc);
        Assert.Equal(snapshot.Metadata.SourcePublishHz, state.Metadata.SourcePublishHz);
        Assert.Equal(SimulatorConnectionState.Connected, state.Meta.ConnectionState);
        Assert.Equal(Shared.Models.AircraftState.AircraftStateAvailability.Ready, state.Meta.Availability);
        Assert.Equal(Shared.Models.AircraftState.AircraftDegradationLevel.None, state.Meta.Degradation);

        Assert.Equal(snapshot.Session.Title, state.Identity.Title);
        Assert.Equal(snapshot.Session.AircraftTitle, state.Identity.AircraftTitle);
        Assert.Equal(snapshot.Time.ZuluTime, state.Time.ZuluTime);
        Assert.Equal(snapshot.Position.PitchDegrees, state.Attitude.PitchDegrees);
        Assert.Equal(snapshot.Position.BankDegrees, state.Attitude.BankDegrees);
        Assert.Equal(snapshot.Position.HeadingTrueDegrees, state.Attitude.HeadingTrueDegrees);
        Assert.Equal(snapshot.Position.LatitudeDegrees, state.Position.LatitudeDegrees);
        Assert.Equal(snapshot.Position.LongitudeDegrees, state.Position.LongitudeDegrees);
        Assert.Equal(snapshot.Speeds.IndicatedAirspeedKnots, state.Speeds.IndicatedAirspeedKnots);
        Assert.Equal(snapshot.Altitude.IndicatedAltitudeFeet, state.Altitude.IndicatedAltitudeFeet);
        Assert.Equal(snapshot.Environment.WindVelocityKnots, state.Environment.WindVelocityKnots);
        Assert.Equal(snapshot.FlightPhase.SurfaceState, state.FlightPhase.SurfaceState);
        Assert.Equal(snapshot.Engines.EngineCount, state.Engines.EngineCount);
        Assert.True(
            snapshot.Engines.GenericPowerNormalized.SequenceEqual(state.Engines.GenericPowerNormalized));
        Assert.Equal(snapshot.FlightControls.ElevatorNormalized, state.FlightControls.ElevatorNormalized);
        Assert.Equal(snapshot.Navigation.NextWaypointIdent, state.Navigation.NextWaypointIdent);
    }

    [Fact]
    public void Project_SplitsPositionOrientationIntoAttitudeAndPosition()
    {
        var snapshot = CreatePartialSnapshot(
            pitch: TelemetryValue<double>.Current(5, At),
            bank: TelemetryValue<double>.NeverReceived(),
            headingTrue: TelemetryValue<double>.NeverReceived(),
            lat: TelemetryValue<double>.Current(48.0, At),
            lon: TelemetryValue<double>.Current(2.0, At),
            ias: TelemetryValue<double>.NeverReceived(),
            indicatedAlt: TelemetryValue<double>.NeverReceived());

        var state = AircraftStateProjector.Project(snapshot, SimulatorConnectionState.Connected, At);

        Assert.Equal(5.0, state.Attitude.PitchDegrees.Value);
        Assert.False(state.Attitude.BankDegrees.HasValue);
        Assert.Equal(48.0, state.Position.LatitudeDegrees.Value);
        Assert.Equal(2.0, state.Position.LongitudeDegrees.Value);
        Assert.Equal(
            Shared.Models.AircraftState.AircraftStateAvailability.Partial,
            state.Meta.Availability);
    }

    [Fact]
    public void Project_NeverReceivedKernel_DoesNotInventZeros()
    {
        var snapshot = FakeAircraftSnapshotFactory.CreateNeverReceivedKernel(7, At);
        var state = AircraftStateProjector.Project(snapshot, SimulatorConnectionState.Connected, At);

        Assert.False(state.Identity.Title.HasValue);
        Assert.False(state.Attitude.PitchDegrees.HasValue);
        Assert.False(state.Speeds.IndicatedAirspeedKnots.HasValue);
        Assert.Equal(TelemetryValueQuality.NeverReceived, state.Speeds.IndicatedAirspeedKnots.Quality);
        Assert.Equal(0.0, state.Speeds.IndicatedAirspeedKnots.Value); // default, not HasValue
        Assert.False(state.Speeds.IndicatedAirspeedKnots.HasValue);
        Assert.Equal(
            Shared.Models.AircraftState.AircraftStateAvailability.Unavailable,
            state.Meta.Availability);
        Assert.Equal(
            Shared.Models.AircraftState.AircraftDegradationLevel.Hard,
            state.Meta.Degradation);
    }

    [Fact]
    public void Project_IsDeterministic_SameInputsSameOutput()
    {
        var snapshot = FakeAircraftSnapshotFactory.Create(
            3,
            At,
            new FakeTelemetryOptions
            {
                AutoPublishSnapshots = false,
                AutoGenerateSamples = false,
                SnapshotPeriod = Timeout.InfiniteTimeSpan,
                GenerationPeriod = Timeout.InfiniteTimeSpan,
            });

        var a = AircraftStateProjector.Project(snapshot, SimulatorConnectionState.Connected, At);
        var b = AircraftStateProjector.Project(snapshot, SimulatorConnectionState.Connected, At);

        Assert.Equal(a, b);
    }

    [Fact]
    public void Project_DoesNotMutateSourceSnapshot()
    {
        var snapshot = FakeAircraftSnapshotFactory.Create(
            5,
            At,
            new FakeTelemetryOptions
            {
                AutoPublishSnapshots = false,
                AutoGenerateSamples = false,
                SnapshotPeriod = Timeout.InfiniteTimeSpan,
                GenerationPeriod = Timeout.InfiniteTimeSpan,
            });
        var before = snapshot;

        _ = AircraftStateProjector.Project(snapshot, SimulatorConnectionState.Connected, At);

        Assert.Equal(before, snapshot);
    }

    [Fact]
    public void RebindMeta_PreservesFieldsAndSequence_UpdatesAggregateOnly()
    {
        var snapshot = FakeAircraftSnapshotFactory.Create(
            9,
            At,
            new FakeTelemetryOptions
            {
                AutoPublishSnapshots = false,
                AutoGenerateSamples = false,
                SnapshotPeriod = Timeout.InfiniteTimeSpan,
                GenerationPeriod = Timeout.InfiniteTimeSpan,
            });
        var original = AircraftStateProjector.Project(snapshot, SimulatorConnectionState.Connected, At);
        var later = At.AddSeconds(1);

        var rebound = AircraftStateProjector.RebindMeta(original, SimulatorConnectionState.Degraded, later);

        Assert.Equal(original.Metadata.Sequence, rebound.Metadata.Sequence);
        Assert.Equal(later, rebound.Metadata.PublishedAtUtc);
        Assert.Equal(original.Attitude, rebound.Attitude);
        Assert.Equal(original.Position, rebound.Position);
        Assert.Equal(SimulatorConnectionState.Degraded, rebound.Meta.ConnectionState);
        Assert.Equal(
            Shared.Models.AircraftState.AircraftDegradationLevel.Soft,
            rebound.Meta.Degradation);
        Assert.NotEqual(original, rebound);
    }

    [Fact]
    public void ProjectedStates_HaveStructuralEquality()
    {
        var snapshot = FakeAircraftSnapshotFactory.Create(
            1,
            At,
            new FakeTelemetryOptions
            {
                AutoPublishSnapshots = false,
                AutoGenerateSamples = false,
                SnapshotPeriod = Timeout.InfiniteTimeSpan,
                GenerationPeriod = Timeout.InfiniteTimeSpan,
            });
        DomainAircraftState left = AircraftStateProjector.Project(snapshot, SimulatorConnectionState.Connected, At);
        DomainAircraftState right = AircraftStateProjector.Project(snapshot, SimulatorConnectionState.Connected, At);

        Assert.Equal(left, right);
        Assert.Equal(left with { }, right);
        Assert.NotEqual(left, left with { Metadata = left.Metadata with { Sequence = 99 } });
    }

    internal static AircraftStateSnapshot CreatePartialSnapshot(
        TelemetryValue<double> pitch,
        TelemetryValue<double> bank,
        TelemetryValue<double> headingTrue,
        TelemetryValue<double> lat,
        TelemetryValue<double> lon,
        TelemetryValue<double> ias,
        TelemetryValue<double> indicatedAlt)
    {
        var never = TelemetryValue<double>.NeverReceived();
        var neverInt = TelemetryValue<int>.NeverReceived();
        var neverBool = TelemetryValue<bool>.NeverReceived();
        var neverString = TelemetryValue<string>.NeverReceived();
        var neverTime = TelemetryValue<DateTimeOffset>.NeverReceived();
        var neverSurface = TelemetryValue<AircraftSurfaceState>.NeverReceived();

        return new AircraftStateSnapshot(
            Metadata: new TelemetrySnapshotMetadata(3, At, null, 10),
            Session: new SimulatorSessionIdentity(neverString, neverString, neverString, neverBool),
            Time: new SimulatorTimeData(neverTime, neverTime),
            Position: new AircraftPositionOrientation(
                lat, lon, never, pitch, bank, headingTrue, never),
            Speeds: new AircraftSpeeds(ias, never, never, never),
            Altitude: new AircraftAltitude(indicatedAlt, never, never),
            Environment: new AircraftEnvironment(never, never, never, never),
            FlightPhase: new AircraftFlightPhase(neverSurface),
            Engines: new AircraftEnginesGeneric(neverInt, []),
            FlightControls: new AircraftFlightControlsGeneric(never, never, never, never),
            Navigation: new AircraftBasicNavigation(neverString, never, neverString));
    }
}
