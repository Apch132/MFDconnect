using MFDConnect.Shared.Models.AircraftState;

namespace MFDConnect.Shared.Models.Telemetry;

/// <summary>
/// Minimal shared aircraft telemetry snapshot (kernel only).
/// Not the full module-007 aircraft state model; page catalogues stay out of scope.
/// </summary>
public sealed record AircraftStateSnapshot(
    TelemetrySnapshotMetadata Metadata,
    SimulatorSessionIdentity Session,
    SimulatorTimeData Time,
    AircraftPositionOrientation Position,
    AircraftSpeeds Speeds,
    AircraftAltitude Altitude,
    AircraftEnvironment Environment,
    AircraftFlightPhase FlightPhase,
    AircraftEnginesGeneric Engines,
    AircraftFlightControlsGeneric FlightControls,
    AircraftBasicNavigation Navigation,
    AircraftSystemsState? Systems = null);

/// <summary>Simulator session / aircraft identity (generic).</summary>
public sealed record SimulatorSessionIdentity(
    TelemetryValue<string> Title,
    TelemetryValue<string> AircraftTitle,
    TelemetryValue<string> AtcId,
    TelemetryValue<bool> IsReplay);

/// <summary>Simulator clock values.</summary>
public sealed record SimulatorTimeData(
    TelemetryValue<DateTimeOffset> ZuluTime,
    TelemetryValue<DateTimeOffset> LocalTime);

/// <summary>Position and orientation.</summary>
public sealed record AircraftPositionOrientation(
    TelemetryValue<double> LatitudeDegrees,
    TelemetryValue<double> LongitudeDegrees,
    TelemetryValue<double> AltitudeFeet,
    TelemetryValue<double> PitchDegrees,
    TelemetryValue<double> BankDegrees,
    TelemetryValue<double> HeadingTrueDegrees,
    TelemetryValue<double> HeadingMagneticDegrees);

/// <summary>Generic speed group.</summary>
public sealed record AircraftSpeeds(
    TelemetryValue<double> IndicatedAirspeedKnots,
    TelemetryValue<double> TrueAirspeedKnots,
    TelemetryValue<double> GroundSpeedKnots,
    TelemetryValue<double> VerticalSpeedFeetPerMinute);

/// <summary>Altitude-related readings.</summary>
public sealed record AircraftAltitude(
    TelemetryValue<double> IndicatedAltitudeFeet,
    TelemetryValue<double> RadioAltitudeFeet,
    TelemetryValue<double> PressureAltitudeFeet);

/// <summary>Basic environment (010.0 expands optional trailing weather cells).</summary>
public sealed record AircraftEnvironment(
    TelemetryValue<double> WindVelocityKnots,
    TelemetryValue<double> WindDirectionDegreesTrue,
    TelemetryValue<double> AmbientTemperatureCelsius,
    TelemetryValue<double> SeaLevelPressureMillibars,
    TelemetryValue<double> AltimeterSettingMillibars = default,
    TelemetryValue<double> WindXKnots = default,
    TelemetryValue<double> WindYKnots = default,
    TelemetryValue<double> WindZKnots = default,
    TelemetryValue<double> VisibilityMeters = default,
    TelemetryValue<double> PrecipRate = default,
    TelemetryValue<double> PrecipState = default,
    TelemetryValue<bool> InCloud = default,
    TelemetryValue<double> StructuralIcePercent = default);

/// <summary>Surface / airborne phase.</summary>
public sealed record AircraftFlightPhase(
    TelemetryValue<AircraftSurfaceState> SurfaceState);

/// <summary>Generic multi-engine kernel + additive enriched channels (016.7.1).</summary>
public sealed record AircraftEnginesGeneric(
    TelemetryValue<int> EngineCount,
    IReadOnlyList<TelemetryValue<double>> GenericPowerNormalized,
    IReadOnlyList<TelemetryValue<bool>>? Combustion = null,
    IReadOnlyList<TelemetryValue<double>>? ThrottleNormalized = null,
    string? EngineGroupLabel = null,
    TelemetryValue<int> EngineType = default,
    IReadOnlyList<AircraftEngineChannel>? Channels = null,
    AircraftApuState? Apu = null,
    TelemetryValue<double> RotorRpmPct = default,
    TelemetryValue<double> TailRotorPitchPct = default)
{
    public IReadOnlyList<TelemetryValue<bool>> CombustionOrEmpty =>
        Combustion ?? Array.Empty<TelemetryValue<bool>>();

    public IReadOnlyList<TelemetryValue<double>> ThrottleOrEmpty =>
        ThrottleNormalized ?? Array.Empty<TelemetryValue<double>>();

    public IReadOnlyList<AircraftEngineChannel> ChannelsOrEmpty =>
        Channels ?? Array.Empty<AircraftEngineChannel>();
}

/// <summary>High-level flight-control positions (normalized when known).</summary>
public sealed record AircraftFlightControlsGeneric(
    TelemetryValue<double> ElevatorNormalized,
    TelemetryValue<double> AileronNormalized,
    TelemetryValue<double> RudderNormalized,
    TelemetryValue<double> ElevatorTrimNormalized);

/// <summary>Universal navigation crumbs only — not a flight-plan page.</summary>
public sealed record AircraftBasicNavigation(
    TelemetryValue<string> NextWaypointIdent,
    TelemetryValue<double> DistanceToWaypointNauticalMiles,
    TelemetryValue<string> GpsModeLabel);
