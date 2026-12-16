namespace MFDConnect.UI.Controls.Indicators;

/// <summary>
/// Pure trend → glyph / label maps. Presentation only.
/// </summary>
public static class TrendSemantics
{
    public static string ToDisplayLabel(TrendDirection direction) => direction switch
    {
        TrendDirection.Unknown => "UNKNOWN",
        TrendDirection.Flat => "FLAT",
        TrendDirection.Rising => "RISING",
        TrendDirection.Falling => "FALLING",
        _ => "UNKNOWN",
    };

    public static string ToGlyph(TrendDirection direction) => direction switch
    {
        TrendDirection.Unknown => "·",
        TrendDirection.Flat => "→",
        TrendDirection.Rising => "↑",
        TrendDirection.Falling => "↓",
        _ => "·",
    };
}
