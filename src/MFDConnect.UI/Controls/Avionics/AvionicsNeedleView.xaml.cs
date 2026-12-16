using MFDConnect.UI.Themes;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Shapes;

namespace MFDConnect.UI.Controls.Avionics;

/// <summary>Simple needle indicator (angle degrees). Presentation only.</summary>
public sealed partial class AvionicsNeedleView : UserControl
{
    public static readonly DependencyProperty AngleDegreesProperty =
        DependencyProperty.Register(
            nameof(AngleDegrees),
            typeof(double),
            typeof(AvionicsNeedleView),
            new PropertyMetadata(-90d, OnChanged));

    public static readonly DependencyProperty VisualStateProperty =
        DependencyProperty.Register(
            nameof(VisualState),
            typeof(AvionicsVisualState),
            typeof(AvionicsNeedleView),
            new PropertyMetadata(AvionicsVisualState.Normal, OnChanged));

    public AvionicsNeedleView()
    {
        InitializeComponent();
        Loaded += (_, _) => Refresh();
    }

    public double AngleDegrees
    {
        get => (double)GetValue(AngleDegreesProperty);
        set => SetValue(AngleDegreesProperty, value);
    }

    public AvionicsVisualState VisualState
    {
        get => (AvionicsVisualState)GetValue(VisualStateProperty);
        set => SetValue(VisualStateProperty, value);
    }

    private static void OnChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is AvionicsNeedleView view)
        {
            view.Refresh();
        }
    }

    private void OnSizeChanged(object sender, SizeChangedEventArgs e) => Refresh();

    private void Refresh()
    {
        if (NeedleCanvas is null || NeedleCanvas.ActualWidth <= 0 || NeedleCanvas.ActualHeight <= 0)
        {
            return;
        }

        NeedleCanvas.Children.Clear();
        var cx = NeedleCanvas.ActualWidth / 2;
        var cy = NeedleCanvas.ActualHeight / 2;
        var length = Math.Min(cx, cy) - 4;
        var rad = AngleDegrees * Math.PI / 180d;
        var x2 = cx + (Math.Cos(rad) * length);
        var y2 = cy + (Math.Sin(rad) * length);

        var brush = ThemeBrushResolver.TryGetBrush(this, AvionicsStateSemantics.ToAccentBrushKey(VisualState));
        NeedleCanvas.Children.Add(new Line
        {
            X1 = cx,
            Y1 = cy,
            X2 = x2,
            Y2 = y2,
            Stroke = brush,
            StrokeThickness = 2,
            StrokeEndLineCap = PenLineCap.Round,
        });
        var hub = new Ellipse
        {
            Width = 6,
            Height = 6,
            Fill = brush,
        };
        Canvas.SetLeft(hub, cx - 3);
        Canvas.SetTop(hub, cy - 3);
        NeedleCanvas.Children.Add(hub);

        Opacity = AvionicsStateSemantics.ToOpacity(VisualState);
    }
}
