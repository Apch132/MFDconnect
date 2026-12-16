using MFDConnect.UI.Controls.Values;
using MFDConnect.UI.Themes;

namespace MFDConnect.UI.Controls.Common;

/// <summary>
/// Pure numeric-editor presentation helpers (clamp, step, field index, commit). No WinUI host required.
/// </summary>
public static class NumericEditorSemantics
{
    public const string DefaultUnavailableText = "UNAVAILABLE";
    public const string EditingGlyph = "✎";
    public const string CommittedGlyph = "●";

    public static double Clamp(double value, double minimum, double maximum)
    {
        if (double.IsNaN(value) || double.IsInfinity(value))
        {
            return minimum;
        }

        if (double.IsNaN(minimum) || double.IsInfinity(minimum)
            || double.IsNaN(maximum) || double.IsInfinity(maximum)
            || maximum < minimum)
        {
            return value;
        }

        return Math.Clamp(value, minimum, maximum);
    }

    public static bool CanCommit(double value, double minimum, double maximum)
    {
        if (double.IsNaN(value) || double.IsInfinity(value))
        {
            return false;
        }

        if (double.IsNaN(minimum) || double.IsNaN(maximum) || maximum < minimum)
        {
            return true;
        }

        return value >= minimum && value <= maximum;
    }

    public static double ApplyStep(double value, double step, int direction, double minimum, double maximum)
    {
        if (direction == 0 || double.IsNaN(step) || step == 0d)
        {
            return Clamp(value, minimum, maximum);
        }

        var delta = Math.Abs(step) * Math.Sign(direction);
        return Clamp(value + delta, minimum, maximum);
    }

    public static double ResolveStep(bool useFineStep, double coarseStep, double fineStep)
    {
        var step = useFineStep ? fineStep : coarseStep;
        if (double.IsNaN(step) || step == 0d)
        {
            step = useFineStep ? 1d : 10d;
        }

        return Math.Abs(step);
    }

    /// <summary>LEFT / RIGHT field selection — wraps within [0, fieldCount).</summary>
    public static int MoveField(int activeFieldIndex, int fieldCount, int direction)
    {
        if (fieldCount <= 0)
        {
            return 0;
        }

        var index = activeFieldIndex % fieldCount;
        if (index < 0)
        {
            index += fieldCount;
        }

        if (direction == 0)
        {
            return index;
        }

        index = (index + Math.Sign(direction) + fieldCount) % fieldCount;
        return index;
    }

    /// <summary>
    /// Digit-by-digit nudge: adjusts the digit at <paramref name="digitIndex"/> from the right (0 = units).
    /// </summary>
    public static double ApplyDigitStep(
        double value,
        int digitIndex,
        int direction,
        double minimum,
        double maximum)
    {
        if (direction == 0 || digitIndex < 0)
        {
            return Clamp(value, minimum, maximum);
        }

        var place = Math.Pow(10, digitIndex);
        return Clamp(value + (place * Math.Sign(direction)), minimum, maximum);
    }

    public static string FormatValue(double value, string? format, bool isAvailable, string? unavailableText = null)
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

    public static string FormatWithUnit(
        double value,
        string? unit,
        string? format,
        bool isAvailable,
        string? unavailableText = null)
    {
        var text = FormatValue(value, format, isAvailable, unavailableText);
        if (!isAvailable || string.IsNullOrWhiteSpace(unit))
        {
            return text;
        }

        return ValuePresentation.FormatWithUnit(text, unit, isAvailable: true);
    }

    public static string ToBrushKey(bool isAvailable, bool isEditing)
    {
        if (!isAvailable)
        {
            return ThemeTokenKeys.DisabledBrush;
        }

        return isEditing ? ThemeTokenKeys.CyanBrush : ThemeTokenKeys.PhosphorBrush;
    }

    public static string ToStateGlyph(bool isEditing) => isEditing ? EditingGlyph : CommittedGlyph;

    public static string ToModeLabel(NumericEditMode mode, bool useFineStep) => mode switch
    {
        NumericEditMode.DigitByDigit => "DIGIT",
        NumericEditMode.CoarseFine => useFineStep ? "FINE" : "COARSE",
        _ => "COARSE",
    };
}
