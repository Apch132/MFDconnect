namespace MFDConnect.Shared.Models.Telemetry.Raw;

/// <summary>
/// Validates and normalizes a raw frame into internal unit conventions.
/// Never replaces invalid values with zero — marks them <see cref="RawTelemetryValuePresence.Invalid"/>.
/// </summary>
internal static class RawTelemetryNormalizer
{
    public static RawTelemetryFrame Normalize(RawTelemetryFrame frame)
    {
        ArgumentNullException.ThrowIfNull(frame);

        return frame with
        {
            LatitudeDegrees = NormalizeBounded(
                frame.LatitudeDegrees,
                TelemetryUnitConventions.MinLatitudeDegrees,
                TelemetryUnitConventions.MaxLatitudeDegrees,
                inclusiveMax: true),
            LongitudeDegrees = NormalizeLongitude(frame.LongitudeDegrees),
            AltitudeFeet = NormalizeBounded(
                frame.AltitudeFeet,
                TelemetryUnitConventions.MinAltitudeFeet,
                TelemetryUnitConventions.MaxAltitudeFeet,
                inclusiveMax: true),
            PitchDegrees = NormalizeBounded(
                frame.PitchDegrees,
                TelemetryUnitConventions.MinPitchDegrees,
                TelemetryUnitConventions.MaxPitchDegrees,
                inclusiveMax: true),
            BankDegrees = NormalizeBounded(
                frame.BankDegrees,
                TelemetryUnitConventions.MinBankDegrees,
                TelemetryUnitConventions.MaxBankDegrees,
                inclusiveMax: true),
            HeadingTrueDegrees = NormalizeHeading(frame.HeadingTrueDegrees),
            HeadingMagneticDegrees = NormalizeHeading(frame.HeadingMagneticDegrees),
            IndicatedAirspeedKnots = NormalizeBounded(
                frame.IndicatedAirspeedKnots,
                TelemetryUnitConventions.MinHorizontalSpeedKnots,
                TelemetryUnitConventions.MaxHorizontalSpeedKnots,
                inclusiveMax: true),
            TrueAirspeedKnots = NormalizeBounded(
                frame.TrueAirspeedKnots,
                TelemetryUnitConventions.MinHorizontalSpeedKnots,
                TelemetryUnitConventions.MaxHorizontalSpeedKnots,
                inclusiveMax: true),
            GroundSpeedKnots = NormalizeBounded(
                frame.GroundSpeedKnots,
                TelemetryUnitConventions.MinHorizontalSpeedKnots,
                TelemetryUnitConventions.MaxHorizontalSpeedKnots,
                inclusiveMax: true),
            VerticalSpeedFeetPerMinute = NormalizeBounded(
                frame.VerticalSpeedFeetPerMinute,
                TelemetryUnitConventions.MinVerticalSpeedFpm,
                TelemetryUnitConventions.MaxVerticalSpeedFpm,
                inclusiveMax: true),
            IndicatedAltitudeFeet = NormalizeBounded(
                frame.IndicatedAltitudeFeet,
                TelemetryUnitConventions.MinAltitudeFeet,
                TelemetryUnitConventions.MaxAltitudeFeet,
                inclusiveMax: true),
            RadioAltitudeFeet = NormalizeBounded(
                frame.RadioAltitudeFeet,
                TelemetryUnitConventions.MinAltitudeFeet,
                TelemetryUnitConventions.MaxAltitudeFeet,
                inclusiveMax: true),
            PressureAltitudeFeet = NormalizeBounded(
                frame.PressureAltitudeFeet,
                TelemetryUnitConventions.MinAltitudeFeet,
                TelemetryUnitConventions.MaxAltitudeFeet,
                inclusiveMax: true),
            WindVelocityKnots = NormalizeBounded(
                frame.WindVelocityKnots,
                TelemetryUnitConventions.MinWindKnots,
                TelemetryUnitConventions.MaxWindKnots,
                inclusiveMax: true),
            WindDirectionDegreesTrue = NormalizeHeading(frame.WindDirectionDegreesTrue),
            AmbientTemperatureCelsius = NormalizeBounded(
                frame.AmbientTemperatureCelsius,
                TelemetryUnitConventions.MinTemperatureCelsius,
                TelemetryUnitConventions.MaxTemperatureCelsius,
                inclusiveMax: true),
            SeaLevelPressureMillibars = NormalizeBounded(
                frame.SeaLevelPressureMillibars,
                TelemetryUnitConventions.MinPressureMillibars,
                TelemetryUnitConventions.MaxPressureMillibars,
                inclusiveMax: true),
            AltimeterSettingMillibars = NormalizeBounded(
                OrAbsent(frame.AltimeterSettingMillibars),
                TelemetryUnitConventions.MinPressureMillibars,
                TelemetryUnitConventions.MaxPressureMillibars,
                inclusiveMax: true),
            WindXKnots = NormalizeBounded(
                OrAbsent(frame.WindXKnots),
                TelemetryUnitConventions.MinWindComponentKnots,
                TelemetryUnitConventions.MaxWindComponentKnots,
                inclusiveMax: true),
            WindYKnots = NormalizeBounded(
                OrAbsent(frame.WindYKnots),
                TelemetryUnitConventions.MinWindComponentKnots,
                TelemetryUnitConventions.MaxWindComponentKnots,
                inclusiveMax: true),
            WindZKnots = NormalizeBounded(
                OrAbsent(frame.WindZKnots),
                TelemetryUnitConventions.MinWindComponentKnots,
                TelemetryUnitConventions.MaxWindComponentKnots,
                inclusiveMax: true),
            VisibilityMeters = NormalizeBounded(
                OrAbsent(frame.VisibilityMeters),
                TelemetryUnitConventions.MinVisibilityMeters,
                TelemetryUnitConventions.MaxVisibilityMeters,
                inclusiveMax: true),
            PrecipRate = NormalizeBounded(
                OrAbsent(frame.PrecipRate),
                TelemetryUnitConventions.MinPrecipRate,
                TelemetryUnitConventions.MaxPrecipRate,
                inclusiveMax: true),
            PrecipState = NormalizeBounded(
                OrAbsent(frame.PrecipState),
                TelemetryUnitConventions.MinPrecipState,
                TelemetryUnitConventions.MaxPrecipState,
                inclusiveMax: true),
            InCloud = NormalizeBool(OrAbsent(frame.InCloud)),
            StructuralIcePercent = NormalizeBounded(
                OrAbsent(frame.StructuralIcePercent),
                TelemetryUnitConventions.MinStructuralIcePercent,
                TelemetryUnitConventions.MaxStructuralIcePercent,
                inclusiveMax: true),
            EngineCount = NormalizeEngineCount(frame.EngineCount),
            ThrottleNormalized = NormalizeBounded(
                frame.ThrottleNormalized,
                TelemetryUnitConventions.MinNormalized,
                TelemetryUnitConventions.MaxNormalized,
                inclusiveMax: true),
            EngineRpmOrN1Normalized = NormalizeBounded(
                frame.EngineRpmOrN1Normalized,
                TelemetryUnitConventions.MinNormalized,
                TelemetryUnitConventions.MaxNormalized,
                inclusiveMax: true),
            EnginePowerChannels = NormalizeNormalizedList(frame.EnginePowerChannels),
            EngineThrottleChannels = NormalizeNormalizedList(frame.EngineThrottleChannels),
            EngineCombustionChannels = frame.EngineCombustionChannels,
            ElevatorNormalized = NormalizeBounded(
                frame.ElevatorNormalized,
                TelemetryUnitConventions.MinSurfaceNormalized,
                TelemetryUnitConventions.MaxSurfaceNormalized,
                inclusiveMax: true),
            AileronNormalized = NormalizeBounded(
                frame.AileronNormalized,
                TelemetryUnitConventions.MinSurfaceNormalized,
                TelemetryUnitConventions.MaxSurfaceNormalized,
                inclusiveMax: true),
            RudderNormalized = NormalizeBounded(
                frame.RudderNormalized,
                TelemetryUnitConventions.MinSurfaceNormalized,
                TelemetryUnitConventions.MaxSurfaceNormalized,
                inclusiveMax: true),
            ElevatorTrimNormalized = NormalizeBounded(
                frame.ElevatorTrimNormalized,
                TelemetryUnitConventions.MinSurfaceNormalized,
                TelemetryUnitConventions.MaxSurfaceNormalized,
                inclusiveMax: true),
            DistanceToWaypointNauticalMiles = NormalizeBounded(
                frame.DistanceToWaypointNauticalMiles,
                TelemetryUnitConventions.MinDistanceNm,
                TelemetryUnitConventions.MaxDistanceNm,
                inclusiveMax: true),
            OnGround = NormalizeBool(frame.OnGround),
            IsReplay = NormalizeBool(frame.IsReplay),
            SessionTitle = NormalizeString(frame.SessionTitle),
            AircraftTitle = NormalizeString(frame.AircraftTitle),
            AtcId = NormalizeString(frame.AtcId),
            NextWaypointIdent = NormalizeString(frame.NextWaypointIdent),
            GpsModeLabel = NormalizeString(frame.GpsModeLabel),
            ZuluTime = NormalizeTimestamp(frame.ZuluTime),
            LocalTime = NormalizeTimestamp(frame.LocalTime),
        };
    }

