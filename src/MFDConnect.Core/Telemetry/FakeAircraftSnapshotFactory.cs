using MFDConnect.Shared.Models.Telemetry;
using MFDConnect.Shared.Models.Telemetry.Raw;

namespace MFDConnect.Core.Telemetry;

/// <summary>
/// Builds reproducible kernel snapshots for the fake provider via the shared raw → DTO mapper.
/// </summary>
public static class FakeAircraftSnapshotFactory
{
    public static AircraftStateSnapshot Create(
        long sequence,
        DateTimeOffset capturedAtUtc,
        FakeTelemetryOptions options,
        double? publishHz = null)
    {
        ArgumentNullException.ThrowIfNull(options);

        var working = new FakeTelemetryWorkingState();
        working.ApplyDeterministicMotion(sequence, options);
        working.ReceivedAtUtc = capturedAtUtc;
        return CreateFromWorking(sequence, capturedAtUtc, options, working, publishHz, freshnessNowUtc: capturedAtUtc);
    }

    internal static AircraftStateSnapshot CreateFromWorking(
        long publishSequence,
        DateTimeOffset capturedAtUtc,
        FakeTelemetryOptions options,
        FakeTelemetryWorkingState working,
        double? publishHz,
        DateTimeOffset freshnessNowUtc)
    {
        ArgumentNullException.ThrowIfNull(options);
        ArgumentNullException.ThrowIfNull(working);

        var frame = FakeRawTelemetryFrameFactory.Create(working.GenerationSequence, working, options);
        return TelemetryDtoMapper.Map(
            frame,
            publishSequence,
            capturedAtUtc,
            publishHz ?? options.NominalPublishHz,
            freshnessNowUtc,
            options.FreshnessWindow);
    }

    public static AircraftStateSnapshot CreateNeverReceivedKernel(long sequence, DateTimeOffset capturedAtUtc)
    {
        var never = TelemetryValue<double>.NeverReceived();
        var neverInt = TelemetryValue<int>.NeverReceived();
        var neverBool = TelemetryValue<bool>.NeverReceived();
        var neverString = TelemetryValue<string>.NeverReceived();
        var neverTime = TelemetryValue<DateTimeOffset>.NeverReceived();
        var neverSurface = TelemetryValue<AircraftSurfaceState>.NeverReceived();

        return new AircraftStateSnapshot(
            Metadata: new TelemetrySnapshotMetadata(sequence, capturedAtUtc, null, null),
            Session: new SimulatorSessionIdentity(neverString, neverString, neverString, neverBool),
            Time: new SimulatorTimeData(neverTime, neverTime),
            Position: new AircraftPositionOrientation(never, never, never, never, never, never, never),
            Speeds: new AircraftSpeeds(never, never, never, never),
            Altitude: new AircraftAltitude(never, never, never),
            Environment: new AircraftEnvironment(never, never, never, never),
            FlightPhase: new AircraftFlightPhase(neverSurface),
            Engines: new AircraftEnginesGeneric(neverInt, []),
            FlightControls: new AircraftFlightControlsGeneric(never, never, never, never),
            Navigation: new AircraftBasicNavigation(neverString, never, neverString));
    }
}
