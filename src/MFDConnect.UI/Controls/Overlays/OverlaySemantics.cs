using MFDConnect.UI.Controls.Status;
using MFDConnect.UI.Themes;

namespace MFDConnect.UI.Controls.Overlays;

/// <summary>
/// Pure overlay / busy / blocking presentation helpers. No WinUI host required.
/// </summary>
public static class OverlaySemantics
{
    public const double DefaultDimOpacity = 0.65;
    public const string DefaultLoadingMessage = "LOADING…";
    public const string DefaultBusyLabel = "BUSY";
    public const string DefaultBlockingTitle = "ATTENTION";
    public const string DefaultAcknowledgeLabel = "VALIDATE";
    public const string BusyGlyph = "◎";
    public const string LoadingGlyph = "…";

    public static double ClampDimOpacity(double opacity)
        => Math.Clamp(opacity, 0d, 1d);

    public static string ResolveLoadingMessage(string? message)
        => string.IsNullOrWhiteSpace(message) ? DefaultLoadingMessage : message.Trim();

    public static string ResolveBusyLabel(string? label, bool isBusy)
    {
        if (!isBusy)
        {
            return string.Empty;
        }

        return string.IsNullOrWhiteSpace(label) ? DefaultBusyLabel : label.Trim().ToUpperInvariant();
    }

    public static string ResolveBlockingTitle(string? title)
        => string.IsNullOrWhiteSpace(title) ? DefaultBlockingTitle : title.Trim();

    public static string ResolveAcknowledgeLabel(string? label)
        => string.IsNullOrWhiteSpace(label) ? DefaultAcknowledgeLabel : label.Trim();

    public static string ToBusyBrushKey(bool isBusy, bool isAvailable)
    {
        if (!isAvailable)
        {
            return ThemeTokenKeys.DisabledBrush;
        }

        return isBusy ? ThemeTokenKeys.CyanBrush : ThemeTokenKeys.InkMutedBrush;
    }

    public static string ToBlockingBrushKey(StatusLevel severity) => severity switch
    {
        StatusLevel.Normal => ThemeTokenKeys.OkBrush,
        StatusLevel.Information => ThemeTokenKeys.CyanBrush,
        StatusLevel.Caution => ThemeTokenKeys.CautionBrush,
        StatusLevel.Warning => ThemeTokenKeys.WarningBrush,
        StatusLevel.Failed => ThemeTokenKeys.ErrorBrush,
        StatusLevel.Unavailable => ThemeTokenKeys.DisabledBrush,
        StatusLevel.NotImplemented => ThemeTokenKeys.DisabledBrush,
        _ => ThemeTokenKeys.CautionBrush,
    };
}
