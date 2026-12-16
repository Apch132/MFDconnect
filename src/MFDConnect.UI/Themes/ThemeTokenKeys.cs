namespace MFDConnect.UI.Themes;

/// <summary>
/// Stable resource keys for Dark Tactical tokens (008.1).
/// Presentation-only — no Core / SimConnect / Aircraft State.
/// </summary>
public static class ThemeTokenKeys
{
    // Palette
    public const string BackgroundColor = "MfdBackgroundColor";
    public const string SurfaceColor = "MfdSurfaceColor";
    public const string SurfaceElevatedColor = "MfdSurfaceElevatedColor";
    public const string BorderColor = "MfdBorderColor";
    public const string PhosphorColor = "MfdPhosphorColor";
    public const string PhosphorDimColor = "MfdPhosphorDimColor";
    public const string InkColor = "MfdInkColor";
    public const string InkMutedColor = "MfdInkMutedColor";
    public const string CyanColor = "MfdCyanColor";
    public const string CautionColor = "MfdCautionColor";
    public const string WarningColor = "MfdWarningColor";
    public const string OkColor = "MfdOkColor";
    public const string ErrorColor = "MfdErrorColor";
    public const string DisabledColor = "MfdDisabledColor";

    public const string BackgroundBrush = "MfdBackgroundBrush";
    public const string SurfaceBrush = "MfdSurfaceBrush";
    public const string SurfaceElevatedBrush = "MfdSurfaceElevatedBrush";
    public const string BorderBrush = "MfdBorderBrush";
    public const string PhosphorBrush = "MfdPhosphorBrush";
    public const string PhosphorDimBrush = "MfdPhosphorDimBrush";
    public const string InkBrush = "MfdInkBrush";
    public const string InkMutedBrush = "MfdInkMutedBrush";
    public const string CyanBrush = "MfdCyanBrush";
    public const string CautionBrush = "MfdCautionBrush";
    public const string WarningBrush = "MfdWarningBrush";
    public const string OkBrush = "MfdOkBrush";
    public const string ErrorBrush = "MfdErrorBrush";
    public const string DisabledBrush = "MfdDisabledBrush";

    // Typography
    public const string DisplayFontSize = "MfdDisplayFontSize";
    public const string TitleFontSize = "MfdTitleFontSize";
    public const string HeaderFontSize = "MfdHeaderFontSize";
    public const string BodyFontSize = "MfdBodyFontSize";
    public const string CaptionFontSize = "MfdCaptionFontSize";
    public const string MonoFontSize = "MfdMonoFontSize";
    public const string FontFamily = "MfdFontFamily";
    public const string MonoFontFamily = "MfdMonoFontFamily";

    // Spacing
    public const string Space1 = "MfdSpace1";
    public const string Space2 = "MfdSpace2";
    public const string Space3 = "MfdSpace3";
    public const string Space4 = "MfdSpace4";
    public const string Space5 = "MfdSpace5";
    public const string Space6 = "MfdSpace6";

    // Margins / padding
    public const string MarginXs = "MfdMarginXs";
    public const string MarginSm = "MfdMarginSm";
    public const string MarginMd = "MfdMarginMd";
    public const string MarginLg = "MfdMarginLg";
    public const string ShellPadding = "MfdShellPadding";
    public const string PanelPadding = "MfdPanelPadding";
    public const string SectionPadding = "MfdSectionPadding";
    public const string CardPadding = "MfdCardPadding";
    public const string ContentSafePadding = "MfdContentSafePadding";

    // Radii / thicknesses
    public const string CornerRadiusMd = "MfdCornerRadiusMd";
    public const string CornerRadius = "MfdCornerRadius";
    public const string BorderThicknessThin = "MfdBorderThicknessThin";
    public const string BorderThicknessMedium = "MfdBorderThicknessMedium";

    // Launcher grid (015.0–015.2)
    public const string LauncherNavWidth = "LauncherNavWidth";
    public const string LauncherBodyColumnSpacing = "LauncherBodyColumnSpacing";
    public const string LauncherBodyMargin = "LauncherBodyMargin";
    public const string LauncherNavPadding = "LauncherNavPadding";
    public const string LauncherAccentBar = "LauncherAccentBar";
    public const string LauncherWorkspaceAccent = "LauncherWorkspaceAccent";
    public const string LauncherChromePadding = "LauncherChromePadding";
    public const string LauncherNavLabelMargin = "LauncherNavLabelMargin";
    public const string LauncherNavItemMargin = "LauncherNavItemMargin";
    public const string LauncherPlaceholderPadding = "LauncherPlaceholderPadding";
    public const string MfdButtonPadding = "MfdButtonPadding";
    public const string MfdButtonCompactMinWidth = "MfdButtonCompactMinWidth";
    public const string MfdButtonCompactPadding = "MfdButtonCompactPadding";
    public const string LauncherSeparatorMargin = "LauncherSeparatorMargin";
    public const string LauncherPagePadding = "LauncherPagePadding";
    public const string MfdDialogPadding = "MfdDialogPadding";
    public const string MfdBadgePadding = "MfdBadgePadding";
    public const string VioletBrush = "MfdVioletBrush";
    public const string ModalDimBrush = "MfdModalDimBrush";
    public const string OverlayBrush = "MfdOverlayBrush";

