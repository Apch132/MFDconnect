using MFDConnect.Shared.Models.AircraftState;
using MFDConnect.Shared.Models.Telemetry;
using DomainAircraftState = MFDConnect.Shared.Models.AircraftState.AircraftState;

namespace MFDConnect.Core.Aircraft;

/// <summary>
/// Aggregate availability / degradation assessment for chrome.
/// Does not overwrite per-field <see cref="TelemetryValue{T}"/> quality.
/// </summary>
public readonly record struct AircraftDegradationAssessment(
    AircraftStateAvailability Availability,
    AircraftDegradationLevel Degradation);

/// <summary>
/// Pure policy: connection + field qualities → Availability / Degradation.
/// </summary>
public static class AircraftDegradationPolicy
{
    /// <summary>
    /// Session chrome when no domain state has been projected yet.
    /// </summary>
    public static AircraftDegradationAssessment EvaluateBeforeProjection(
        SimulatorConnectionState connectionState)
    {
        if (IsHardTerminal(connectionState))
        {
            return new(AircraftStateAvailability.None, AircraftDegradationLevel.Hard);
        }

        return new(AircraftStateAvailability.None, AircraftDegradationLevel.Soft);
    }

    /// <summary>
    /// Evaluates aggregate signals from a kernel snapshot and live connection state.
    /// </summary>
    public static AircraftDegradationAssessment Evaluate(
        SimulatorConnectionState connectionState,
        AircraftStateSnapshot snapshot)
    {
        ArgumentNullException.ThrowIfNull(snapshot);

        var usability = CoreSaUsability.FromSnapshot(snapshot);
        return Evaluate(connectionState, usability);
    }

    /// <summary>
    /// Re-evaluates aggregate signals from an already projected domain state
    /// (connection transitions without inventing field values).
    /// </summary>
    public static AircraftDegradationAssessment Evaluate(
        SimulatorConnectionState connectionState,
        DomainAircraftState state)
    {
        ArgumentNullException.ThrowIfNull(state);

        var usability = CoreSaUsability.FromState(state);
        return Evaluate(connectionState, usability);
    }

    public static AircraftDegradationAssessment Evaluate(
        SimulatorConnectionState connectionState,
        in CoreSaUsability usability)
    {
        if (IsHardTerminal(connectionState))
        {
            return new(AircraftStateAvailability.Unavailable, AircraftDegradationLevel.Hard);
        }

        if (!usability.HasAnyUsableCell)
        {
            // Connected but empty kernel, or soft transport with nothing usable yet.
            var degradation = connectionState is SimulatorConnectionState.Connected
                ? AircraftDegradationLevel.Hard
                : AircraftDegradationLevel.Soft;
            return new(AircraftStateAvailability.Unavailable, degradation);
        }

        var availability = usability.IsCoreSaReady
            ? AircraftStateAvailability.Ready
            : AircraftStateAvailability.Partial;

        if (connectionState is SimulatorConnectionState.Connected
            && usability.IsCoreSaReady
            && !usability.HasStaleUsableCell)
        {
            return new(availability, AircraftDegradationLevel.None);
        }

        return new(availability, AircraftDegradationLevel.Soft);
    }

    public static bool IsHardTerminal(SimulatorConnectionState connectionState) =>
        connectionState is SimulatorConnectionState.Stopped
            or SimulatorConnectionState.Faulted;

