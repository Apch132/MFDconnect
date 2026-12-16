using MFDConnect.UI.Themes;

namespace MFDConnect.UI.Controls.Common;

/// <summary>
/// Pure list selection helpers (index, page, empty, position). No WinUI host required.
/// </summary>
public static class ListSemantics
{
    public const string DefaultEmptyText = "NO ITEMS";
    public const string SelectedGlyph = "▶";
    public const string IdleGlyph = "·";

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

    public static int PageSelection(int selectedIndex, int count, int pageSize, int direction)
    {
        if (count <= 0)
        {
            return -1;
        }

        var size = pageSize > 0 ? pageSize : 1;
        var delta = size * Math.Sign(direction == 0 ? 1 : direction);
        var start = selectedIndex < 0 ? 0 : selectedIndex;
        return ClampIndex(start + delta, count);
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

    public static string ResolveEmpty(int count, string? emptyText)
    {
        if (count > 0)
        {
            return string.Empty;
        }

        return string.IsNullOrWhiteSpace(emptyText) ? DefaultEmptyText : emptyText.Trim();
    }

    public static string ToSelectionGlyph(bool isSelected) => isSelected ? SelectedGlyph : IdleGlyph;

    public static string ToBrushKey(bool isAvailable, bool isSelected, bool isEnabled)
    {
        if (!isAvailable || !isEnabled)
        {
            return ThemeTokenKeys.DisabledBrush;
        }

        return isSelected ? ThemeTokenKeys.CyanBrush : ThemeTokenKeys.PhosphorBrush;
    }

    public static bool IsEmpty(int count) => count <= 0;
}
