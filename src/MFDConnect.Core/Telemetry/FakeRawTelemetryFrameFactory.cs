using MFDConnect.Shared.Models.Telemetry;
using MFDConnect.Shared.Models.Telemetry.Raw;

namespace MFDConnect.Core.Telemetry;

/// <summary>
/// Builds a raw ingress frame from the Fake working sample.
/// Fake invents offline scenario values here; the shared mapper never invents.
/// </summary>
internal static class FakeRawTelemetryFrameFactory
{
    public static RawTelemetryFrame Create(
        long frameSequence,
        FakeTelemetryWorkingState working,
        FakeTelemetryOptions options)
    {
        ArgumentNullException.ThrowIfNull(working);
        ArgumentNullException.ThrowIfNull(options);

        var received = working.ReceivedAtUtc;

        RawTelemetryValue<T> Cell<T>(T value) => RawTelemetryValue<T>.Received(value, received);

        RawTelemetryValue<double> indicatedAltitude;
        if (working.IndicatedAltitudeNeverReceived)
        {
            indicatedAltitude = RawTelemetryValue<double>.Absent();
        }
        else if (working.IndicatedAltitudeUnavailable)
        {
            indicatedAltitude = RawTelemetryValue<double>.TemporarilyUnavailable(received);
        }
        else
        {
            indicatedAltitude = Cell(working.AltitudeFeet);
        }

        RawTelemetryValue<string> nextWaypoint;
        RawTelemetryValue<double> distance;
        RawTelemetryValue<string> gpsMode;
        if (working.NavigationUnsupported)
        {
            nextWaypoint = RawTelemetryValue<string>.Unsupported();
            distance = RawTelemetryValue<double>.Unsupported();
            gpsMode = RawTelemetryValue<string>.Unsupported();
        }
        else
        {
            nextWaypoint = Cell(working.NextWaypointIdent ?? string.Empty);
            distance = Cell(working.DistanceToWaypointNm);
            gpsMode = Cell(working.GpsMode);
        }

        var positionReceived = working.ForcePositionStaleReceivedAtUtc ?? received;
        RawTelemetryValue<T> PositionCell<T>(T value) =>
            RawTelemetryValue<T>.Received(value, positionReceived);

        return new RawTelemetryFrame(
            FrameSequence: frameSequence,
            SourceTimestampUtc: received,
            SimulatorPresent: true,
            SessionTitle: Cell(working.SessionTitle),
            AircraftTitle: Cell(working.AircraftTitle),
            AtcId: Cell(working.AtcId),
            IsReplay: Cell(false),
            ZuluTime: Cell(received),
            LocalTime: Cell(received.ToOffset(TimeSpan.FromHours(-8))),
            LatitudeDegrees: PositionCell(working.LatitudeDegrees),
            LongitudeDegrees: PositionCell(working.LongitudeDegrees),
            AltitudeFeet: PositionCell(working.AltitudeFeet),
            PitchDegrees: PositionCell(0.0),
            BankDegrees: PositionCell(0.0),
            HeadingTrueDegrees: PositionCell(working.HeadingTrueDegrees),
            HeadingMagneticDegrees: PositionCell(working.HeadingTrueDegrees),
            IndicatedAirspeedKnots: Cell(working.IndicatedAirspeedKnots),
            TrueAirspeedKnots: Cell(working.IndicatedAirspeedKnots + 5),
            GroundSpeedKnots: Cell(Math.Max(0, working.IndicatedAirspeedKnots - 2)),
            VerticalSpeedFeetPerMinute: Cell(working.VerticalSpeedFeetPerMinute),
            IndicatedAltitudeFeet: indicatedAltitude,
            RadioAltitudeFeet: RawTelemetryValue<double>.TemporarilyUnavailable(received),
            PressureAltitudeFeet: Cell(working.AltitudeFeet - 50),
            WindVelocityKnots: Cell(8.0),
            WindDirectionDegreesTrue: Cell(270.0),
            AmbientTemperatureCelsius: Cell(15.0),
            SeaLevelPressureMillibars: Cell(1013.25),
            OnGround: Cell(working.SurfaceState == AircraftSurfaceState.OnGround),
            EngineCount: Cell(working.EngineCount),
            ThrottleNormalized: Cell(working.EnginePowerNormalized),
            EngineRpmOrN1Normalized: Cell(working.EnginePowerNormalized),
            ElevatorNormalized: Cell(0.0),
            AileronNormalized: Cell(0.0),
            RudderNormalized: Cell(0.0),
            ElevatorTrimNormalized: Cell(0.1),
            NextWaypointIdent: nextWaypoint,
            DistanceToWaypointNauticalMiles: distance,
            GpsModeLabel: gpsMode,
            EngineGroupLabel: "engine-kernel:fake",
            AltimeterSettingMillibars: Cell(1013.0),
            WindXKnots: Cell(-8.0),
            WindYKnots: Cell(0.0),
            WindZKnots: Cell(0.5),
            VisibilityMeters: Cell(10000.0),
            PrecipRate: Cell(0.0),
            PrecipState: Cell(0.0),
            InCloud: Cell(false),
            StructuralIcePercent: Cell(0.0));
    }
}
