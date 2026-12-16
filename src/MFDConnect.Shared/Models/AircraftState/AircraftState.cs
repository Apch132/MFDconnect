using System.Collections.Immutable;
using Telemetry = MFDConnect.Shared.Models.Telemetry;

namespace MFDConnect.Shared.Models.AircraftState;

/// <summary>
/// Immutable published domain aircraft state (module 007).
/// Distinct from the transport kernel <see cref="Telemetry.AircraftStateSnapshot"/>.
/// Field cells reuse <see cref="Telemetry.TelemetryValue{T}"/> honesty rules — never invent values.
/// </summary>
public sealed record AircraftState(
    AircraftStateMetadata Metadata,
    AircraftStateMeta Meta,
    AircraftIdentity Identity,
    AircraftTime Time,
    AircraftAttitude Attitude,
    AircraftPosition Position,
    AircraftSpeedGroup Speeds,
    AircraftAltitudeGroup Altitude,
    AircraftEnvironmentGroup Environment,
    AircraftPhase FlightPhase,
    AircraftEngines Engines,
    AircraftFlightControls FlightControls,
    AircraftNavigation Navigation,
    AircraftSystems? Systems = null);

/// <summary>
/// Publish metadata. <see cref="Sequence"/> preserves upstream telemetry ordering
/// for reorder / drop detection.
/// </summary>
public sealed record AircraftStateMetadata(
    long Sequence,
    DateTimeOffset PublishedAtUtc,
    DateTimeOffset? SourceCapturedAtUtc,
    DateTimeOffset? SourceTimestampUtc,
    double? SourcePublishHz)
{
    public int AcquisitionGeneration { get; init; }
    public long MotionSequence { get; init; }
}

/// <summary>
/// Aggregate chrome signals (connection + availability + degradation) at publish time.
/// </summary>
public sealed record AircraftStateMeta(
    Telemetry.SimulatorConnectionState ConnectionState,
    AircraftStateAvailability Availability,
    AircraftDegradationLevel Degradation);

/// <summary>Simulator session / aircraft identity (generic SA slice).</summary>
public sealed record AircraftIdentity(
    Telemetry.TelemetryValue<string> Title,
    Telemetry.TelemetryValue<string> AircraftTitle,
    Telemetry.TelemetryValue<string> AtcId,
    Telemetry.TelemetryValue<bool> IsReplay);

/// <summary>Simulator clock values.</summary>
public sealed record AircraftTime(
    Telemetry.TelemetryValue<DateTimeOffset> ZuluTime,
    Telemetry.TelemetryValue<DateTimeOffset> LocalTime);

/// <summary>Attitude / orientation (pitch, bank, heading).</summary>
public sealed record AircraftAttitude(
    Telemetry.TelemetryValue<double> PitchDegrees,
    Telemetry.TelemetryValue<double> BankDegrees,
    Telemetry.TelemetryValue<double> HeadingTrueDegrees,
    Telemetry.TelemetryValue<double> HeadingMagneticDegrees);

/// <summary>Geographic position (lat / lon / altitude).</summary>
public sealed record AircraftPosition(
    Telemetry.TelemetryValue<double> LatitudeDegrees,
    Telemetry.TelemetryValue<double> LongitudeDegrees,
    Telemetry.TelemetryValue<double> AltitudeFeet);

/// <summary>Generic speed group (domain SA facet).</summary>
public sealed record AircraftSpeedGroup(
    Telemetry.TelemetryValue<double> IndicatedAirspeedKnots,
    Telemetry.TelemetryValue<double> TrueAirspeedKnots,
    Telemetry.TelemetryValue<double> GroundSpeedKnots,
    Telemetry.TelemetryValue<double> VerticalSpeedFeetPerMinute);

/// <summary>Altitude-related readings (domain SA facet).</summary>
public sealed record AircraftAltitudeGroup(
    Telemetry.TelemetryValue<double> IndicatedAltitudeFeet,
    Telemetry.TelemetryValue<double> RadioAltitudeFeet,
    Telemetry.TelemetryValue<double> PressureAltitudeFeet);

/// <summary>Environment SA facet — wind / temp / QNH + optional weather cells (010.0).</summary>
public sealed record AircraftEnvironmentGroup(
    Telemetry.TelemetryValue<double> WindVelocityKnots,
    Telemetry.TelemetryValue<double> WindDirectionDegreesTrue,
    Telemetry.TelemetryValue<double> AmbientTemperatureCelsius,
    Telemetry.TelemetryValue<double> SeaLevelPressureMillibars,
    Telemetry.TelemetryValue<double> AltimeterSettingMillibars = default,
    Telemetry.TelemetryValue<double> WindXKnots = default,
    Telemetry.TelemetryValue<double> WindYKnots = default,
    Telemetry.TelemetryValue<double> WindZKnots = default,
    Telemetry.TelemetryValue<double> VisibilityMeters = default,
    Telemetry.TelemetryValue<double> PrecipRate = default,
    Telemetry.TelemetryValue<double> PrecipState = default,
    Telemetry.TelemetryValue<bool> InCloud = default,
    Telemetry.TelemetryValue<double> StructuralIcePercent = default);

