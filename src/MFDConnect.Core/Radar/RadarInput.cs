using MFDConnect.Shared.Models.AircraftState;
using MFDConnect.Shared.Models.Telemetry;

namespace MFDConnect.Core.Radar;

public sealed record RadarInput(int Generation, string? Aircraft, double? Latitude, double? Longitude,
    double? Heading, double? MslFeet, string LocalPrecipitation)
{
    public static RadarInput? Read(AircraftState? state, DateTimeOffset now)
    {
        if (state == null || state.Meta.Availability is AircraftStateAvailability.None or AircraftStateAvailability.Unavailable ||
            state.Meta.ConnectionState is not
            (SimulatorConnectionState.Connected or SimulatorConnectionState.Degraded)) return null;
        double? Motion(TelemetryValue<double> value) =>
            Fresh(value, now, 500) ? value.Value : null;
        var lat = Motion(state.Position.LatitudeDegrees);
        var lon = Motion(state.Position.LongitudeDegrees);
        var heading = Motion(state.Attitude.HeadingTrueDegrees);
        return new(state.Metadata.AcquisitionGeneration, state.Identity.AircraftTitle.Value,
            lat is >= -90 and <= 90 ? lat : null, lon is >= -180 and <= 180 ? lon : null,
            heading is >= 0 and <= 360 ? heading % 360 : null, Motion(state.Position.AltitudeFeet),
            Precipitation(state.Environment.PrecipState, now));
    }

    private static bool Fresh(TelemetryValue<double> cell, DateTimeOffset now, int limitMs) =>
        cell.Quality == TelemetryValueQuality.Current && double.IsFinite(cell.Value) &&
        cell.ReceivedAtUtc is { } time && time <= now && (now - time).TotalMilliseconds <= limitMs;

    // AMBIENT PRECIP STATE is an ownship mask, never an echo or a regional observation.
    internal static string Precipitation(TelemetryValue<double> cell, DateTimeOffset now)
    {
        if (cell.HasValue && cell.ReceivedAtUtc is { } time && now >= time &&
            (now - time).TotalSeconds < 5 && (cell.Quality == TelemetryValueQuality.Stale || (now-time).TotalSeconds > 2.5))
            return "STALE";
        if (!Fresh(cell, now, 2500)) return "N/A";
        return cell.Value switch { 2 => "NONE", 4 => "RAIN", 8 => "SNOW", 12 => "RAIN + SNOW", _ => "N/A" };
    }
}
