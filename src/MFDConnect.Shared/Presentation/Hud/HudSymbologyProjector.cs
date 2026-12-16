using MFDConnect.Shared.Models.AircraftState;
using MFDConnect.Shared.Models.Telemetry;

namespace MFDConnect.Shared.Presentation.Hud;

/// <summary>
/// Projects <see cref="AircraftState"/> into HUD symbology.
/// Pure presentation — no aircraft type branching, no invented cells.
/// </summary>
public static class HudSymbologyProjector
{
    public static HudSymbologyModel Project(AircraftState? state)
    {
        if (state is null)
        {
            return HudSymbologyModel.Empty;
        }

        var pitch = state.Attitude.PitchDegrees;
        var bank = state.Attitude.BankDegrees;
        var hasAttitude = pitch.HasValue || bank.HasValue;

        var heading = state.Attitude.HeadingMagneticDegrees;
        var ias = state.Speeds.IndicatedAirspeedKnots;
        var gs = state.Speeds.GroundSpeedKnots;
        var vs = state.Speeds.VerticalSpeedFeetPerMinute;
        var alt = state.Altitude.IndicatedAltitudeFeet;
        var agl = state.Altitude.RadioAltitudeFeet;

        var windVel = state.Environment.WindVelocityKnots;
        var windDir = state.Environment.WindDirectionDegreesTrue;
        var oat = state.Environment.AmbientTemperatureCelsius;
        var qnh = Prefer(state.Environment.AltimeterSettingMillibars, state.Environment.SeaLevelPressureMillibars);

        var dynamics = state.Systems?.Dynamics;
        var mach = dynamics?.Mach ?? TelemetryValue<double>.Unsupported();
        var aoa = dynamics?.AngleOfAttackDegrees ?? TelemetryValue<double>.Unsupported();
        var gLoad = dynamics?.GForce ?? TelemetryValue<double>.Unsupported();

        var ap = state.Systems?.Autopilot.Master ?? TelemetryValue<bool>.Unsupported();
        var at = state.Systems?.Autopilot.AutothrottleArm ?? TelemetryValue<bool>.Unsupported();

        var hasFpm = pitch.HasValue && aoa.HasValue;
        // Raw MSFS pitch is nose-down positive. In wings-level flight the air-relative
        // path pitch is raw pitch + positive AoA, not raw pitch - AoA.
        var fpmPitch = hasFpm ? pitch.Value + aoa.Value : 0d;

        return new HudSymbologyModel(
            HasAttitude: hasAttitude,
            PitchDegrees: pitch.HasValue ? pitch.Value : 0,
            BankDegrees: bank.HasValue ? bank.Value : 0,
            HasHeading: heading.HasValue,
            HeadingMagneticDegrees: heading.HasValue ? NormalizeHeading(heading.Value) : 0,
            HasIas: ias.HasValue,
            IndicatedAirspeedKnots: ias.HasValue ? ias.Value : 0,
            HasMach: mach.HasValue,
            Mach: mach.HasValue ? mach.Value : 0,
            HasGroundSpeed: gs.HasValue,
            GroundSpeedKnots: gs.HasValue ? gs.Value : 0,
            HasAltitude: alt.HasValue,
            IndicatedAltitudeFeet: alt.HasValue ? alt.Value : 0,
            HasAgl: agl.HasValue,
            RadioAltitudeFeet: agl.HasValue ? agl.Value : 0,
            HasVerticalSpeed: vs.HasValue,
            VerticalSpeedFeetPerMinute: vs.HasValue ? vs.Value : 0,
            HasAoa: aoa.HasValue,
            AngleOfAttackDegrees: aoa.HasValue ? aoa.Value : 0,
            HasGLoad: gLoad.HasValue,
            GLoad: gLoad.HasValue ? gLoad.Value : 0,
            HasFlightPathMarker: hasFpm,
            FlightPathPitchDegrees: fpmPitch,
            HasAutopilot: ap.HasValue,
            AutopilotEngaged: ap.HasValue && ap.Value,
            HasAutothrottle: at.HasValue,
            AutothrottleArmed: at.HasValue && at.Value,
            HasWind: windVel.HasValue && windDir.HasValue,
            WindVelocityKnots: windVel.HasValue ? windVel.Value : 0,
            WindDirectionDegreesTrue: windDir.HasValue ? NormalizeHeading(windDir.Value) : 0,
            HasQnh: qnh.HasValue,
            QnhMillibars: qnh.HasValue ? qnh.Value : 0,
            HasOat: oat.HasValue,
            OatCelsius: oat.HasValue ? oat.Value : 0,
            HasZuluTime: state.Time.ZuluTime.HasValue,
            ZuluTime: state.Time.ZuluTime.HasValue ? state.Time.ZuluTime.Value : default,
            HasLocalTime: state.Time.LocalTime.HasValue,
            LocalTime: state.Time.LocalTime.HasValue ? state.Time.LocalTime.Value : default,
            HasPosition: state.Position.LatitudeDegrees.HasValue && state.Position.LongitudeDegrees.HasValue,
            LatitudeDegrees: state.Position.LatitudeDegrees.HasValue ? state.Position.LatitudeDegrees.Value : 0,
            LongitudeDegrees: state.Position.LongitudeDegrees.HasValue ? state.Position.LongitudeDegrees.Value : 0);
    }

    private static TelemetryValue<double> Prefer(
        TelemetryValue<double> primary,
        TelemetryValue<double> fallback) =>
        primary.HasValue ? primary : fallback;

    private static double NormalizeHeading(double degrees)
    {
        var h = degrees % 360d;
        if (h < 0)
        {
            h += 360d;
        }

        return h;
    }
}
