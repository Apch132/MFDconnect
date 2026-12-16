namespace MFDConnect.UI.Controls.Avionics;

/// <summary>
/// Catalogue of official MFD avionics components (016.2).
/// Used by structural tests — no WinUI host required.
/// </summary>
public static class AvionicsComponentsCatalog
{
    public static readonly string[] ControlTypeNames =
    [
        "MFDConnect.UI.Controls.Avionics.AvionicsPanelView",
        "MFDConnect.UI.Controls.Avionics.AvionicsSectionTitleView",
        "MFDConnect.UI.Controls.Avionics.AvionicsNumericValueView",
        "MFDConnect.UI.Controls.Avionics.AvionicsLabelView",
        "MFDConnect.UI.Controls.Avionics.AvionicsStateBadgeView",
        "MFDConnect.UI.Controls.Avionics.AvionicsCautionView",
        "MFDConnect.UI.Controls.Avionics.AvionicsWarningView",
        "MFDConnect.UI.Controls.Avionics.AvionicsFrameView",
        "MFDConnect.UI.Controls.Avionics.AvionicsSeparatorView",
        "MFDConnect.UI.Controls.Avionics.AvionicsHorizontalBarView",
        "MFDConnect.UI.Controls.Avionics.AvionicsVerticalBarView",
        "MFDConnect.UI.Controls.Avionics.AvionicsLinearGaugeView",
        "MFDConnect.UI.Controls.Avionics.AvionicsArcGaugeView",
        "MFDConnect.UI.Controls.Avionics.AvionicsNeedleView",
        "MFDConnect.UI.Controls.Avionics.AvionicsTickMarkView",
        "MFDConnect.UI.Controls.Avionics.AvionicsStatusIconView",
        "MFDConnect.UI.Controls.Avionics.AvionicsDotView",
        "MFDConnect.UI.Controls.Avionics.AvionicsModeTagView",
        "MFDConnect.UI.Controls.Avionics.AvionicsSecondaryInfoView",
    ];

    public static readonly string[] RelativeXamlPaths =
    [
        Path.Combine("Controls", "Avionics", "AvionicsPanelView.xaml"),
        Path.Combine("Controls", "Avionics", "AvionicsSectionTitleView.xaml"),
        Path.Combine("Controls", "Avionics", "AvionicsNumericValueView.xaml"),
        Path.Combine("Controls", "Avionics", "AvionicsLabelView.xaml"),
        Path.Combine("Controls", "Avionics", "AvionicsStateBadgeView.xaml"),
        Path.Combine("Controls", "Avionics", "AvionicsCautionView.xaml"),
        Path.Combine("Controls", "Avionics", "AvionicsWarningView.xaml"),
        Path.Combine("Controls", "Avionics", "AvionicsFrameView.xaml"),
        Path.Combine("Controls", "Avionics", "AvionicsSeparatorView.xaml"),
        Path.Combine("Controls", "Avionics", "AvionicsHorizontalBarView.xaml"),
        Path.Combine("Controls", "Avionics", "AvionicsVerticalBarView.xaml"),
        Path.Combine("Controls", "Avionics", "AvionicsLinearGaugeView.xaml"),
        Path.Combine("Controls", "Avionics", "AvionicsArcGaugeView.xaml"),
        Path.Combine("Controls", "Avionics", "AvionicsNeedleView.xaml"),
        Path.Combine("Controls", "Avionics", "AvionicsTickMarkView.xaml"),
        Path.Combine("Controls", "Avionics", "AvionicsStatusIconView.xaml"),
        Path.Combine("Controls", "Avionics", "AvionicsDotView.xaml"),
        Path.Combine("Controls", "Avionics", "AvionicsModeTagView.xaml"),
        Path.Combine("Controls", "Avionics", "AvionicsSecondaryInfoView.xaml"),
        Path.Combine("Themes", "Tokens", "MfdAvionicsTokens.xaml"),
        Path.Combine("Themes", "MfdAvionicsTheme.xaml"),
    ];

    public const int ComponentCount = 19;
}