    /// <summary>
    /// Core situational-awareness facet set required for <see cref="AircraftStateAvailability.Ready"/>.
    /// </summary>
    public readonly record struct CoreSaUsability(
        bool AttitudeUsable,
        bool PositionUsable,
        bool SpeedsUsable,
        bool AltitudeUsable,
        bool HasAnyUsableCell,
        bool HasStaleUsableCell)
    {
        public bool IsCoreSaReady =>
            AttitudeUsable && PositionUsable && SpeedsUsable && AltitudeUsable;

        public static CoreSaUsability FromSnapshot(AircraftStateSnapshot snapshot)
        {
            ArgumentNullException.ThrowIfNull(snapshot);

            var attitude = IsUsable(snapshot.Position.PitchDegrees)
                           && IsUsable(snapshot.Position.BankDegrees)
                           && (IsUsable(snapshot.Position.HeadingTrueDegrees)
                               || IsUsable(snapshot.Position.HeadingMagneticDegrees));

            var position = IsUsable(snapshot.Position.LatitudeDegrees)
                           && IsUsable(snapshot.Position.LongitudeDegrees);

            var speeds = IsUsable(snapshot.Speeds.IndicatedAirspeedKnots);
            var altitude = IsUsable(snapshot.Altitude.IndicatedAltitudeFeet);

            ScanSnapshot(snapshot, out var any, out var stale);
            return new(attitude, position, speeds, altitude, any, stale);
        }

        public static CoreSaUsability FromState(DomainAircraftState state)
        {
            ArgumentNullException.ThrowIfNull(state);

            var attitude = IsUsable(state.Attitude.PitchDegrees)
                           && IsUsable(state.Attitude.BankDegrees)
                           && (IsUsable(state.Attitude.HeadingTrueDegrees)
                               || IsUsable(state.Attitude.HeadingMagneticDegrees));

            var position = IsUsable(state.Position.LatitudeDegrees)
                           && IsUsable(state.Position.LongitudeDegrees);

            var speeds = IsUsable(state.Speeds.IndicatedAirspeedKnots);
            var altitude = IsUsable(state.Altitude.IndicatedAltitudeFeet);

            ScanState(state, out var any, out var stale);
            return new(attitude, position, speeds, altitude, any, stale);
        }

        private static bool IsUsable<T>(TelemetryValue<T> cell) => cell.HasValue;

        private static void ScanSnapshot(AircraftStateSnapshot snapshot, out bool any, out bool stale)
        {
            any = false;
            stale = false;
            Consider(snapshot.Session.Title, ref any, ref stale);
            Consider(snapshot.Session.AircraftTitle, ref any, ref stale);
            Consider(snapshot.Session.AtcId, ref any, ref stale);
            Consider(snapshot.Session.IsReplay, ref any, ref stale);
            Consider(snapshot.Time.ZuluTime, ref any, ref stale);
            Consider(snapshot.Time.LocalTime, ref any, ref stale);
            Consider(snapshot.Position.LatitudeDegrees, ref any, ref stale);
            Consider(snapshot.Position.LongitudeDegrees, ref any, ref stale);
            Consider(snapshot.Position.AltitudeFeet, ref any, ref stale);
            Consider(snapshot.Position.PitchDegrees, ref any, ref stale);
            Consider(snapshot.Position.BankDegrees, ref any, ref stale);
            Consider(snapshot.Position.HeadingTrueDegrees, ref any, ref stale);
            Consider(snapshot.Position.HeadingMagneticDegrees, ref any, ref stale);
            Consider(snapshot.Speeds.IndicatedAirspeedKnots, ref any, ref stale);
            Consider(snapshot.Speeds.TrueAirspeedKnots, ref any, ref stale);
            Consider(snapshot.Speeds.GroundSpeedKnots, ref any, ref stale);
            Consider(snapshot.Speeds.VerticalSpeedFeetPerMinute, ref any, ref stale);
            Consider(snapshot.Altitude.IndicatedAltitudeFeet, ref any, ref stale);
            Consider(snapshot.Altitude.RadioAltitudeFeet, ref any, ref stale);
            Consider(snapshot.Altitude.PressureAltitudeFeet, ref any, ref stale);
            Consider(snapshot.Environment.WindVelocityKnots, ref any, ref stale);
            Consider(snapshot.Environment.WindDirectionDegreesTrue, ref any, ref stale);
            Consider(snapshot.Environment.AmbientTemperatureCelsius, ref any, ref stale);
            Consider(snapshot.Environment.SeaLevelPressureMillibars, ref any, ref stale);
            Consider(snapshot.Environment.AltimeterSettingMillibars, ref any, ref stale);
            Consider(snapshot.Environment.WindXKnots, ref any, ref stale);
            Consider(snapshot.Environment.WindYKnots, ref any, ref stale);
            Consider(snapshot.Environment.WindZKnots, ref any, ref stale);
            Consider(snapshot.Environment.VisibilityMeters, ref any, ref stale);
            Consider(snapshot.Environment.PrecipRate, ref any, ref stale);
            Consider(snapshot.Environment.PrecipState, ref any, ref stale);
            Consider(snapshot.Environment.InCloud, ref any, ref stale);
            Consider(snapshot.Environment.StructuralIcePercent, ref any, ref stale);
            Consider(snapshot.FlightPhase.SurfaceState, ref any, ref stale);
            Consider(snapshot.Engines.EngineCount, ref any, ref stale);
            foreach (var power in snapshot.Engines.GenericPowerNormalized)
            {
                Consider(power, ref any, ref stale);
            }

            Consider(snapshot.FlightControls.ElevatorNormalized, ref any, ref stale);
            Consider(snapshot.FlightControls.AileronNormalized, ref any, ref stale);
            Consider(snapshot.FlightControls.RudderNormalized, ref any, ref stale);
            Consider(snapshot.FlightControls.ElevatorTrimNormalized, ref any, ref stale);
            Consider(snapshot.Navigation.NextWaypointIdent, ref any, ref stale);
            Consider(snapshot.Navigation.DistanceToWaypointNauticalMiles, ref any, ref stale);
            Consider(snapshot.Navigation.GpsModeLabel, ref any, ref stale);
        }

        private static void ScanState(DomainAircraftState state, out bool any, out bool stale)
        {
            any = false;
            stale = false;
            Consider(state.Identity.Title, ref any, ref stale);
            Consider(state.Identity.AircraftTitle, ref any, ref stale);
            Consider(state.Identity.AtcId, ref any, ref stale);
            Consider(state.Identity.IsReplay, ref any, ref stale);
            Consider(state.Time.ZuluTime, ref any, ref stale);
            Consider(state.Time.LocalTime, ref any, ref stale);
            Consider(state.Attitude.PitchDegrees, ref any, ref stale);
            Consider(state.Attitude.BankDegrees, ref any, ref stale);
            Consider(state.Attitude.HeadingTrueDegrees, ref any, ref stale);
            Consider(state.Attitude.HeadingMagneticDegrees, ref any, ref stale);
            Consider(state.Position.LatitudeDegrees, ref any, ref stale);
            Consider(state.Position.LongitudeDegrees, ref any, ref stale);
            Consider(state.Position.AltitudeFeet, ref any, ref stale);
            Consider(state.Speeds.IndicatedAirspeedKnots, ref any, ref stale);
            Consider(state.Speeds.TrueAirspeedKnots, ref any, ref stale);
            Consider(state.Speeds.GroundSpeedKnots, ref any, ref stale);
            Consider(state.Speeds.VerticalSpeedFeetPerMinute, ref any, ref stale);
            Consider(state.Altitude.IndicatedAltitudeFeet, ref any, ref stale);
            Consider(state.Altitude.RadioAltitudeFeet, ref any, ref stale);
            Consider(state.Altitude.PressureAltitudeFeet, ref any, ref stale);
            Consider(state.Environment.WindVelocityKnots, ref any, ref stale);
            Consider(state.Environment.WindDirectionDegreesTrue, ref any, ref stale);
            Consider(state.Environment.AmbientTemperatureCelsius, ref any, ref stale);
            Consider(state.Environment.SeaLevelPressureMillibars, ref any, ref stale);
            Consider(state.Environment.AltimeterSettingMillibars, ref any, ref stale);
            Consider(state.Environment.WindXKnots, ref any, ref stale);
            Consider(state.Environment.WindYKnots, ref any, ref stale);
            Consider(state.Environment.WindZKnots, ref any, ref stale);
            Consider(state.Environment.VisibilityMeters, ref any, ref stale);
            Consider(state.Environment.PrecipRate, ref any, ref stale);
            Consider(state.Environment.PrecipState, ref any, ref stale);
            Consider(state.Environment.InCloud, ref any, ref stale);
            Consider(state.Environment.StructuralIcePercent, ref any, ref stale);
            Consider(state.FlightPhase.SurfaceState, ref any, ref stale);
            Consider(state.Engines.EngineCount, ref any, ref stale);
            foreach (var power in state.Engines.GenericPowerNormalized)
            {
                Consider(power, ref any, ref stale);
            }

            Consider(state.FlightControls.ElevatorNormalized, ref any, ref stale);
            Consider(state.FlightControls.AileronNormalized, ref any, ref stale);
            Consider(state.FlightControls.RudderNormalized, ref any, ref stale);
            Consider(state.FlightControls.ElevatorTrimNormalized, ref any, ref stale);
            Consider(state.Navigation.NextWaypointIdent, ref any, ref stale);
            Consider(state.Navigation.DistanceToWaypointNauticalMiles, ref any, ref stale);
            Consider(state.Navigation.GpsModeLabel, ref any, ref stale);
        }

        private static void Consider<T>(TelemetryValue<T> cell, ref bool any, ref bool stale)
        {
            if (!cell.HasValue)
            {
                return;
            }

            any = true;
            if (cell.Quality is TelemetryValueQuality.Stale)
            {
                stale = true;
            }
        }
    }
}