    private static RawTelemetryValue<T> OrAbsent<T>(RawTelemetryValue<T>? cell) =>
        cell ?? RawTelemetryValue<T>.Absent();

    private static RawTelemetryValue<double> NormalizeBounded(
        RawTelemetryValue<double> cell,
        double min,
        double max,
        bool inclusiveMax)
    {
        if (cell.Presence != RawTelemetryValuePresence.Received)
        {
            return cell;
        }

        var v = cell.Value;
        if (double.IsNaN(v) || double.IsInfinity(v))
        {
            return RawTelemetryValue<double>.Invalid(cell.ReceivedAtUtc);
        }

        var inRange = inclusiveMax ? v >= min && v <= max : v >= min && v < max;
        if (!inRange)
        {
            return RawTelemetryValue<double>.Invalid(cell.ReceivedAtUtc);
        }

        return cell;
    }

    private static RawTelemetryValue<double> NormalizeLongitude(RawTelemetryValue<double> cell)
    {
        if (cell.Presence != RawTelemetryValuePresence.Received)
        {
            return cell;
        }

        var v = cell.Value;
        if (double.IsNaN(v) || double.IsInfinity(v))
        {
            return RawTelemetryValue<double>.Invalid(cell.ReceivedAtUtc);
        }

        // Already in range — keep exact value (avoid FP churn from wrap).
        if (v >= TelemetryUnitConventions.MinLongitudeDegrees
            && v <= TelemetryUnitConventions.MaxLongitudeDegrees)
        {
            return cell;
        }

        // Wrap into [-180, 180]
        var lon = ((v + 180.0) % 360.0 + 360.0) % 360.0 - 180.0;
        if (lon < TelemetryUnitConventions.MinLongitudeDegrees
            || lon > TelemetryUnitConventions.MaxLongitudeDegrees)
        {
            return RawTelemetryValue<double>.Invalid(cell.ReceivedAtUtc);
        }

        return cell with { Value = lon };
    }

