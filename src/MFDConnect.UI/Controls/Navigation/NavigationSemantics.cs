using MFDConnect.UI.Themes;

namespace MFDConnect.UI.Controls.Navigation;

/// <summary>
/// Pure navigation chrome helpers (selection, breadcrumb, labels). No WinUI host required.
/// </summary>
public static class NavigationSemantics
{
    public const string DefaultSeparator = " › ";
    public const string SelectedGlyph = "▶";
    public const string IdleGlyph = "·";
    public const string UnavailableText = "UNAVAILABLE";

    public static int ClampIndex(int index, int count)
    {
        if (count <= 0)
        {
            return -1;
        }

        return Math.Clamp(index, 0, count - 1);
    }

    public static int MoveSelection(int selectedIndex, int count, int direction)
    {
        if (count <= 0)
        {
            return -1;
        }

        if (selectedIndex < 0)
        {
            return direction >= 0 ? 0 : count - 1;
        }

        if (direction == 0)
        {
            return ClampIndex(selectedIndex, count);
        }

        return ClampIndex(selectedIndex + Math.Sign(direction), count);
    }

    public static string FormatBreadcrumb(IReadOnlyList<string> segments, string? separator)
    {
        if (segments is null || segments.Count == 0)
        {
            return string.Empty;
        }

        var sep = string.IsNullOrEmpty(separator) ? DefaultSeparator : separator;
        var parts = new List<string>(segments.Count);
        foreach (var segment in segments)
        {
            if (!string.IsNullOrWhiteSpace(segment))
            {
                parts.Add(segment.Trim());
            }
        }

        return string.Join(sep, parts);
    }

    public static string ResolveTitle(string? title, bool isAvailable)
    {
        if (!isAvailable)
        {
            return UnavailableText;
        }

        return string.IsNullOrWhiteSpace(title) ? string.Empty : title.Trim();
    }

    public static string ResolveModeCue(string? modeCue, bool isAvailable)
    {
        if (!isAvailable)
        {
            return string.Empty;
        }

        return string.IsNullOrWhiteSpace(modeCue) ? string.Empty : modeCue.Trim().ToUpperInvariant();
    }

    public static string ToSelectionGlyph(bool isSelected) => isSelected ? SelectedGlyph : IdleGlyph;

    public static string ToBrushKey(bool isAvailable, bool isSelected)
    {
        if (!isAvailable)
        {
            return ThemeTokenKeys.DisabledBrush;
        }

        return isSelected ? ThemeTokenKeys.CyanBrush : ThemeTokenKeys.PhosphorBrush;
    }

    public static string FormatPosition(int selectedIndex, int count)
    {
        if (count <= 0)
        {
            return "0 / 0";
        }

        var displayIndex = selectedIndex < 0 ? 0 : selectedIndex + 1;
        return $"{displayIndex} / {count}";
    }
}
