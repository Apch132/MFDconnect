using MFDConnect.UI.Themes;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Shapes;

namespace MFDConnect.UI.Controls.Gauges;

/// <summary>
/// Linear graduation / tick strip. Presentation only — tick count injected.
/// </summary>
public sealed partial class TickScaleView : UserControl
{
    public static readonly DependencyProperty TickCountProperty =
        DependencyProperty.Register(
            nameof(TickCount),
            typeof(int),
            typeof(TickScaleView),
            new PropertyMetadata(5, OnPresentationChanged));

    public static readonly DependencyProperty IsAvailableProperty =
        DependencyProperty.Register(
            nameof(IsAvailable),
            typeof(bool),
            typeof(TickScaleView),
            new PropertyMetadata(true, OnPresentationChanged));

    public TickScaleView()
    {
        InitializeComponent();
        Loaded += (_, _) => RefreshPresentation();
    }

    public int TickCount
    {
        get => (int)GetValue(TickCountProperty);
        set => SetValue(TickCountProperty, value);
    }

    public bool IsAvailable
    {
        get => (bool)GetValue(IsAvailableProperty);
        set => SetValue(IsAvailableProperty, value);
    }

    private static void OnPresentationChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is TickScaleView view)
        {
            view.RefreshPresentation();
        }
    }

    private void OnCanvasSizeChanged(object sender, SizeChangedEventArgs e) => RefreshPresentation();

    private void RefreshPresentation()
    {
        if (TickCanvas is null)
        {
            return;
        }

        TickCanvas.Children.Clear();
        var width = TickCanvas.ActualWidth;
        var height = TickCanvas.ActualHeight;
        if (width <= 0 || height <= 0)
        {
            return;
        }

        var brushKey = IsAvailable ? ThemeTokenKeys.PhosphorDimBrush : ThemeTokenKeys.DisabledBrush;
        var brush = ThemeBrushResolver.GetBrush(this, brushKey, ThemeTokenKeys.DisabledBrush);

        foreach (var ratio in GaugeSemantics.TickRatios(TickCount))
        {
            var x = ratio * width;
            var major = ratio is 0d or 1d;
            var tickHeight = major ? height : height * 0.6;
            var y = height - tickHeight;
            TickCanvas.Children.Add(new Line
            {
                X1 = x,
                Y1 = y,
                X2 = x,
                Y2 = height,
                Stroke = brush,
                StrokeThickness = major ? 1.5 : 1,
            });
        }
    }
}
