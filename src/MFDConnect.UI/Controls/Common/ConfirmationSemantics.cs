using MFDConnect.UI.Themes;

namespace MFDConnect.UI.Controls.Common;

/// <summary>Outcome of a physical-button confirmation / action prompt.</summary>
public enum ConfirmationOutcome
{
    None = 0,
    Confirmed = 1,
    Cancelled = 2,
}

/// <summary>
/// Pure confirmation / action-prompt presentation helpers. No WinUI host required.
/// </summary>
public static class ConfirmationSemantics
{
    public const string DefaultConfirmLabel = "VALIDATE";
    public const string DefaultCancelLabel = "BACK";
    public const string DefaultDestructiveConfirmLabel = "CONFIRM";
    public const string ConfirmGlyph = "■";
    public const string CancelGlyph = "×";

    public static string ResolveConfirmLabel(bool isDestructive, string? customLabel)
    {
        if (!string.IsNullOrWhiteSpace(customLabel))
        {
            return customLabel.Trim();
        }

        return isDestructive ? DefaultDestructiveConfirmLabel : DefaultConfirmLabel;
    }

    public static string ResolveCancelLabel(string? customLabel)
        => string.IsNullOrWhiteSpace(customLabel) ? DefaultCancelLabel : customLabel.Trim();

    public static string ToConfirmBrushKey(bool isDestructive)
        => isDestructive ? ThemeTokenKeys.WarningBrush : ThemeTokenKeys.OkBrush;

    public static string ToCancelBrushKey() => ThemeTokenKeys.InkMutedBrush;

    public static string FormatPrompt(string? title, string? message)
    {
        var t = title?.Trim() ?? string.Empty;
        var m = message?.Trim() ?? string.Empty;
        if (string.IsNullOrEmpty(t))
        {
            return m;
        }

        if (string.IsNullOrEmpty(m))
        {
            return t;
        }

        return $"{t} — {m}";
    }

    public static ConfirmationOutcome ApplyConfirm(ConfirmationOutcome current)
        => ConfirmationOutcome.Confirmed;

    public static ConfirmationOutcome ApplyCancel(ConfirmationOutcome current)
        => ConfirmationOutcome.Cancelled;
}
