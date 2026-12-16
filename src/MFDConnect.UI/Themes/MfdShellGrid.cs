namespace MFDConnect.UI.Themes;

/// <summary>
/// Official 768×768 MFD shell grid (016.2) — matches permanent shell 016.1.
/// Pages compose inside the content zone only; OSB strips are chrome, not widgets.
/// </summary>
public static class MfdShellGrid
{
    public const int VisibleSize = 768;

    public const int OsbStripTopBottom = 28;

    public const int OsbStripLeftRight = 56;

    public const int OsbSlotsPerEdge = 9;

    /// <summary>Central page host width: VisibleSize − 2 × OsbStripLeftRight.</summary>
    public const int ContentWidth = VisibleSize - (OsbStripLeftRight * 2);

    /// <summary>Central page host height: VisibleSize − 2 × OsbStripTopBottom.</summary>
    public const int ContentHeight = VisibleSize - (OsbStripTopBottom * 2);

    public const int SafeInset = 8;

    public const int ContentSafeWidth = ContentWidth - (SafeInset * 2);

    public const int ColumnCount = 8;

    public const int ColumnGutter = 8;

    /// <summary>Equal column width inside content safe area with gutters between columns.</summary>
    public const int ColumnWidth = (ContentSafeWidth - ((ColumnCount - 1) * ColumnGutter)) / ColumnCount;

    public const int RowHeightSm = 24;

    public const int RowHeightMd = 32;

    public const int RowHeightLg = 40;

    public const int RowHeightXl = 48;

    public const int SectionTitleHeight = 28;

    public const int PanelMinHeight = 64;

    public static int ColumnSpanWidth(int columns)
    {
        if (columns < 1)
        {
            return 0;
        }

        if (columns > ColumnCount)
        {
            columns = ColumnCount;
        }

        return (columns * ColumnWidth) + ((columns - 1) * ColumnGutter);
    }
}
