using MFDConnect.UI.Themes;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Shapes;
using Windows.Foundation;

namespace MFDConnect.UI.Controls.Gauges;

/// <summary>
/// Arc / tape-style gauge with configurable zones. Presentation only.
/// </summary>
public sealed partial class ArcGaugeView : UserControl
{
    public const double DefaultStartDegrees = 200d;
    public const double DefaultSweepDegrees = 140d;

    public static readonly DependencyProperty ValueProperty =
        DependencyProperty.Register(
            nameof(Value),
            typeof(double),
            typeof(ArcGaugeView),
            new PropertyMetadata(0d, OnPresentationChanged));

    public static readonly DependencyProperty MinimumProperty =
        DependencyProperty.Register(
            nameof(Minimum),
            typeof(double),
            typeof(ArcGaugeView),
            new PropertyMetadata(0d, OnPresentationChanged));

    public static readonly DependencyProperty MaximumProperty =
        DependencyProperty.Register(
            nameof(Maximum),
            typeof(double),
            typeof(ArcGaugeView),
            new PropertyMetadata(100d, OnPresentationChanged));

    public static readonly DependencyProperty CautionThresholdProperty =
        DependencyProperty.Register(
            nameof(CautionThreshold),
            typeof(double),
            typeof(ArcGaugeView),
            new PropertyMetadata(double.NaN, OnPresentationChanged));

    public static readonly DependencyProperty WarningThresholdProperty =
        DependencyProperty.Register(
            nameof(WarningThreshold),
            typeof(double),
            typeof(ArcGaugeView),
            new PropertyMetadata(double.NaN, OnPresentationChanged));

    public static readonly DependencyProperty LabelProperty =
        DependencyProperty.Register(
            nameof(Label),
            typeof(string),
            typeof(ArcGaugeView),
            new PropertyMetadata(string.Empty, OnPresentationChanged));

    public static readonly DependencyProperty UnitProperty =
        DependencyProperty.Register(
            nameof(Unit),
            typeof(string),
            typeof(ArcGaugeView),
            new PropertyMetadata(string.Empty, OnPresentationChanged));

    public static readonly DependencyProperty IsAvailableProperty =
        DependencyProperty.Register(
            nameof(IsAvailable),
            typeof(bool),
            typeof(ArcGaugeView),
            new PropertyMetadata(true, OnPresentationChanged));

    public static readonly DependencyProperty ShowLabelProperty =
        DependencyProperty.Register(
            nameof(ShowLabel),
            typeof(bool),
            typeof(ArcGaugeView),
            new PropertyMetadata(true, OnPresentationChanged));

    public static readonly DependencyProperty ShowValueProperty =
        DependencyProperty.Register(
            nameof(ShowValue),
            typeof(bool),
            typeof(ArcGaugeView),
            new PropertyMetadata(true, OnPresentationChanged));

    public static readonly DependencyProperty TickCountProperty =
        DependencyProperty.Register(
            nameof(TickCount),
            typeof(int),
            typeof(ArcGaugeView),
            new PropertyMetadata(5, OnPresentationChanged));