    private static RawTelemetryValue<double> NormalizeHeading(RawTelemetryValue<double> cell)
    {
        if (cell.Presence != RawTelemetryValuePresence.Received)
        {
            return cell;
        }

        var v = cell.Value;
        if (double.IsNaN(v) || double.IsInfinity(v))
        {
            return RawTelemetryValue<double>.Invalid(cell.ReceivedAtUtc);
        }

        var heading = TelemetryUnitConventions.NormalizeHeadingDegrees(v);
        return cell with { Value = heading };
    }

    private static RawTelemetryValue<int> NormalizeEngineCount(RawTelemetryValue<int> cell)
    {
        if (cell.Presence != RawTelemetryValuePresence.Received)
        {
            return cell;
        }

        var v = cell.Value;
        if (v < TelemetryUnitConventions.MinEngineCount || v > TelemetryUnitConventions.MaxEngineCount)
        {
            return RawTelemetryValue<int>.Invalid(cell.ReceivedAtUtc);
        }

        return cell;
    }

    private static IReadOnlyList<RawTelemetryValue<double>>? NormalizeNormalizedList(
        IReadOnlyList<RawTelemetryValue<double>>? channels)
    {
        if (channels is null || channels.Count == 0)
        {
            return channels;
        }

        var copy = new RawTelemetryValue<double>[channels.Count];
        for (var i = 0; i < channels.Count; i++)
        {
            copy[i] = NormalizeBounded(
                channels[i],
                TelemetryUnitConventions.MinNormalized,
                TelemetryUnitConventions.MaxNormalized,
                inclusiveMax: true);
        }

        return copy;
    }

    private static RawTelemetryValue<bool> NormalizeBool(RawTelemetryValue<bool> cell) => cell;

    private static RawTelemetryValue<string> NormalizeString(RawTelemetryValue<string> cell)
    {
        if (cell.Presence != RawTelemetryValuePresence.Received)
        {
            return cell;
        }

        return cell with { Value = cell.Value ?? string.Empty };
    }

    private static RawTelemetryValue<DateTimeOffset> NormalizeTimestamp(RawTelemetryValue<DateTimeOffset> cell)
    {
        if (cell.Presence != RawTelemetryValuePresence.Received)
        {
            return cell;
        }

        // Reject default / clearly unset timestamps.
        if (cell.Value == default)
        {
            return RawTelemetryValue<DateTimeOffset>.Invalid(cell.ReceivedAtUtc);
        }

        return cell;
    }
}
