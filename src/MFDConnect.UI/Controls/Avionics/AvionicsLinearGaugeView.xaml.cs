using MFDConnect.UI.Themes;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace MFDConnect.UI.Controls.Avionics;

/// <summary>Linear gauge: label, value, unit, bar, ticks. Presentation only.</summary>
public sealed partial class AvionicsLinearGaugeView : UserControl
{
    public static readonly DependencyProperty ValueProperty =
        DependencyProperty.Register(nameof(Value), typeof(double), typeof(AvionicsLinearGaugeView),
            new PropertyMetadata(0d, OnChanged));

    public static readonly DependencyProperty MinimumProperty =
        DependencyProperty.Register(nameof(Minimum), typeof(double), typeof(AvionicsLinearGaugeView),
            new PropertyMetadata(0d, OnChanged));

    public static readonly DependencyProperty MaximumProperty =
        DependencyProperty.Register(nameof(Maximum), typeof(double), typeof(AvionicsLinearGaugeView),
            new PropertyMetadata(100d, OnChanged));

    public static readonly DependencyProperty LabelProperty =
        DependencyProperty.Register(nameof(Label), typeof(string), typeof(AvionicsLinearGaugeView),
            new PropertyMetadata(string.Empty, OnChanged));

    public static readonly DependencyProperty UnitProperty =
        DependencyProperty.Register(nameof(Unit), typeof(string), typeof(AvionicsLinearGaugeView),
            new PropertyMetadata(string.Empty, OnChanged));

    public static readonly DependencyProperty TextProperty =
        DependencyProperty.Register(nameof(Text), typeof(string), typeof(AvionicsLinearGaugeView),
            new PropertyMetadata(string.Empty, OnChanged));

    public static readonly DependencyProperty VisualStateProperty =
        DependencyProperty.Register(nameof(VisualState), typeof(AvionicsVisualState), typeof(AvionicsLinearGaugeView),
            new PropertyMetadata(AvionicsVisualState.Normal, OnChanged));

    public static readonly DependencyProperty TickCountProperty =
        DependencyProperty.Register(nameof(TickCount), typeof(int), typeof(AvionicsLinearGaugeView),
            new PropertyMetadata(5, OnChanged));

    public AvionicsLinearGaugeView()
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

    public string Unit
    {
        get => (string)GetValue(UnitProperty);
        set => SetValue(UnitProperty, value);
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

    public int TickCount
    {
        get => (int)GetValue(TickCountProperty);
        set => SetValue(TickCountProperty, value);
    }

    private static void OnChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is AvionicsLinearGaugeView view)
        {
            view.Refresh();
        }
    }

    private void Refresh()
    {
        if (LabelDisplay is null || ValueDisplay is null || UnitDisplay is null || Bar is null || Ticks is null)
        {
            return;
        }

        LabelDisplay.Text = Label ?? string.Empty;
        UnitDisplay.Text = Unit ?? string.Empty;
        ValueDisplay.Text = string.IsNullOrWhiteSpace(Text)
            ? (double.IsNaN(Value) ? "—" : Value.ToString("0.##"))
            : Text;

        var span = Maximum - Minimum;
        var ratio = span <= 0 || double.IsNaN(Value) ? 0d : Math.Clamp((Value - Minimum) / span, 0d, 1d);
        Bar.Value = ratio;
        Bar.VisualState = VisualState;
        Ticks.TickCount = Math.Max(2, TickCount);
        Ticks.Progress = ratio;

        var brush = ThemeBrushResolver.TryGetBrush(this, AvionicsStateSemantics.ToAccentBrushKey(VisualState));
        if (brush is not null)
        {
            ValueDisplay.Foreground = brush;
        }

        Opacity = AvionicsStateSemantics.ToOpacity(VisualState);
    }
}
