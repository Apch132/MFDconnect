using MFDConnect.UI.Themes;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Shapes;
using Windows.Foundation;
using ShapePath = Microsoft.UI.Xaml.Shapes.Path;

namespace MFDConnect.UI.Controls.Avionics;

/// <summary>Arc gauge with needle. Presentation only.</summary>
public sealed partial class AvionicsArcGaugeView : UserControl
{
    public const double DefaultStartDegrees = 200d;
    public const double DefaultSweepDegrees = 140d;

    public static readonly DependencyProperty ValueProperty =
        DependencyProperty.Register(nameof(Value), typeof(double), typeof(AvionicsArcGaugeView),
            new PropertyMetadata(0d, OnChanged));

    public static readonly DependencyProperty MinimumProperty =
        DependencyProperty.Register(nameof(Minimum), typeof(double), typeof(AvionicsArcGaugeView),
            new PropertyMetadata(0d, OnChanged));

    public static readonly DependencyProperty MaximumProperty =
        DependencyProperty.Register(nameof(Maximum), typeof(double), typeof(AvionicsArcGaugeView),
            new PropertyMetadata(100d, OnChanged));

    public static readonly DependencyProperty LabelProperty =
        DependencyProperty.Register(nameof(Label), typeof(string), typeof(AvionicsArcGaugeView),
            new PropertyMetadata(string.Empty, OnChanged));

    public static readonly DependencyProperty TextProperty =
        DependencyProperty.Register(nameof(Text), typeof(string), typeof(AvionicsArcGaugeView),
            new PropertyMetadata(string.Empty, OnChanged));

    public static readonly DependencyProperty VisualStateProperty =
        DependencyProperty.Register(nameof(VisualState), typeof(AvionicsVisualState), typeof(AvionicsArcGaugeView),
            new PropertyMetadata(AvionicsVisualState.Normal, OnChanged));

    public AvionicsArcGaugeView()
    {
        InitializeComponent();
        Loaded += (_, _) => Refresh();
    }

    public double Value
    {
        get => (double)GetValue(ValueProperty);
        set => SetValue(ValueProperty, value);
    }

    public double Minimum
    {
        get => (double)GetValue(MinimumProperty);
        set => SetValue(MinimumProperty, value);
    }

    public double Maximum
    {
        get => (double)GetValue(MaximumProperty);
        set => SetValue(MaximumProperty, value);
    }

    public string Label
    {
        get => (string)GetValue(LabelProperty);
        set => SetValue(LabelProperty, value);
    }

    public string Text
    {
        get => (string)GetValue(TextProperty);
        set => SetValue(TextProperty, value);
    }

    public AvionicsVisualState VisualState
    {
        get => (AvionicsVisualState)GetValue(VisualStateProperty);
        set => SetValue(VisualStateProperty, value);
    }

    private static void OnChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is AvionicsArcGaugeView view)
        {
            view.Refresh();
        }
    }

    private void OnSizeChanged(object sender, SizeChangedEventArgs e) => Refresh();

    private void Refresh()
    {
        if (ArcCanvas is null || Needle is null || ValueDisplay is null || LabelDisplay is null)
        {
            return;
        }

        LabelDisplay.Text = Label ?? string.Empty;
        ValueDisplay.Text = string.IsNullOrWhiteSpace(Text)
            ? (double.IsNaN(Value) ? "—" : Value.ToString("0.##"))
            : Text;

        var span = Maximum - Minimum;
        var ratio = span <= 0 || double.IsNaN(Value) ? 0d : Math.Clamp((Value - Minimum) / span, 0d, 1d);
        Needle.AngleDegrees = DefaultStartDegrees + (DefaultSweepDegrees * ratio);
        Needle.VisualState = VisualState;

        DrawArc(ratio);
        Opacity = AvionicsStateSemantics.ToOpacity(VisualState);
    }

    private void DrawArc(double ratio)
    {
        ArcCanvas.Children.Clear();
        if (ArcCanvas.ActualWidth <= 0 || ArcCanvas.ActualHeight <= 0)
        {
            return;
        }

        var cx = ArcCanvas.ActualWidth / 2;
        var cy = ArcCanvas.ActualHeight / 2;
        var radius = Math.Min(cx, cy) - 6;
        var track = ThemeBrushResolver.TryGetBrush(this, AvionicsTokenKeys.TrackBrush);
        var accent = ThemeBrushResolver.TryGetBrush(this, AvionicsStateSemantics.ToAccentBrushKey(VisualState));

        ArcCanvas.Children.Add(CreateArcPath(cx, cy, radius, DefaultStartDegrees, DefaultSweepDegrees, track, 4));
        if (ratio > 0.001)
        {
            ArcCanvas.Children.Add(CreateArcPath(cx, cy, radius, DefaultStartDegrees, DefaultSweepDegrees * ratio, accent, 4));
        }
    }

    private static ShapePath CreateArcPath(
        double cx,
        double cy,
        double radius,
        double startDegrees,
        double sweepDegrees,
        Brush? stroke,
        double thickness)
    {
        var start = PointOnCircle(cx, cy, radius, startDegrees);
        var end = PointOnCircle(cx, cy, radius, startDegrees + sweepDegrees);
        var large = Math.Abs(sweepDegrees) > 180;

        var figure = new PathFigure { StartPoint = start, IsClosed = false };
        figure.Segments.Add(new ArcSegment
        {
            Point = end,
            Size = new Size(radius, radius),
            IsLargeArc = large,
            SweepDirection = SweepDirection.Clockwise,
        });

        var geometry = new PathGeometry();
        geometry.Figures.Add(figure);
        return new ShapePath
        {
            Data = geometry,
            Stroke = stroke,
            StrokeThickness = thickness,
            StrokeStartLineCap = PenLineCap.Round,
            StrokeEndLineCap = PenLineCap.Round,
        };
    }

    private static Point PointOnCircle(double cx, double cy, double radius, double degrees)
    {
        var rad = degrees * Math.PI / 180d;
        return new Point(cx + (Math.Cos(rad) * radius), cy + (Math.Sin(rad) * radius));
    }
}
