using MFDConnect.UI.Controls.Status;
using MFDConnect.UI.Themes;

namespace MFDConnect.UI.Controls.Diagnostics;

/// <summary>
/// Pure diagnostic / empty / error / offline presentation helpers. No WinUI host required.
/// </summary>
public static class DiagnosticSemantics
{
    public const string DefaultEmptyTitle = "NO DATA";
    public const string DefaultEmptyMessage = "Nothing to display.";
    public const string DefaultErrorTitle = "ERROR";
    public const string DefaultErrorMessage = "An error occurred.";
    public const string DefaultOfflineTitle = "OFFLINE";
    public const string DefaultOfflineMessage = "Connection unavailable.";
    public const string EmptyGlyph = "○";
    public const string ErrorGlyph = "✕";
    public const string OfflineGlyph = "⊘";
    public const string UnavailableText = "UNAVAILABLE";

    public static string ResolveEmptyTitle(string? title)
        => string.IsNullOrWhiteSpace(title) ? DefaultEmptyTitle : title.Trim();

    public static string ResolveEmptyMessage(string? message)
        => string.IsNullOrWhiteSpace(message) ? DefaultEmptyMessage : message.Trim();

    public static string ResolveErrorTitle(string? title)
        => string.IsNullOrWhiteSpace(title) ? DefaultErrorTitle : title.Trim();

    public static string ResolveErrorMessage(string? message)
        => string.IsNullOrWhiteSpace(message) ? DefaultErrorMessage : message.Trim();

    public static string ResolveOfflineTitle(string? title)
        => string.IsNullOrWhiteSpace(title) ? DefaultOfflineTitle : title.Trim();

    public static string ResolveOfflineMessage(string? message)
        => string.IsNullOrWhiteSpace(message) ? DefaultOfflineMessage : message.Trim();

    public static string ResolveBannerText(string? text, StatusLevel level)
    {
        if (!string.IsNullOrWhiteSpace(text))
        {
            return text.Trim();
        }

        return StatusSemantics.ToDisplayLabel(level);
    }

    public static string ResolveCardTitle(string? title, bool isAvailable)
    {
        if (!isAvailable)
        {
            return UnavailableText;
        }

        return string.IsNullOrWhiteSpace(title) ? string.Empty : title.Trim();
    }

    public static string ToBrushKey(StatusLevel level) => StatusSemantics.ToBrushKey(level);

    public static string ToGlyph(StatusLevel level) => StatusSemantics.ToGlyph(level);

    public static string ToEmptyBrushKey() => ThemeTokenKeys.InkMutedBrush;

    public static string ToErrorBrushKey() => ThemeTokenKeys.ErrorBrush;

    public static string ToOfflineBrushKey() => ThemeTokenKeys.DisabledBrush;
}