    // Layout Builder (015.3)
    public const string LayoutBuilderRailWidth = "LayoutBuilderRailWidth";
    public const string LayoutBuilderPaletteWidth = "LayoutBuilderPaletteWidth";
    public const string LayoutBuilderStageMinWidth = "LayoutBuilderStageMinWidth";
    public const string LayoutBuilderColumnSpacing = "LayoutBuilderColumnSpacing";
    public const string LayoutBuilderStagePadding = "LayoutBuilderStagePadding";
    public const string LayoutBuilderStageAccent = "LayoutBuilderStageAccent";
    public const string LayoutBuilderChipPadding = "LayoutBuilderChipPadding";
    public const string LayoutBuilderDropFillCyan = "LayoutBuilderDropFillCyan";
    public const string LayoutBuilderDropFillPhosphor = "LayoutBuilderDropFillPhosphor";

    // Launcher pages (015.4)
    public const string LauncherComboMinWidth = "LauncherComboMinWidth";
    public const string LauncherFieldLabelWidth = "LauncherFieldLabelWidth";
    public const string LauncherMetricTileMinHeight = "LauncherMetricTileMinHeight";
    public const string LauncherListItemPadding = "LauncherListItemPadding";
    public const string LauncherListItemMargin = "LauncherListItemMargin";

    // Status semantic brushes (OK / Warning / Error / Disabled)
    public static readonly string[] StatusBrushes =
    [
        OkBrush,
        CautionBrush,
        WarningBrush,
        ErrorBrush,
        DisabledBrush,
    ];

    // Required token keys present in DarkTacticalTokens.xaml
    public static readonly string[] RequiredTokenKeys =
    [
        BackgroundColor,
        SurfaceColor,
        SurfaceElevatedColor,
        BorderColor,
        PhosphorColor,
        PhosphorDimColor,
        InkColor,
        InkMutedColor,
        CyanColor,
        CautionColor,
        WarningColor,
        OkColor,
        ErrorColor,
        DisabledColor,
        BackgroundBrush,
        SurfaceBrush,
        PhosphorBrush,
        OkBrush,
        ErrorBrush,
        DisabledBrush,
        DisplayFontSize,
        HeaderFontSize,
        BodyFontSize,
        CaptionFontSize,
        MonoFontSize,
        FontFamily,
        MonoFontFamily,
        Space1,
        Space2,
        Space3,
        Space4,
        MarginSm,
        MarginMd,
        MarginLg,
        ShellPadding,
        PanelPadding,
        CornerRadiusMd,
        BorderThicknessThin,
        LauncherNavWidth,
        LauncherBodyColumnSpacing,
        LauncherBodyMargin,
        LauncherNavPadding,
        LauncherAccentBar,
        LauncherWorkspaceAccent,
        LauncherChromePadding,
        LauncherNavLabelMargin,
        LauncherNavItemMargin,
        LauncherPlaceholderPadding,
        MfdButtonPadding,
        MfdButtonCompactMinWidth,
        MfdButtonCompactPadding,
        LauncherSeparatorMargin,
        LauncherPagePadding,
        MfdDialogPadding,
        MfdBadgePadding,
        VioletBrush,
        ModalDimBrush,
        OverlayBrush,
        LayoutBuilderRailWidth,
        LayoutBuilderPaletteWidth,
        LayoutBuilderStageMinWidth,
        LayoutBuilderColumnSpacing,
        LayoutBuilderStagePadding,
        LayoutBuilderStageAccent,
        LayoutBuilderChipPadding,
        LayoutBuilderDropFillCyan,
        LayoutBuilderDropFillPhosphor,
        LauncherComboMinWidth,
        LauncherFieldLabelWidth,
        LauncherMetricTileMinHeight,
        LauncherListItemPadding,
        LauncherListItemMargin,
        "MfdBorderStrongColor",
        "MfdAccentDimBrush",
        "LauncherWorkspacePadding",
        "LauncherStatusBarPadding",
        "MfdD1PhysicalWidth",
        "MfdD1VisibleOffsetY",
        "MfdD1VisibleSize",
        "MfdD1SafeInsetX",
    ];
}
