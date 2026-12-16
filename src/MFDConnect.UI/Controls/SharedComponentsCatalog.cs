namespace MFDConnect.UI.Controls;

/// <summary>
/// Catalogue of Shared Components (008.1–008.5).
/// Used by structural tests — no WinUI host required.
/// </summary>
public static class SharedComponentsCatalog
{
    public static readonly string[] LayoutControlTypeNames =
    [
        "MFDConnect.UI.Controls.Layout.PageLayoutView",
        "MFDConnect.UI.Controls.Layout.HeaderBarView",
        "MFDConnect.UI.Controls.Layout.SectionContainerView",
        "MFDConnect.UI.Controls.Layout.ContentPanelView",
        "MFDConnect.UI.Controls.Layout.MfdContentFrameView",
        "MFDConnect.UI.Controls.Layout.GridBandView",
    ];

    public static readonly string[] ContainerControlTypeNames =
    [
        "MFDConnect.UI.Controls.Containers.BorderedPanelView",
        "MFDConnect.UI.Controls.Containers.PanelCardView",
        "MFDConnect.UI.Controls.Containers.GroupBoxView",
        "MFDConnect.UI.Controls.Containers.ScrollRegionView",
    ];

    public static readonly string[] StatusControlTypeNames =
    [
        "MFDConnect.UI.Controls.Status.StatusBadgeView",
        "MFDConnect.UI.Controls.Status.ConnectionIndicatorView",
        "MFDConnect.UI.Controls.Status.StateIndicatorView",
        "MFDConnect.UI.Controls.Status.SeverityIndicatorView",
    ];

    public static readonly string[] ValueControlTypeNames =
    [
        "MFDConnect.UI.Controls.Values.ValueDisplayView",
        "MFDConnect.UI.Controls.Values.ValueWithUnitView",
        "MFDConnect.UI.Controls.Values.LabeledValueView",
        "MFDConnect.UI.Controls.Values.DigitalReadoutView",
    ];

    public static readonly string[] IndicatorControlTypeNames =
    [
        "MFDConnect.UI.Controls.Indicators.ProgressBarView",
        "MFDConnect.UI.Controls.Indicators.ProgressBarVerticalView",
        "MFDConnect.UI.Controls.Indicators.LevelIndicatorView",
        "MFDConnect.UI.Controls.Indicators.TrendIndicatorView",
        "MFDConnect.UI.Controls.Indicators.FlagIndicatorView",
        "MFDConnect.UI.Controls.Indicators.ModeIndicatorView",
        "MFDConnect.UI.Controls.Indicators.AnnunciatorView",
        "MFDConnect.UI.Controls.Indicators.BooleanFlagView",
    ];

    public static readonly string[] GaugeControlTypeNames =
    [
        "MFDConnect.UI.Controls.Gauges.LinearGaugeView",
        "MFDConnect.UI.Controls.Gauges.ArcGaugeView",
        "MFDConnect.UI.Controls.Gauges.CircularGaugeView",
        "MFDConnect.UI.Controls.Gauges.TickScaleView",
    ];

    public static readonly string[] CommonControlTypeNames =
    [
        "MFDConnect.UI.Controls.Common.NumericEditorView",
        "MFDConnect.UI.Controls.Common.StepperControlView",
        "MFDConnect.UI.Controls.Common.SelectableListView",
        "MFDConnect.UI.Controls.Common.MenuListView",
        "MFDConnect.UI.Controls.Common.ListItemView",
        "MFDConnect.UI.Controls.Common.ConfirmationDialogView",
        "MFDConnect.UI.Controls.Common.ActionPromptView",
    ];

    public static readonly string[] NavigationControlTypeNames =
    [
        "MFDConnect.UI.Controls.Navigation.NavigationBarView",
        "MFDConnect.UI.Controls.Navigation.BreadcrumbView",
        "MFDConnect.UI.Controls.Navigation.TabStripView",
        "MFDConnect.UI.Controls.Navigation.PageTitleView",
        "MFDConnect.UI.Controls.Navigation.SectionHeaderView",
    ];

    public static readonly string[] OverlayControlTypeNames =
    [
        "MFDConnect.UI.Controls.Overlays.ModalOverlayHost",
        "MFDConnect.UI.Controls.Overlays.LoadingOverlayView",
        "MFDConnect.UI.Controls.Overlays.BusyIndicatorView",
        "MFDConnect.UI.Controls.Overlays.BlockingMessageView",
    ];

    public static readonly string[] DiagnosticControlTypeNames =
    [
        "MFDConnect.UI.Controls.Diagnostics.DiagnosticBannerView",
        "MFDConnect.UI.Controls.Diagnostics.DiagnosticCardView",
        "MFDConnect.UI.Controls.Diagnostics.EmptyStateView",
        "MFDConnect.UI.Controls.Diagnostics.ErrorStateView",
        "MFDConnect.UI.Controls.Diagnostics.OfflineStateView",
    ];

