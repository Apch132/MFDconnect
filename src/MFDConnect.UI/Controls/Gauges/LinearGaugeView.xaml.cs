using MFDConnect.UI.Themes;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace MFDConnect.UI.Controls.Gauges;

/// <summary>
/// Linear gauge with optional caution/warning thresholds and tick graduation.
/// Distinct from ProgressBarView — zones + label/value/unit. Presentation only.
/// </summary>
public sealed partial class LinearGaugeView : UserControl
{
    public static readonly DependencyProperty ValueProperty =
        DependencyProperty.Register(
            nameof(Value),
            typeof(double),
            typeof(LinearGaugeView),
            new PropertyMetadata(0d, OnPresentationChanged));

    public static readonly DependencyProperty MinimumProperty =
        DependencyProperty.Register(
            nameof(Minimum),
            typeof(double),
            typeof(LinearGaugeView),
            new PropertyMetadata(0d, OnPresentationChanged));

    public static readonly DependencyProperty MaximumProperty =
        DependencyProperty.Register(
            nameof(Maximum),
            typeof(double),
            typeof(LinearGaugeView),
            new PropertyMetadata(100d, OnPresentationChanged));

    public static readonly DependencyProperty CautionThresholdProperty =
        DependencyProperty.Register(
            nameof(CautionThreshold),
            typeof(double),
            typeof(LinearGaugeView),
            new PropertyMetadata(double.NaN, OnPresentationChanged));

    public static readonly DependencyProperty WarningThresholdProperty =
        DependencyProperty.Register(
            nameof(WarningThreshold),
            typeof(double),
            typeof(LinearGaugeView),
            new PropertyMetadata(double.NaN, OnPresentationChanged));

    public static readonly DependencyProperty LabelProperty =
        DependencyProperty.Register(
            nameof(Label),
            typeof(string),
            typeof(LinearGaugeView),
            new PropertyMetadata(string.Empty, OnPresentationChanged));

    public static readonly DependencyProperty UnitProperty =
        DependencyProperty.Register(
            nameof(Unit),
            typeof(string),
            typeof(LinearGaugeView),
            new PropertyMetadata(string.Empty, OnPresentationChanged));

    public static readonly DependencyProperty IsAvailableProperty =
        DependencyProperty.Register(
            nameof(IsAvailable),
            typeof(bool),
            typeof(LinearGaugeView),
            new PropertyMetadata(true, OnPresentationChanged));

    public static readonly DependencyProperty ShowLabelProperty =
        DependencyProperty.Register(
            nameof(ShowLabel),
            typeof(bool),
            typeof(LinearGaugeView),
            new PropertyMetadata(true, OnPresentationChanged));

    public static readonly DependencyProperty ShowValueProperty =
        DependencyProperty.Register(
            nameof(ShowValue),
            typeof(bool),
            typeof(LinearGaugeView),
            new PropertyMetadata(true, OnPresentationChanged));

    public static readonly DependencyProperty ShowTicksProperty =
        DependencyProperty.Register(
            nameof(ShowTicks),
            typeof(bool),
            typeof(LinearGaugeView),
            new PropertyMetadata(true, OnPresentationChanged));

    public static readonly DependencyProperty TickCountProperty =
        DependencyProperty.Register(
            nameof(TickCount),
            typeof(int),
            typeof(LinearGaugeView),
            new PropertyMetadata(5, OnPresentationChanged));

    public LinearGaugeView()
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

    public bool ShowTicks
    {
        get => (bool)GetValue(ShowTicksProperty);
        set => SetValue(ShowTicksProperty, value);
    }

    public int TickCount
    {
        get => (int)GetValue(TickCountProperty);
        set => SetValue(TickCountProperty, value);
    }

    private static void OnPresentationChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is LinearGaugeView view)
        {
            view.RefreshPresentation();
        }
    }

    private void OnTrackSizeChanged(object sender, SizeChangedEventArgs e) => RefreshPresentation();

    private void RefreshPresentation()
    {
        if (Fill is null || Track is null || LabelText is null || ValueText is null || UnitText is null || Ticks is null)
        {
            return;
        }

        LabelText.Text = Label ?? string.Empty;
        LabelText.Visibility = ShowLabel && !string.IsNullOrWhiteSpace(Label)
            ? Visibility.Visible
            : Visibility.Collapsed;

        ValueText.Text = GaugeSemantics.FormatValue(Value, IsAvailable);
        ValueText.Visibility = ShowValue ? Visibility.Visible : Visibility.Collapsed;

        UnitText.Text = Unit ?? string.Empty;
        UnitText.Visibility = ShowValue && !string.IsNullOrWhiteSpace(Unit) && IsAvailable
            ? Visibility.Visible
            : Visibility.Collapsed;

        var ratio = IsAvailable
            ? GaugeSemantics.Normalize(Value, Minimum, Maximum)
            : 0d;
        Fill.Width = Math.Max(0, Track.ActualWidth * ratio);

        var brushKey = GaugeSemantics.ToBrushKey(Value, CautionThreshold, WarningThreshold, IsAvailable);
        var brush = ThemeBrushResolver.TryGetBrush(this, brushKey);
        if (brush is not null)
        {
            Fill.Background = brush;
            ValueText.Foreground = brush;
        }

        Ticks.Visibility = ShowTicks ? Visibility.Visible : Visibility.Collapsed;
        Ticks.TickCount = TickCount;
        Ticks.IsAvailable = IsAvailable;
    }
}
