using SimConnect.NET;

namespace MFDConnect.SimConnect;

/// <summary>
/// Sequential Aircraft foundation reads — replaces SimConnect.NET Aircraft API
/// <c>Task.WhenAll</c> storms that race AddToDataDefinition / RequestDataOnSimObject (010.2A).
/// </summary>
internal static class SimConnectAircraftFoundationReader
{
    public static async Task<FoundationSample?> TryReadAsync(
        SimConnectClient client,
        CancellationToken cancellationToken,
        SimConnectPacketCorrelationRegistry? correlation = null)
    {
        ArgumentNullException.ThrowIfNull(client);

        var lat = await ReadDoubleAsync(client, "PLANE LATITUDE", "degrees", cancellationToken, correlation)
            .ConfigureAwait(false);
        var lon = await ReadDoubleAsync(client, "PLANE LONGITUDE", "degrees", cancellationToken, correlation)
            .ConfigureAwait(false);
        var alt = await ReadDoubleAsync(client, "PLANE ALTITUDE", "feet", cancellationToken, correlation)
            .ConfigureAwait(false);
        var agl = await ReadDoubleAsync(client, "PLANE ALT ABOVE GROUND", "feet", cancellationToken, correlation)
            .ConfigureAwait(false);
        var hdgTrue = await ReadDoubleAsync(
                client, "PLANE HEADING DEGREES TRUE", "degrees", cancellationToken, correlation)
            .ConfigureAwait(false);
        var hdgMag = await ReadDoubleAsync(
                client, "PLANE HEADING DEGREES MAGNETIC", "degrees", cancellationToken, correlation)
            .ConfigureAwait(false);
        var pitch = await ReadDoubleAsync(client, "PLANE PITCH DEGREES", "degrees", cancellationToken, correlation)
            .ConfigureAwait(false);
        var bank = await ReadDoubleAsync(client, "PLANE BANK DEGREES", "degrees", cancellationToken, correlation)
            .ConfigureAwait(false);

        var ias = await ReadDoubleAsync(client, "AIRSPEED INDICATED", "knots", cancellationToken, correlation)
            .ConfigureAwait(false);
        var tas = await ReadDoubleAsync(client, "AIRSPEED TRUE", "knots", cancellationToken, correlation)
            .ConfigureAwait(false);
        var gs = await ReadDoubleAsync(client, "GROUND VELOCITY", "knots", cancellationToken, correlation)
            .ConfigureAwait(false);
        var vs = await ReadDoubleAsync(client, "VERTICAL SPEED", "feet per minute", cancellationToken, correlation)
            .ConfigureAwait(false);

        var onGroundRaw = await ReadDoubleAsync(client, "SIM ON GROUND", "bool", cancellationToken, correlation)
            .ConfigureAwait(false);

        if (lat is null || lon is null || alt is null)
        {
            return null;
        }

        return new FoundationSample(
            LatitudeDegrees: lat.Value,
            LongitudeDegrees: lon.Value,
            AltitudeFeet: alt.Value,
            AltitudeAboveGroundFeet: agl ?? double.NaN,
            PitchDegrees: pitch ?? double.NaN,
            BankDegrees: bank ?? double.NaN,
            HeadingTrueDegrees: hdgTrue ?? double.NaN,
            HeadingMagneticDegrees: hdgMag ?? double.NaN,
            IndicatedAirspeedKnots: ias ?? double.NaN,
            TrueAirspeedKnots: tas ?? double.NaN,
            GroundSpeedKnots: gs ?? double.NaN,
            VerticalSpeedFeetPerMinute: vs ?? double.NaN,
            OnGround: onGroundRaw is { } og && double.IsFinite(og) ? og != 0 : null);
    }

    private static async Task<double?> ReadDoubleAsync(
        SimConnectClient client,
        string name,
        string unit,
        CancellationToken cancellationToken,
        SimConnectPacketCorrelationRegistry? correlation)
    {
        var (ok, value, _) = await SimConnectSimVarReader
            .TryGetAsync<double>(
                client,
                name,
                unit,
                cancellationToken,
                correlation,
                catalogId: null,
                group: "Foundation",
                cadence: "Realtime",
                operation: "Foundation.GetAsync")
            .ConfigureAwait(false);

        return ok && double.IsFinite(value) ? value : null;
    }

    internal sealed record FoundationSample(
        double LatitudeDegrees,
        double LongitudeDegrees,
        double AltitudeFeet,
        double AltitudeAboveGroundFeet,
        double PitchDegrees,
        double BankDegrees,
        double HeadingTrueDegrees,
        double HeadingMagneticDegrees,
        double IndicatedAirspeedKnots,
        double TrueAirspeedKnots,
        double GroundSpeedKnots,
        double VerticalSpeedFeetPerMinute,
        bool? OnGround);
}
