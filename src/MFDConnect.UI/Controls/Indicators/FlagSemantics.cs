using MFDConnect.UI.Controls.Status;
using MFDConnect.UI.Themes;

namespace MFDConnect.UI.Controls.Indicators;

/// <summary>
/// Pure flag / mode / annunciator presentation maps. No WinUI host required for tests.
/// </summary>
public static class FlagSemantics
{
    public static string ToDisplayLabel(FlagState state) => state switch
    {
        FlagState.Off => "OFF",
        FlagState.On => "ON",
        FlagState.Armed => "ARMED",
        FlagState.Latched => "LATCHED",
        FlagState.Unavailable => "UNAVAILABLE",
        _ => "OFF",
    };

    public static string ToBrushKey(FlagState state) => state switch
    {
        FlagState.Off => ThemeTokenKeys.DisabledBrush,
        FlagState.On => ThemeTokenKeys.OkBrush,
        FlagState.Armed => ThemeTokenKeys.CautionBrush,
        FlagState.Latched => ThemeTokenKeys.WarningBrush,
        FlagState.Unavailable => ThemeTokenKeys.DisabledBrush,
        _ => ThemeTokenKeys.DisabledBrush,
    };

    public static string ToGlyph(FlagState state) => state switch
    {
        FlagState.Off => "○",
        FlagState.On => "●",
        FlagState.Armed => "▲",
        FlagState.Latched => "■",
        FlagState.Unavailable => "–",
        _ => "○",
    };

    public static bool IsActive(FlagState state)
        => state is FlagState.On or FlagState.Armed or FlagState.Latched;

    public static string ToDisplayLabel(bool isActive, string? activeText = null, string? inactiveText = null)
        => isActive
            ? (string.IsNullOrWhiteSpace(activeText) ? "ON" : activeText)
            : (string.IsNullOrWhiteSpace(inactiveText) ? "OFF" : inactiveText);

    public static string ToBrushKey(bool isActive, bool isAvailable)
    {
        if (!isAvailable)
        {
            return ThemeTokenKeys.DisabledBrush;
        }

        return isActive ? ThemeTokenKeys.OkBrush : ThemeTokenKeys.DisabledBrush;
    }

    public static string ResolveModeText(string? mode, bool isAvailable, string? unavailableText = null)
    {
        if (!isAvailable)
        {
            return string.IsNullOrWhiteSpace(unavailableText) ? "UNAVAILABLE" : unavailableText;
        }

        return string.IsNullOrWhiteSpace(mode) ? "—" : mode.Trim();
    }

    public static string ToAnnunciatorBrushKey(SeverityLevel severity, bool isLit, bool isAvailable)
    {
        if (!isAvailable || !isLit)
        {
            return ThemeTokenKeys.DisabledBrush;
        }

        return StatusSemantics.ToBrushKey(StatusSemantics.ToStatusLevel(severity));
    }

    public static string ToAnnunciatorGlyph(SeverityLevel severity, bool isLit)
    {
        if (!isLit)
        {
            return "○";
        }

        return StatusSemantics.ToGlyph(StatusSemantics.ToStatusLevel(severity));
    }
}
