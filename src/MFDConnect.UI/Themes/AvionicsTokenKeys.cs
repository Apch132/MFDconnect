namespace MFDConnect.UI.Themes;

/// <summary>
/// Stable resource keys for official MFD avionics tokens (016.2).
/// Presentation-only — distinct from Launcher <see cref="ThemeTokenKeys"/>.
/// </summary>
public static class AvionicsTokenKeys
{
    public const string BackgroundColor = "AvionicsBackgroundColor";
    public const string SurfaceColor = "AvionicsSurfaceColor";
    public const string SurfaceElevatedColor = "AvionicsSurfaceElevatedColor";
    public const string BorderColor = "AvionicsBorderColor";
    public const string InkColor = "AvionicsInkColor";
    public const string InkMutedColor = "AvionicsInkMutedColor";
    public const string NormalColor = "AvionicsNormalColor";
    public const string NavColor = "AvionicsNavColor";
    public const string CautionColor = "AvionicsCautionColor";
    public const string WarningColor = "AvionicsWarningColor";
    public const string FaultColor = "AvionicsFaultColor";
    public const string MagentaColor = "AvionicsMagentaColor";
    public const string DisabledColor = "AvionicsDisabledColor";
    public const string OfflineColor = "AvionicsOfflineColor";
    public const string FocusColor = "AvionicsFocusColor";
    public const string SelectedColor = "AvionicsSelectedColor";

    public const string BackgroundBrush = "AvionicsBackgroundBrush";
    public const string SurfaceBrush = "AvionicsSurfaceBrush";
    public const string SurfaceElevatedBrush = "AvionicsSurfaceElevatedBrush";
    public const string BorderBrush = "AvionicsBorderBrush";
    public const string InkBrush = "AvionicsInkBrush";
    public const string InkMutedBrush = "AvionicsInkMutedBrush";
    public const string NormalBrush = "AvionicsNormalBrush";
    public const string NavBrush = "AvionicsNavBrush";
    public const string CautionBrush = "AvionicsCautionBrush";
    public const string WarningBrush = "AvionicsWarningBrush";
    public const string FaultBrush = "AvionicsFaultBrush";
    public const string MagentaBrush = "AvionicsMagentaBrush";
    public const string DisabledBrush = "AvionicsDisabledBrush";
    public const string OfflineBrush = "AvionicsOfflineBrush";
    public const string FocusBrush = "AvionicsFocusBrush";
    public const string SelectedBrush = "AvionicsSelectedBrush";
    public const string ActiveFillBrush = "AvionicsActiveFillBrush";
    public const string SelectedFillBrush = "AvionicsSelectedFillBrush";
    public const string CautionFillBrush = "AvionicsCautionFillBrush";
    public const string WarningFillBrush = "AvionicsWarningFillBrush";
    public const string TrackBrush = "AvionicsTrackBrush";

    public const string PrimaryValueFontSize = "AvionicsPrimaryValueFontSize";
    public const string SecondaryValueFontSize = "AvionicsSecondaryValueFontSize";
    public const string UnitFontSize = "AvionicsUnitFontSize";
    public const string TitleFontSize = "AvionicsTitleFontSize";
    public const string SubtitleFontSize = "AvionicsSubtitleFontSize";
    public const string LabelFontSize = "AvionicsLabelFontSize";
    public const string OsbFontSize = "AvionicsOsbFontSize";
    public const string AlertFontSize = "AvionicsAlertFontSize";
    public const string AnnotationFontSize = "AvionicsAnnotationFontSize";
    public const string FontFamily = "AvionicsFontFamily";
    public const string ValueFontFamily = "AvionicsValueFontFamily";

    public const string Space1 = "AvionicsSpace1";
    public const string Space2 = "AvionicsSpace2";
    public const string Space3 = "AvionicsSpace3";
    public const string Space4 = "AvionicsSpace4";
    public const string PanelPadding = "AvionicsPanelPadding";
    public const string FramePadding = "AvionicsFramePadding";
    public const string ContentSafePadding = "AvionicsContentSafePadding";
    public const string CornerRadiusSm = "AvionicsCornerRadiusSm";
    public const string StrokeThin = "AvionicsStrokeThin";
    public const string StrokeMedium = "AvionicsStrokeMedium";

    public const string DurationColorMs = "AvionicsDurationColorMs";
    public const string DurationGaugeMs = "AvionicsDurationGaugeMs";
    public const string DurationNeedleMs = "AvionicsDurationNeedleMs";
    public const string DurationAppearMs = "AvionicsDurationAppearMs";
    public const string DurationStateMs = "AvionicsDurationStateMs";
    public const string DurationFadeMs = "AvionicsDurationFadeMs";

    public const string VisibleSize = "AvionicsVisibleSize";
    public const string OsbStripTopBottom = "AvionicsOsbStripTopBottom";
    public const string OsbStripLeftRight = "AvionicsOsbStripLeftRight";
    public const string ContentWidth = "AvionicsContentWidth";
    public const string ContentHeight = "AvionicsContentHeight";
    public const string SafeInset = "AvionicsSafeInset";
    public const string ColumnCount = "AvionicsColumnCount";
    public const string ColumnWidth = "AvionicsColumnWidth";

    public static readonly string[] RequiredTokenKeys =
    [
        BackgroundColor,
        SurfaceColor,
        BorderColor,
        InkColor,
        InkMutedColor,
        NormalColor,
        NavColor,
        CautionColor,
        WarningColor,
        FaultColor,
        MagentaColor,
        DisabledColor,
        OfflineColor,
        FocusColor,
        SelectedColor,
        BackgroundBrush,
        SurfaceBrush,
        InkBrush,
        NormalBrush,
        NavBrush,
        CautionBrush,
        WarningBrush,
        FaultBrush,
        MagentaBrush,
        DisabledBrush,
        OfflineBrush,
        FocusBrush,
        SelectedBrush,
        TrackBrush,
        PrimaryValueFontSize,
        SecondaryValueFontSize,
        UnitFontSize,
        TitleFontSize,
        SubtitleFontSize,
        LabelFontSize,
        OsbFontSize,
        AlertFontSize,
        AnnotationFontSize,
        FontFamily,
        ValueFontFamily,
        Space1,
        Space2,
        Space3,
        Space4,
        PanelPadding,
        FramePadding,
        ContentSafePadding,
        CornerRadiusSm,
        StrokeThin,
        StrokeMedium,
        DurationColorMs,
        DurationGaugeMs,
        DurationNeedleMs,
        DurationAppearMs,
        DurationStateMs,
        DurationFadeMs,
        VisibleSize,
        OsbStripTopBottom,
        OsbStripLeftRight,
        ContentWidth,
        ContentHeight,
        SafeInset,
        ColumnCount,
        ColumnWidth,
        "AvionicsActiveFillBrush",
        "AvionicsSelectedFillBrush",
        "AvionicsCautionFillBrush",
        "AvionicsWarningFillBrush",
        "AvionicsIconSizeMd",
        "AvionicsDotSize",
        "AvionicsBarThickness",
        "AvionicsOpacityDisabled",
        "AvionicsRowHeightMd",
    ];
}