/// <summary>Surface / airborne phase (domain SA facet).</summary>
public sealed record AircraftPhase(
    Telemetry.TelemetryValue<Telemetry.AircraftSurfaceState> SurfaceState);

/// <summary>
/// Multi-engine SA slice. Generic power preserved (009.3); enriched channels additive (016.7.1).
/// <see cref="EngineCount"/> is propulsive engines only — APU is never included.
/// </summary>
public sealed record AircraftEngines(
    Telemetry.TelemetryValue<int> EngineCount,
    ImmutableArray<Telemetry.TelemetryValue<double>> GenericPowerNormalized,
    ImmutableArray<Telemetry.TelemetryValue<bool>> Combustion = default,
    ImmutableArray<Telemetry.TelemetryValue<double>> ThrottleNormalized = default,
    string? EngineGroupLabel = null,
    Telemetry.TelemetryValue<int> EngineType = default,
    ImmutableArray<AircraftEngineChannel> Channels = default,
    AircraftApuState? Apu = null,
    Telemetry.TelemetryValue<double> RotorRpmPct = default,
    Telemetry.TelemetryValue<double> TailRotorPitchPct = default)
{
    public ImmutableArray<Telemetry.TelemetryValue<bool>> CombustionOrEmpty =>
        Combustion.IsDefault ? ImmutableArray<Telemetry.TelemetryValue<bool>>.Empty : Combustion;

    public ImmutableArray<Telemetry.TelemetryValue<double>> ThrottleOrEmpty =>
        ThrottleNormalized.IsDefault
            ? ImmutableArray<Telemetry.TelemetryValue<double>>.Empty
            : ThrottleNormalized;

    public ImmutableArray<AircraftEngineChannel> ChannelsOrEmpty =>
        Channels.IsDefault ? ImmutableArray<AircraftEngineChannel>.Empty : Channels;

    public bool Equals(AircraftEngines? other)
    {
        if (other is null)
        {
            return false;
        }

        return EngineCount.Equals(other.EngineCount)
               && GenericPowerNormalized.SequenceEqual(other.GenericPowerNormalized)
               && CombustionOrEmpty.SequenceEqual(other.CombustionOrEmpty)
               && ThrottleOrEmpty.SequenceEqual(other.ThrottleOrEmpty)
               && string.Equals(EngineGroupLabel, other.EngineGroupLabel, StringComparison.Ordinal)
               && EngineType.Equals(other.EngineType)
               && ChannelsOrEmpty.SequenceEqual(other.ChannelsOrEmpty)
               && Equals(Apu, other.Apu)
               && RotorRpmPct.Equals(other.RotorRpmPct)
               && TailRotorPitchPct.Equals(other.TailRotorPitchPct);
    }

    public override int GetHashCode()
    {
        var hash = new HashCode();
        hash.Add(EngineCount);
        foreach (var cell in GenericPowerNormalized)
        {
            hash.Add(cell);
        }

        foreach (var cell in CombustionOrEmpty)
        {
            hash.Add(cell);
        }

        foreach (var cell in ThrottleOrEmpty)
        {
            hash.Add(cell);
        }

        hash.Add(EngineGroupLabel);
        hash.Add(EngineType);
        foreach (var ch in ChannelsOrEmpty)
        {
            hash.Add(ch);
        }

        hash.Add(Apu);
        hash.Add(RotorRpmPct);
        hash.Add(TailRotorPitchPct);
        return hash.ToHashCode();
    }
}

/// <summary>High-level flight-control positions (normalized when known).</summary>
public sealed record AircraftFlightControls(
    Telemetry.TelemetryValue<double> ElevatorNormalized,
    Telemetry.TelemetryValue<double> AileronNormalized,
    Telemetry.TelemetryValue<double> RudderNormalized,
    Telemetry.TelemetryValue<double> ElevatorTrimNormalized);

/// <summary>Universal navigation crumbs only — not a flight-plan page.</summary>
public sealed record AircraftNavigation(
    Telemetry.TelemetryValue<string> NextWaypointIdent,
    Telemetry.TelemetryValue<double> DistanceToWaypointNauticalMiles,
    Telemetry.TelemetryValue<string> GpsModeLabel);
