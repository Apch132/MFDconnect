using System.Globalization;
using MFDConnect.Shared.Models.Telemetry;

namespace MFDConnect.Shared.Presentation;

/// <summary>
/// Shared honesty helpers for systems pages — availability labels, safe derivations, display cells.
/// </summary>
public static class SystemsAvailability
{
    public static string Label(SystemsFacetStatus status) => status switch
    {
        SystemsFacetStatus.Available => "Available",
        SystemsFacetStatus.Partial => "Partial",
        SystemsFacetStatus.Stale => "Stale",
        _ => "Unavailable",
    };

    /// <summary>
    /// Synthesize page status from observed cells.
    /// <paramref name="coreKnown"/> = count of core fields with <see cref="TelemetryValue{T}.HasValue"/>.
    /// <paramref name="coreExpected"/> = total core fields considered for completeness.
    /// </summary>
    public static SystemsFacetStatus Synthesize(
        int coreKnown,
        int coreExpected,
        bool anyStaleAmongKnown,
        bool anyCurrentAmongKnown)
    {
        if (coreExpected <= 0 || coreKnown <= 0)
        {
            return SystemsFacetStatus.Unavailable;
        }

        if (anyStaleAmongKnown && !anyCurrentAmongKnown)
        {
            return SystemsFacetStatus.Stale;
        }

        if (coreKnown < coreExpected)
        {
            return SystemsFacetStatus.Partial;
        }

        return anyStaleAmongKnown ? SystemsFacetStatus.Partial : SystemsFacetStatus.Available;
    }

    public static SystemsFacetStatus Synthesize(params bool[] coreHasValueFlags)
    {
        ArgumentNullException.ThrowIfNull(coreHasValueFlags);
        var known = coreHasValueFlags.Count(x => x);
        return Synthesize(
            coreKnown: known,
            coreExpected: coreHasValueFlags.Length,
            anyStaleAmongKnown: false,
            anyCurrentAmongKnown: known > 0);
    }

    public static SystemsFacetStatus SynthesizeFromQualities(
        IReadOnlyList<TelemetryValueQuality> qualities,
        int coreExpected)
    {
        ArgumentNullException.ThrowIfNull(qualities);

        var known = 0;
        var anyStale = false;
        var anyCurrent = false;
        foreach (var q in qualities)
        {
            if (q is TelemetryValueQuality.Current or TelemetryValueQuality.Stale)
            {
                known++;
                if (q == TelemetryValueQuality.Stale)
                {
                    anyStale = true;
                }
                else
                {
                    anyCurrent = true;
                }
            }
        }

        return Synthesize(known, coreExpected, anyStale, anyCurrent);
    }

    public static SystemsDisplayRow Cell(
        string label,
        TelemetryValue<double> value,
        string format,
        string? unit = null,
        double? barNormalized = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(label);
        ArgumentException.ThrowIfNullOrWhiteSpace(format);

        if (!value.HasValue)
        {
            return Unavailable(label, TelemetryDisplay.QualityHint(value), unit);
        }

        var text = value.Value.ToString(format, CultureInfo.InvariantCulture);
        if (!string.IsNullOrWhiteSpace(unit))
        {
            text = $"{text} {unit}";
        }

        return new SystemsDisplayRow(
            label,
            text,
            IsAvailable: true,
            QualityHint: TelemetryDisplay.QualityHint(value),
            BarNormalized: barNormalized,
            Unit: unit);
    }

    public static SystemsDisplayRow Cell(
        string label,
        TelemetryValue<bool> value,
        string trueText,
        string falseText)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(label);
        ArgumentNullException.ThrowIfNull(trueText);
        ArgumentNullException.ThrowIfNull(falseText);

        if (!value.HasValue)
        {
            return Unavailable(label, TelemetryDisplay.QualityHint(value));
        }

        return new SystemsDisplayRow(
            label,
            value.Value ? trueText : falseText,
            IsAvailable: true,
            QualityHint: TelemetryDisplay.QualityHint(value));
    }

    public static SystemsDisplayRow Cell(
        string label,
        TelemetryValue<int> value,
        string? unit = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(label);

        if (!value.HasValue)
        {
            return Unavailable(label, TelemetryDisplay.QualityHint(value), unit);
        }

        var text = value.Value.ToString(CultureInfo.InvariantCulture);
        if (!string.IsNullOrWhiteSpace(unit))
        {
            text = $"{text} {unit}";
        }

        return new SystemsDisplayRow(
            label,
            text,
            IsAvailable: true,
            QualityHint: TelemetryDisplay.QualityHint(value),
            Unit: unit);
    }

    public static SystemsDisplayRow Unavailable(
        string label,
        string qualityHint = TelemetryDisplay.Placeholder,
        string? unit = null) =>
        new(
            label,
            string.IsNullOrWhiteSpace(qualityHint) ? TelemetryDisplay.Placeholder : qualityHint,
            IsAvailable: false,
            QualityHint: qualityHint,
            Unit: unit);

    public static SystemsDisplayRow Text(string label, string valueText, bool isAvailable = true) =>
        new(label, valueText, isAvailable);

    /// <summary>
    /// Percent only when capacity &gt; 0 and both quantity and capacity are present.
    /// Prefers an already-projected percent cell when available.
    /// </summary>
    public static TelemetryValue<double> ResolvePercent(
        TelemetryValue<double> projectedPercent,
        TelemetryValue<double> quantity,
        TelemetryValue<double> capacity)
    {
        if (projectedPercent.HasValue)
        {
            return projectedPercent;
        }

        if (!quantity.HasValue || !capacity.HasValue || capacity.Value <= 0)
        {
            return TelemetryValue<double>.Unavailable(quantity.ReceivedAtUtc ?? capacity.ReceivedAtUtc);
        }

        var pct = quantity.Value / capacity.Value * 100.0;
        var at = quantity.ReceivedAtUtc ?? capacity.ReceivedAtUtc ?? DateTimeOffset.UtcNow;
        var stale = quantity.Quality == TelemetryValueQuality.Stale
                    || capacity.Quality == TelemetryValueQuality.Stale;
        return stale
            ? TelemetryValue<double>.Stale(pct, at)
            : TelemetryValue<double>.Current(pct, at);
    }

    /// <summary>
    /// Endurance hours only when quantity and positive flow are both valid. Never divides by zero.
    /// </summary>
    public static TelemetryValue<double> TryEnduranceHours(
        TelemetryValue<double> quantity,
        TelemetryValue<double> flowPerHour)
    {
        if (!quantity.HasValue || !flowPerHour.HasValue || flowPerHour.Value <= 0)
        {
            return TelemetryValue<double>.Unavailable(quantity.ReceivedAtUtc ?? flowPerHour.ReceivedAtUtc);
        }

        var hours = quantity.Value / flowPerHour.Value;
        var at = quantity.ReceivedAtUtc ?? flowPerHour.ReceivedAtUtc ?? DateTimeOffset.UtcNow;
        var stale = quantity.Quality == TelemetryValueQuality.Stale
                    || flowPerHour.Quality == TelemetryValueQuality.Stale;
        return stale
            ? TelemetryValue<double>.Stale(hours, at)
            : TelemetryValue<double>.Current(hours, at);
    }

    public static double? BarFromPercent(TelemetryValue<double> percent) =>
        percent.HasValue ? Math.Clamp(percent.Value / 100.0, 0d, 1d) : null;

    public static double? BarFromUnitInterval(TelemetryValue<double> value) =>
        value.HasValue ? Math.Clamp(value.Value, 0d, 1d) : null;
}
