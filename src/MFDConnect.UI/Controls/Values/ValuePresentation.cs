namespace MFDConnect.UI.Controls.Values;

/// <summary>
/// Pure value / unit / progress presentation helpers. No WinUI host required for tests.
/// </summary>
public static class ValuePresentation
{
    public const string DefaultUnavailableText = "UNAVAILABLE";

    public static string ResolveDisplay(string? value, bool isAvailable, string? unavailableText = null)
    {
        if (!isAvailable)
        {
            return string.IsNullOrWhiteSpace(unavailableText)
                ? DefaultUnavailableText
                : unavailableText;
        }

        return value ?? string.Empty;
    }

    public static string FormatWithUnit(
        string? value,
        string? unit,
        bool isAvailable,
        string? unavailableText = null)
    {
        if (!isAvailable)
        {
            return ResolveDisplay(value, isAvailable: false, unavailableText);
        }

        var text = value ?? string.Empty;
        if (string.IsNullOrWhiteSpace(unit))
        {
            return text;
        }

        if (string.IsNullOrWhiteSpace(text))
        {
            return unit.Trim();
        }

        return $"{text} {unit.Trim()}";
    }

    public static string FormatLabeled(
        string? label,
        string? value,
        string? unit,
        bool isAvailable,
        string? unavailableText = null)
    {
        var display = FormatWithUnit(value, unit, isAvailable, unavailableText);
        if (string.IsNullOrWhiteSpace(label))
        {
            return display;
        }

        return string.IsNullOrWhiteSpace(display)
            ? label.Trim()
            : $"{label.Trim()}  {display}";
    }

    /// <summary>Clamp-normalize <paramref name="value"/> into [0, 1] for progress / level fills.</summary>
    public static double Normalize(double value, double minimum, double maximum)
    {
        if (double.IsNaN(value) || double.IsInfinity(value)
            || double.IsNaN(minimum) || double.IsNaN(maximum)
            || maximum <= minimum)
        {
            return 0d;
        }

        return Math.Clamp((value - minimum) / (maximum - minimum), 0d, 1d);
    }

    public static int ActiveSegmentCount(double value, double minimum, double maximum, int segmentCount)
    {
        if (segmentCount <= 0)
        {
            return 0;
        }

        var ratio = Normalize(value, minimum, maximum);
        return (int)Math.Round(ratio * segmentCount, MidpointRounding.AwayFromZero);
    }
}
