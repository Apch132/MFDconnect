using System.Globalization;
using MFDConnect.Shared.Models.Telemetry;

namespace MFDConnect.Shared.Presentation;

/// <summary>
/// Honest display formatting for <see cref="TelemetryValue{T}"/> cells.
/// Never invents values when <see cref="TelemetryValue{T}.HasValue"/> is false.
/// </summary>
public static class TelemetryDisplay
{
    public const string Placeholder = "—";

    public static string Format(
        TelemetryValue<double> cell,
        string format,
        string unavailable = Placeholder)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(format);
        return cell.HasValue
            ? cell.Value.ToString(format, CultureInfo.InvariantCulture)
            : unavailable;
    }

    public static string Format(
        TelemetryValue<int> cell,
        string unavailable = Placeholder) =>
        cell.HasValue
            ? cell.Value.ToString(CultureInfo.InvariantCulture)
            : unavailable;

    public static string Format(
        TelemetryValue<string> cell,
        string unavailable = Placeholder)
    {
        if (!cell.HasValue || string.IsNullOrWhiteSpace(cell.Value))
        {
            return unavailable;
        }

        return cell.Value;
    }

    public static string Format(
        TelemetryValue<bool> cell,
        string trueText,
        string falseText,
        string unavailable = Placeholder)
    {
        ArgumentNullException.ThrowIfNull(trueText);
        ArgumentNullException.ThrowIfNull(falseText);
        return cell.HasValue
            ? (cell.Value ? trueText : falseText)
            : unavailable;
    }

    public static string Format(
        TelemetryValue<AircraftSurfaceState> cell,
        string unavailable = Placeholder) =>
        cell.HasValue
            ? cell.Value switch
            {
                AircraftSurfaceState.OnGround => "GND",
                AircraftSurfaceState.Airborne => "AIR",
                _ => "UNK",
            }
            : unavailable;

    public static string QualityHint(TelemetryValueQuality quality) => quality switch
    {
        TelemetryValueQuality.Current => string.Empty,
        TelemetryValueQuality.Stale => "STALE",
        TelemetryValueQuality.NeverReceived => "—",
        TelemetryValueQuality.Unavailable => "N/A",
        TelemetryValueQuality.Unsupported => "N/S",
        TelemetryValueQuality.NotImplemented => "TODO",
        _ => "?",
    };

    public static string QualityHint<T>(TelemetryValue<T> cell) => QualityHint(cell.Quality);
}
