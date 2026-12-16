using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using MFDConnect.Shared;
using MFDConnect.Shared.Models.Configuration;
using MFDConnect.Shared.Models.Display;
using MFDConnect.Shared.Models.Session;

namespace MFDConnect.UI.Views.Runtime;

/// <summary>
/// Production MFD runtime host (016.1 final shell):
/// PhysicalD1 — Stretch root, calibrated viewport (OffsetY=256), optional test pattern.
/// DesktopFallback — centered 1:1 square scaled to the window, no D1 offset.
/// Functional workspace — <see cref="SetFunctionalWorkspace"/> content slot.
/// No developer chrome on the MFD surface.
/// </summary>
public sealed partial class MfdRuntimeHostView : UserControl
{
    private static Func<string?, UIElement?>? _workspaceFactory;

    private WindowPlacementProposal? _placement;
    private D1CalibrationConfiguration _calibration = D1CalibrationConfiguration.Nominal;
    private bool _showMire;
    private MfdDisplayMode _displayMode = MfdDisplayMode.PhysicalD1;
    private bool _workspaceAttached;
    private string? _configurationInstanceId;

    public MfdRuntimeHostView()
    {
        InitializeComponent();
        Loaded += OnLoaded;
        SizeChanged += (_, _) => ApplyLayout();
        ActualThemeChanged += (_, _) => ApplyLayout();
    }

    /// <summary>
    /// Composition hook used by the Launcher after DI build.
    /// Factory receives the configuration instance id for OSB endpoint registration (009.1).
    /// Does not change window placement / session architecture — only fills the content slot.
    /// </summary>
    public static void ConfigureWorkspaceFactory(Func<string?, UIElement?>? factory) =>
        _workspaceFactory = factory;

    /// <summary>Configuration instance id used to bind OSB navigation to this window.</summary>
    public string? ConfigurationInstanceId
    {
        get => _configurationInstanceId;
        set => _configurationInstanceId = value;
    }

    public static readonly DependencyProperty InstanceTitleProperty =
        DependencyProperty.Register(
            nameof(InstanceTitle),
            typeof(string),
            typeof(MfdRuntimeHostView),
            new PropertyMetadata("MFD"));

    public static readonly DependencyProperty GeometryReadoutProperty =
        DependencyProperty.Register(
            nameof(GeometryReadout),
            typeof(string),
            typeof(MfdRuntimeHostView),
            new PropertyMetadata(string.Empty));

    public static readonly DependencyProperty RuntimeStatusProperty =
        DependencyProperty.Register(
            nameof(RuntimeStatus),
            typeof(string),
            typeof(MfdRuntimeHostView),
            new PropertyMetadata(string.Empty));

    /// <summary>Retained for Launcher/session identity — not rendered on the MFD (016.1).</summary>
    public string InstanceTitle
    {
        get => (string)GetValue(InstanceTitleProperty);
        set => SetValue(InstanceTitleProperty, value);
    }

    /// <summary>Calibration readout for diagnostics/tests — not rendered on the MFD (016.1).</summary>
    public string GeometryReadout
    {
        get => (string)GetValue(GeometryReadoutProperty);
        set => SetValue(GeometryReadoutProperty, value);
    }

    /// <summary>Runtime status retained for Launcher/tests — not rendered on the MFD (016.1).</summary>
    public string RuntimeStatus
    {
        get => (string)GetValue(RuntimeStatusProperty);
        set => SetValue(RuntimeStatusProperty, value);
    }

    public MfdDisplayMode DisplayMode
    {
        get => _displayMode;
        set
        {
            _displayMode = value;
            ApplyLayout();
        }
    }

    public bool ShowMire
    {
        get => _showMire;
        set
        {
            _showMire = value;
            MireLayer.Visibility = value ? Visibility.Visible : Visibility.Collapsed;
            ApplyLayout();
        }
    }

    /// <summary>Places the operational workspace into the calibrated viewport.</summary>
    public void SetFunctionalWorkspace(UIElement workspace)
    {
        ArgumentNullException.ThrowIfNull(workspace);
        WorkspaceHost.Content = workspace;
        _workspaceAttached = true;
    }

    public void ApplyPlacement(WindowPlacementProposal placement, D1CalibrationConfiguration calibration)
    {
        ArgumentNullException.ThrowIfNull(placement);
        ArgumentNullException.ThrowIfNull(calibration);
        _placement = placement;
        _calibration = calibration;
        _displayMode = placement.DisplayMode;
        ApplyLayout();
    }

