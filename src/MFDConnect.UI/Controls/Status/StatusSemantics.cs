using MFDConnect.UI.Themes;

namespace MFDConnect.UI.Controls.Status;

/// <summary>
/// Pure status → label / brush-key / glyph maps. No WinUI host required for tests.
/// Critical state is never color-only: label + glyph accompany the brush key.
/// </summary>
public static class StatusSemantics
{
    public static string ToDisplayLabel(StatusLevel level) => level switch
    {
        StatusLevel.Normal => "NORMAL",
        StatusLevel.Information => "INFORMATION",
        StatusLevel.Caution => "CAUTION",
        StatusLevel.Warning => "WARNING",
        StatusLevel.Failed => "FAILED",
        StatusLevel.Unavailable => "UNAVAILABLE",
        StatusLevel.NotImplemented => "NOT IMPLEMENTED",
        _ => "UNAVAILABLE",
    };

    public static string ToBrushKey(StatusLevel level) => level switch
    {
        StatusLevel.Normal => ThemeTokenKeys.OkBrush,
        StatusLevel.Information => ThemeTokenKeys.CyanBrush,
        StatusLevel.Caution => ThemeTokenKeys.CautionBrush,
        StatusLevel.Warning => ThemeTokenKeys.WarningBrush,
        StatusLevel.Failed => ThemeTokenKeys.ErrorBrush,
        StatusLevel.Unavailable => ThemeTokenKeys.DisabledBrush,
        StatusLevel.NotImplemented => ThemeTokenKeys.DisabledBrush,
        _ => ThemeTokenKeys.DisabledBrush,
    };

    /// <summary>ASCII glyph reinforcing the level (not color-only).</summary>
    public static string ToGlyph(StatusLevel level) => level switch
    {
        StatusLevel.Normal => "●",
        StatusLevel.Information => "ℹ",
        StatusLevel.Caution => "▲",
        StatusLevel.Warning => "■",
        StatusLevel.Failed => "✕",
        StatusLevel.Unavailable => "○",
        StatusLevel.NotImplemented => "–",
        _ => "○",
    };

    public static string ToDisplayLabel(ConnectionState state) => state switch
    {
        ConnectionState.Disconnected => "DISCONNECTED",
        ConnectionState.Connecting => "CONNECTING",
        ConnectionState.Connected => "CONNECTED",
        ConnectionState.Degraded => "DEGRADED",
        ConnectionState.Failed => "FAILED",
        _ => "DISCONNECTED",
    };

    public static StatusLevel ToStatusLevel(ConnectionState state) => state switch
    {
        ConnectionState.Disconnected => StatusLevel.Unavailable,
        ConnectionState.Connecting => StatusLevel.Information,
        ConnectionState.Connected => StatusLevel.Normal,
        ConnectionState.Degraded => StatusLevel.Caution,
        ConnectionState.Failed => StatusLevel.Failed,
        _ => StatusLevel.Unavailable,
    };

    public static string ToDisplayLabel(SeverityLevel severity) => severity switch
    {
        SeverityLevel.None => "NONE",
        SeverityLevel.Information => "INFORMATION",
        SeverityLevel.Caution => "CAUTION",
        SeverityLevel.Warning => "WARNING",
        SeverityLevel.Critical => "CRITICAL",
        _ => "NONE",
    };

    public static StatusLevel ToStatusLevel(SeverityLevel severity) => severity switch
    {
        SeverityLevel.None => StatusLevel.Normal,
        SeverityLevel.Information => StatusLevel.Information,
        SeverityLevel.Caution => StatusLevel.Caution,
        SeverityLevel.Warning => StatusLevel.Warning,
        SeverityLevel.Critical => StatusLevel.Failed,
        _ => StatusLevel.Normal,
    };
}