    public ArcGaugeView()
    {
        InitializeComponent();
        Loaded += (_, _) => RefreshPresentation();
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

    public double CautionThreshold
    {
        get => (double)GetValue(CautionThresholdProperty);
        set => SetValue(CautionThresholdProperty, value);
    }

    public double WarningThreshold
    {
        get => (double)GetValue(WarningThresholdProperty);
        set => SetValue(WarningThresholdProperty, value);
    }

    public string Label
    {
        get => (string)GetValue(LabelProperty);
        set => SetValue(LabelProperty, value);
    }

    public string Unit
    {
        get => (string)GetValue(UnitProperty);
        set => SetValue(UnitProperty, value);
    }

    public bool IsAvailable
    {
        get => (bool)GetValue(IsAvailableProperty);
        set => SetValue(IsAvailableProperty, value);
    }

    public bool ShowLabel
    {
        get => (bool)GetValue(ShowLabelProperty);
        set => SetValue(ShowLabelProperty, value);
    }

    public bool ShowValue
    {
        get => (bool)GetValue(ShowValueProperty);
        set => SetValue(ShowValueProperty, value);
    }

    public int TickCount
    {
        get => (int)GetValue(TickCountProperty);
        set => SetValue(TickCountProperty, value);
    }

    private static void OnPresentationChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is ArcGaugeView view)
        {
            view.RefreshPresentation();
        }
    }

    private void OnCanvasSizeChanged(object sender, SizeChangedEventArgs e) => RefreshPresentation();

    private void RefreshPresentation()
    {
        if (GaugeCanvas is null || ValueText is null || LabelText is null)
        {
            return;
        }

        var display = GaugeSemantics.FormatValue(Value, IsAvailable);
        if (IsAvailable && !string.IsNullOrWhiteSpace(Unit))
        {
            display = $"{display} {Unit.Trim()}";
        }

        ValueText.Text = display;
        ValueText.Visibility = ShowValue ? Visibility.Visible : Visibility.Collapsed;
        LabelText.Text = Label ?? string.Empty;
        LabelText.Visibility = ShowLabel && !string.IsNullOrWhiteSpace(Label)
            ? Visibility.Visible
            : Visibility.Collapsed;

        GaugeCanvas.Children.Clear();
        var width = GaugeCanvas.ActualWidth;
        var height = GaugeCanvas.ActualHeight;
        if (width <= 0 || height <= 0)
        {
            return;
        }

        var center = new Point(width / 2d, height * 0.78);
        var radius = Math.Min(width, height) * 0.42;
        var trackBrush = ThemeBrushResolver.GetBrush(this, ThemeTokenKeys.PhosphorDimBrush, ThemeTokenKeys.DisabledBrush);
        var fillKey = GaugeSemantics.ToBrushKey(Value, CautionThreshold, WarningThreshold, IsAvailable);
        var fillBrush = ThemeBrushResolver.GetBrush(this, fillKey, ThemeTokenKeys.OkBrush, ThemeTokenKeys.PhosphorBrush);

        GaugeCanvas.Children.Add(new Microsoft.UI.Xaml.Shapes.Path
        {
            Stroke = trackBrush,
            StrokeThickness = 6,
            StrokeStartLineCap = PenLineCap.Round,
            StrokeEndLineCap = PenLineCap.Round,
            Data = GaugeArcGeometry.CreateArc(center, radius, DefaultStartDegrees, DefaultSweepDegrees),
        });

        var ratio = IsAvailable ? GaugeSemantics.Normalize(Value, Minimum, Maximum) : 0d;
        var sweep = GaugeSemantics.SweepDegrees(ratio, DefaultSweepDegrees);
        if (sweep > 0.5)
        {
            GaugeCanvas.Children.Add(new Microsoft.UI.Xaml.Shapes.Path
            {
                Stroke = fillBrush,
                StrokeThickness = 6,
                StrokeStartLineCap = PenLineCap.Round,
                StrokeEndLineCap = PenLineCap.Round,
                Data = GaugeArcGeometry.CreateArc(center, radius, DefaultStartDegrees, sweep),
            });
        }

        ValueText.Foreground = fillBrush;

        foreach (var tickRatio in GaugeSemantics.TickRatios(TickCount))
        {
            var angle = DefaultStartDegrees + (tickRatio * DefaultSweepDegrees);
            var outer = GaugeArcGeometry.PointOnCircle(center, radius + 4, angle);
            var inner = GaugeArcGeometry.PointOnCircle(center, radius - 6, angle);
            GaugeCanvas.Children.Add(new Line
            {
                X1 = outer.X,
                Y1 = outer.Y,
                X2 = inner.X,
                Y2 = inner.Y,
                Stroke = trackBrush,
                StrokeThickness = 1,
            });
        }
    }
}