    public void ApplyCalibration(D1CalibrationConfiguration calibration, bool showMire)
    {
        ArgumentNullException.ThrowIfNull(calibration);
        _calibration = calibration;
        if (_placement is not null)
        {
            _placement = _placement.WithCalibration(calibration);
        }

        ShowMire = showMire;
        ApplyLayout();
    }

    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        TryAttachWorkspaceFromFactory();
        ApplyLayout();
    }

    private void TryAttachWorkspaceFromFactory()
    {
        if (_workspaceAttached || _workspaceFactory is null)
        {
            return;
        }

        var workspace = _workspaceFactory(_configurationInstanceId);
        if (workspace is not null)
        {
            SetFunctionalWorkspace(workspace);
        }
    }

    private void ApplyLayout()
    {
        if (_displayMode == MfdDisplayMode.DesktopFallback)
        {
            ApplyDesktopFallbackLayout();
            return;
        }

        ApplyPhysicalD1Layout();
    }

    private void ApplyPhysicalD1Layout()
    {
        RootGrid.Background = new Microsoft.UI.Xaml.Media.SolidColorBrush(Microsoft.UI.Colors.Black);
        VisibleViewport.Background = new Microsoft.UI.Xaml.Media.SolidColorBrush(Microsoft.UI.Colors.Black);
        VisibleViewport.HorizontalAlignment = HorizontalAlignment.Left;
        VisibleViewport.VerticalAlignment = VerticalAlignment.Top;

        var scale = XamlRoot?.RasterizationScale ?? 1.0;
        if (scale <= 0)
        {
            scale = 1.0;
        }

        var cal = _calibration;
        var inset = cal.SafeInset ?? D1Geometry.SafeInsetX;

        var left = D1DipConverter.PhysicalToDip(cal.OffsetX, scale);
        var top = D1DipConverter.PhysicalToDip(cal.OffsetY, scale);
        var width = D1DipConverter.PhysicalToDip(cal.Width, scale);
        var height = D1DipConverter.PhysicalToDip(cal.Height, scale);
        // 016.3A — full-bleed: no safe-inset padding on the useful zone.
        var insetDip = 0d;

        VisibleViewport.Margin = new Thickness(left, top, 0, 0);
        VisibleViewport.Width = width;
        VisibleViewport.Height = height;
        VisibleViewport.ClearValue(FrameworkElement.MaxWidthProperty);
        VisibleViewport.ClearValue(FrameworkElement.MaxHeightProperty);
        // 016.3A — no outer padding around the 768×768 useful zone (full-bleed symbology).
        SafeInsetBorder.Padding = new Thickness(0);

        var windowW = _placement?.WindowWidth ?? D1Geometry.PhysicalWidth;
        var windowH = _placement?.WindowHeight ?? D1Geometry.PhysicalHeight;

        GeometryReadout =
            $"PhysicalD1 · Window {windowW}×{windowH} px · viewport x={cal.OffsetX} y={cal.OffsetY} {cal.Width}×{cal.Height} · "
            + $"safe inset {inset} · scale {scale:0.###} · Actual {ActualWidth:0.#}×{ActualHeight:0.#} DIP · {cal.State}";

        if (!_showMire)
        {
            return;
        }

        LayoutMire(left, top, width, height, insetDip, windowW, windowH, scale, cal);
    }

    private void ApplyDesktopFallbackLayout()
    {
        RootGrid.Background = new Microsoft.UI.Xaml.Media.SolidColorBrush(Microsoft.UI.Colors.Black);
        VisibleViewport.Background = new Microsoft.UI.Xaml.Media.SolidColorBrush(Microsoft.UI.Colors.Black);
        VisibleViewport.HorizontalAlignment = HorizontalAlignment.Center;
        VisibleViewport.VerticalAlignment = VerticalAlignment.Center;
        VisibleViewport.Margin = new Thickness(0);

        var hostW = ActualWidth;
        var hostH = ActualHeight;
        if (hostW <= 0 || hostH <= 0)
        {
            hostW = _placement?.WindowWidth ?? WindowPlacementProposal.DesktopDefaultClientSize;
            hostH = _placement?.WindowHeight ?? WindowPlacementProposal.DesktopDefaultClientSize;
        }

        var side = Math.Max(1, Math.Min(hostW, hostH));
        VisibleViewport.Width = side;
        VisibleViewport.Height = side;
        VisibleViewport.MaxWidth = side;
        VisibleViewport.MaxHeight = side;
        SafeInsetBorder.Padding = new Thickness(0);

        GeometryReadout =
            $"DesktopFallback · client {hostW:0.#}×{hostH:0.#} · square {side:0.#}×{side:0.#} · centered · no OffsetY · Actual {ActualWidth:0.#}×{ActualHeight:0.#} DIP";

        if (!_showMire)
        {
            return;
        }

        var left = (hostW - side) / 2;
        var top = (hostH - side) / 2;
        LayoutMire(left, top, side, side, 0, (int)hostW, (int)hostH, 1.0, _calibration with { OffsetX = 0, OffsetY = 0, Width = (int)side, Height = (int)side });
        MireLabel.Text = $"desktop square {side:0.#}×{side:0.#} · centered · no D1 offset";
    }

    private void LayoutMire(
        double left,
        double top,
        double width,
        double height,
        double insetDip,
        int windowW,
        int windowH,
        double scale,
        D1CalibrationConfiguration cal)
    {
        var physicalW = D1DipConverter.PhysicalToDip(windowW, scale);
        var physicalH = D1DipConverter.PhysicalToDip(windowH, scale);
        var hiddenH = D1DipConverter.PhysicalToDip(Math.Max(0, cal.OffsetY), scale);

        Canvas.SetLeft(MirePhysical, 0);
        Canvas.SetTop(MirePhysical, 0);
        MirePhysical.Width = physicalW;
        MirePhysical.Height = physicalH;

        Canvas.SetLeft(MireHidden, 0);
        Canvas.SetTop(MireHidden, 0);
        MireHidden.Width = physicalW;
        MireHidden.Height = hiddenH;

        Canvas.SetLeft(MireViewport, left);
        Canvas.SetTop(MireViewport, top);
        MireViewport.Width = width;
        MireViewport.Height = height;

        Canvas.SetLeft(MireSafe, left + insetDip);
        Canvas.SetTop(MireSafe, top);
        MireSafe.Width = Math.Max(0, width - (2 * insetDip));
        MireSafe.Height = height;

        MireLabel.Text =
            $"physical {windowW}×{windowH} · hidden y=0..{cal.OffsetY} · viewport ({cal.OffsetX},{cal.OffsetY}) {cal.Width}×{cal.Height}";
    }
}
