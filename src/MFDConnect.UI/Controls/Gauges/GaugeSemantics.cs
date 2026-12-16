using MFDConnect.UI.Controls.Values;
using MFDConnect.UI.Themes;

namespace MFDConnect.UI.Controls.Gauges;

/// <summary>
/// Pure gauge presentation helpers (zones, ticks, sweep). No WinUI host required for tests.
/// </summary>
public static class GaugeSemantics
{
    public const string DefaultUnavailableText = "UNAVAILABLE";

    /// <summary>
    /// Resolves zone from absolute thresholds. Values at/above warning beat caution.
    /// Unused thresholds: pass <see cref="double.NaN"/>.
    /// </summary>
    public static GaugeZone ResolveZone(double value, double cautionThreshold, double warningThreshold)
    {
        if (double.IsNaN(value) || double.IsInfinity(value))
        {
            return GaugeZone.Normal;
        }

        var hasWarning = !double.IsNaN(warningThreshold) && !double.IsInfinity(warningThreshold);
        var hasCaution = !double.IsNaN(cautionThreshold) && !double.IsInfinity(cautionThreshold);

        if (hasWarning && value >= warningThreshold)
        {
            return GaugeZone.Warning;
        }

        if (hasCaution && value >= cautionThreshold)
        {
            return GaugeZone.Caution;
        }

        return GaugeZone.Normal;
    }

    public static string ToDisplayLabel(GaugeZone zone) => zone switch
    {
        GaugeZone.Normal => "NORMAL",
        GaugeZone.Caution => "CAUTION",
        GaugeZone.Warning => "WARNING",
        _ => "NORMAL",
    };

    public static string ToBrushKey(GaugeZone zone) => zone switch
    {
        GaugeZone.Normal => ThemeTokenKeys.OkBrush,
        GaugeZone.Caution => ThemeTokenKeys.CautionBrush,
        GaugeZone.Warning => ThemeTokenKeys.WarningBrush,
        _ => ThemeTokenKeys.OkBrush,
    };

    public static string ToBrushKey(double value, double cautionThreshold, double warningThreshold, bool isAvailable)
    {
        if (!isAvailable)
        {
            return ThemeTokenKeys.DisabledBrush;
        }

        return ToBrushKey(ResolveZone(value, cautionThreshold, warningThreshold));
    }

    public static string FormatValue(double value, bool isAvailable, string? format = null, string? unavailableText = null)
    {
        if (!isAvailable)
        {
            return string.IsNullOrWhiteSpace(unavailableText)
                ? DefaultUnavailableText
                : unavailableText;
        }

        if (double.IsNaN(value) || double.IsInfinity(value))
        {
            return DefaultUnavailableText;
        }

        return string.IsNullOrWhiteSpace(format)
            ? value.ToString("0.##")
            : value.ToString(format);
    }

    /// <summary>Evenly spaced tick ratios in [0, 1], inclusive endpoints when count ≥ 2.</summary>
    public static IReadOnlyList<double> TickRatios(int tickCount)
    {
        if (tickCount <= 0)
        {
            return Array.Empty<double>();
        }

        if (tickCount == 1)
        {
            return (double[])[0.5d];
        }

        var ratios = new double[tickCount];
        for (var i = 0; i < tickCount; i++)
        {
            ratios[i] = i / (double)(tickCount - 1);
        }

        return ratios;
    }

    /// <summary>Maps normalized ratio [0,1] to sweep degrees within an arc span.</summary>
    public static double SweepDegrees(double ratio, double totalSweepDegrees)
    {
        var clamped = Math.Clamp(ratio, 0d, 1d);
        if (double.IsNaN(totalSweepDegrees) || double.IsInfinity(totalSweepDegrees))
        {
            return 0d;
        }

        return clamped * totalSweepDegrees;
    }

    public static double Normalize(double value, double minimum, double maximum)
        => ValuePresentation.Normalize(value, minimum, maximum);
}
