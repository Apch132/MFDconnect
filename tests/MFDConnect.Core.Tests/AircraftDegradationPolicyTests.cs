using MFDConnect.Core.Aircraft;
using MFDConnect.Core.Telemetry;
using MFDConnect.Shared.Models.AircraftState;
using MFDConnect.Shared.Models.Telemetry;

namespace MFDConnect.Core.Tests;

public sealed class AircraftDegradationPolicyTests
{
    private static readonly DateTimeOffset At = DateTimeOffset.Parse("2026-07-20T14:00:00Z");

    [Theory]
    [InlineData(SimulatorConnectionState.Stopped, AircraftDegradationLevel.Hard)]
    [InlineData(SimulatorConnectionState.Faulted, AircraftDegradationLevel.Hard)]
    [InlineData(SimulatorConnectionState.Starting, AircraftDegradationLevel.Soft)]
    [InlineData(SimulatorConnectionState.WaitingForSimulator, AircraftDegradationLevel.Soft)]
    [InlineData(SimulatorConnectionState.Connecting, AircraftDegradationLevel.Soft)]
    public void EvaluateBeforeProjection_ReflectsConnection(
        SimulatorConnectionState connection,
        AircraftDegradationLevel expectedDegradation)
    {
        var result = AircraftDegradationPolicy.EvaluateBeforeProjection(connection);

        Assert.Equal(AircraftStateAvailability.None, result.Availability);
        Assert.Equal(expectedDegradation, result.Degradation);
    }

    [Fact]
    public void Evaluate_ConnectedCompleteCurrent_IsReadyNone()
    {
        var snapshot = FakeAircraftSnapshotFactory.Create(
            1,
            At,
            QuietOptions());

        var result = AircraftDegradationPolicy.Evaluate(SimulatorConnectionState.Connected, snapshot);

        Assert.Equal(AircraftStateAvailability.Ready, result.Availability);
        Assert.Equal(AircraftDegradationLevel.None, result.Degradation);
    }

    [Fact]
    public void Evaluate_ConnectedPartial_IsPartialSoft()
    {
        var snapshot = AircraftStateProjectorTests.CreatePartialSnapshot(
            pitch: TelemetryValue<double>.Current(5, At),
            bank: TelemetryValue<double>.NeverReceived(),
            headingTrue: TelemetryValue<double>.NeverReceived(),
            lat: TelemetryValue<double>.NeverReceived(),
            lon: TelemetryValue<double>.NeverReceived(),
            ias: TelemetryValue<double>.NeverReceived(),
            indicatedAlt: TelemetryValue<double>.NeverReceived());

        var result = AircraftDegradationPolicy.Evaluate(SimulatorConnectionState.Connected, snapshot);

        Assert.Equal(AircraftStateAvailability.Partial, result.Availability);
        Assert.Equal(AircraftDegradationLevel.Soft, result.Degradation);
    }

    [Fact]
    public void Evaluate_ConnectedEmpty_IsUnavailableHard()
    {
        var snapshot = FakeAircraftSnapshotFactory.CreateNeverReceivedKernel(1, At);

        var result = AircraftDegradationPolicy.Evaluate(SimulatorConnectionState.Connected, snapshot);

        Assert.Equal(AircraftStateAvailability.Unavailable, result.Availability);
        Assert.Equal(AircraftDegradationLevel.Hard, result.Degradation);
    }

    [Fact]
    public void Evaluate_FaultedWithRetainedData_IsUnavailableHard()
    {
        var snapshot = FakeAircraftSnapshotFactory.Create(1, At, QuietOptions());

        var result = AircraftDegradationPolicy.Evaluate(SimulatorConnectionState.Faulted, snapshot);

        Assert.Equal(AircraftStateAvailability.Unavailable, result.Availability);
        Assert.Equal(AircraftDegradationLevel.Hard, result.Degradation);
    }

    [Fact]
    public void Evaluate_DegradedTransportWithData_IsSoft()
    {
        var snapshot = FakeAircraftSnapshotFactory.Create(1, At, QuietOptions());

        var result = AircraftDegradationPolicy.Evaluate(SimulatorConnectionState.Degraded, snapshot);

        Assert.Equal(AircraftStateAvailability.Ready, result.Availability);
        Assert.Equal(AircraftDegradationLevel.Soft, result.Degradation);
    }

    [Fact]
    public void Evaluate_ConnectedWithStaleCoreCells_IsReadySoft()
    {
        var snapshot = AircraftStateProjectorTests.CreatePartialSnapshot(
            pitch: TelemetryValue<double>.Stale(1, At),
            bank: TelemetryValue<double>.Stale(2, At),
            headingTrue: TelemetryValue<double>.Stale(90, At),
            lat: TelemetryValue<double>.Stale(48, At),
            lon: TelemetryValue<double>.Stale(2, At),
            ias: TelemetryValue<double>.Stale(100, At),
            indicatedAlt: TelemetryValue<double>.Stale(3000, At));

        var result = AircraftDegradationPolicy.Evaluate(SimulatorConnectionState.Connected, snapshot);

        Assert.Equal(AircraftStateAvailability.Ready, result.Availability);
        Assert.Equal(AircraftDegradationLevel.Soft, result.Degradation);
    }

    [Fact]
    public void Evaluate_FromProjectedState_MatchesSnapshotPath()
    {
        var snapshot = FakeAircraftSnapshotFactory.Create(2, At, QuietOptions());
        var state = AircraftStateProjector.Project(snapshot, SimulatorConnectionState.Connected, At);

        var fromSnapshot = AircraftDegradationPolicy.Evaluate(SimulatorConnectionState.Reconnecting, snapshot);
        var fromState = AircraftDegradationPolicy.Evaluate(SimulatorConnectionState.Reconnecting, state);

        Assert.Equal(fromSnapshot, fromState);
    }

    [Fact]
    public void CoreSaUsability_RequiresAttitudePositionSpeedsAltitude()
    {
        var ready = AircraftStateProjectorTests.CreatePartialSnapshot(
            pitch: TelemetryValue<double>.Current(0, At),
            bank: TelemetryValue<double>.Current(0, At),
            headingTrue: TelemetryValue<double>.Current(0, At),
            lat: TelemetryValue<double>.Current(0, At),
            lon: TelemetryValue<double>.Current(0, At),
            ias: TelemetryValue<double>.Current(0, At),
            indicatedAlt: TelemetryValue<double>.Current(0, At));

        var usability = AircraftDegradationPolicy.CoreSaUsability.FromSnapshot(ready);

        Assert.True(usability.IsCoreSaReady);
        Assert.True(usability.HasAnyUsableCell);
        Assert.False(usability.HasStaleUsableCell);
    }

    private static FakeTelemetryOptions QuietOptions() =>
        new()
        {
            AutoPublishSnapshots = false,
            AutoGenerateSamples = false,
            SnapshotPeriod = Timeout.InfiniteTimeSpan,
            GenerationPeriod = Timeout.InfiniteTimeSpan,
        };
}