    public static readonly string[] RelativeXamlPaths =
    [
        Path.Combine("Controls", "Layout", "PageLayoutView.xaml"),
        Path.Combine("Controls", "Layout", "HeaderBarView.xaml"),
        Path.Combine("Controls", "Layout", "SectionContainerView.xaml"),
        Path.Combine("Controls", "Layout", "ContentPanelView.xaml"),
        Path.Combine("Controls", "Layout", "MfdContentFrameView.xaml"),
        Path.Combine("Controls", "Layout", "GridBandView.xaml"),
        Path.Combine("Controls", "Containers", "BorderedPanelView.xaml"),
        Path.Combine("Controls", "Containers", "PanelCardView.xaml"),
        Path.Combine("Controls", "Containers", "GroupBoxView.xaml"),
        Path.Combine("Controls", "Containers", "ScrollRegionView.xaml"),
        Path.Combine("Controls", "Status", "StatusBadgeView.xaml"),
        Path.Combine("Controls", "Status", "ConnectionIndicatorView.xaml"),
        Path.Combine("Controls", "Status", "StateIndicatorView.xaml"),
        Path.Combine("Controls", "Status", "SeverityIndicatorView.xaml"),
        Path.Combine("Controls", "Values", "ValueDisplayView.xaml"),
        Path.Combine("Controls", "Values", "ValueWithUnitView.xaml"),
        Path.Combine("Controls", "Values", "LabeledValueView.xaml"),
        Path.Combine("Controls", "Values", "DigitalReadoutView.xaml"),
        Path.Combine("Controls", "Indicators", "ProgressBarView.xaml"),
        Path.Combine("Controls", "Indicators", "ProgressBarVerticalView.xaml"),
        Path.Combine("Controls", "Indicators", "LevelIndicatorView.xaml"),
        Path.Combine("Controls", "Indicators", "TrendIndicatorView.xaml"),
        Path.Combine("Controls", "Indicators", "FlagIndicatorView.xaml"),
        Path.Combine("Controls", "Indicators", "ModeIndicatorView.xaml"),
        Path.Combine("Controls", "Indicators", "AnnunciatorView.xaml"),
        Path.Combine("Controls", "Indicators", "BooleanFlagView.xaml"),
        Path.Combine("Controls", "Gauges", "LinearGaugeView.xaml"),
        Path.Combine("Controls", "Gauges", "ArcGaugeView.xaml"),
        Path.Combine("Controls", "Gauges", "CircularGaugeView.xaml"),
        Path.Combine("Controls", "Gauges", "TickScaleView.xaml"),
        Path.Combine("Controls", "Common", "NumericEditorView.xaml"),
        Path.Combine("Controls", "Common", "StepperControlView.xaml"),
        Path.Combine("Controls", "Common", "SelectableListView.xaml"),
        Path.Combine("Controls", "Common", "MenuListView.xaml"),
        Path.Combine("Controls", "Common", "ListItemView.xaml"),
        Path.Combine("Controls", "Common", "ConfirmationDialogView.xaml"),
        Path.Combine("Controls", "Common", "ActionPromptView.xaml"),
        Path.Combine("Controls", "Navigation", "NavigationBarView.xaml"),
        Path.Combine("Controls", "Navigation", "BreadcrumbView.xaml"),
        Path.Combine("Controls", "Navigation", "TabStripView.xaml"),
        Path.Combine("Controls", "Navigation", "PageTitleView.xaml"),
        Path.Combine("Controls", "Navigation", "SectionHeaderView.xaml"),
        Path.Combine("Controls", "Overlays", "ModalOverlayHost.xaml"),
        Path.Combine("Controls", "Overlays", "LoadingOverlayView.xaml"),
        Path.Combine("Controls", "Overlays", "BusyIndicatorView.xaml"),
        Path.Combine("Controls", "Overlays", "BlockingMessageView.xaml"),
        Path.Combine("Controls", "Diagnostics", "DiagnosticBannerView.xaml"),
        Path.Combine("Controls", "Diagnostics", "DiagnosticCardView.xaml"),
        Path.Combine("Controls", "Diagnostics", "EmptyStateView.xaml"),
        Path.Combine("Controls", "Diagnostics", "ErrorStateView.xaml"),
        Path.Combine("Controls", "Diagnostics", "OfflineStateView.xaml"),
        Path.Combine("Themes", "DarkTacticalTheme.xaml"),
        Path.Combine("Themes", "Tokens", "DarkTacticalTokens.xaml"),
    ];

    /// <summary>Namespaces forbidden inside Controls/ source (008 invariants).</summary>
    public static readonly string[] ForbiddenControlNamespaces =
    [
        "MFDConnect.Core",
        "MFDConnect.SimConnect",
        "MFDConnect.Hardware",
        "MFDConnect.Integrations",
        "MFDConnect.Persistence",
        "MFDConnect.Configuration",
        "MFDConnect.Launcher",
        "Microsoft.FlightSimulator",
    ];
}
