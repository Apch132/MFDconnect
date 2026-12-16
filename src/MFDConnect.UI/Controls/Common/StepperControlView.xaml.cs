using MFDConnect.UI.Themes;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;

namespace MFDConnect.UI.Controls.Common;

/// <summary>
/// Coarse/fine stepper chrome for numeric families. Presentation only — UP/DOWN physical API.
/// </summary>
public sealed partial class StepperControlView : UserControl
{
    public static readonly DependencyProperty LabelProperty =
        DependencyProperty.Register(nameof(Label), typeof(string), typeof(StepperControlView),
            new PropertyMetadata(string.Empty, OnPresentationChanged));

    public static readonly DependencyProperty UnitProperty =
        DependencyProperty.Register(nameof(Unit), typeof(string), typeof(StepperControlView),
            new PropertyMetadata(string.Empty, OnPresentationChanged));

    public static readonly DependencyProperty ValueProperty =
        DependencyProperty.Register(nameof(Value), typeof(double), typeof(StepperControlView),
            new PropertyMetadata(0d, OnPresentationChanged));

    public static readonly DependencyProperty MinimumProperty =
        DependencyProperty.Register(nameof(Minimum), typeof(double), typeof(StepperControlView),
            new PropertyMetadata(0d, OnPresentationChanged));

    public static readonly DependencyProperty MaximumProperty =
        DependencyProperty.Register(nameof(Maximum), typeof(double), typeof(StepperControlView),
            new PropertyMetadata(100d, OnPresentationChanged));

    public static readonly DependencyProperty StepProperty =
        DependencyProperty.Register(nameof(Step), typeof(double), typeof(StepperControlView),
            new PropertyMetadata(1d, OnPresentationChanged));

    public static readonly DependencyProperty IsActiveProperty =
        DependencyProperty.Register(nameof(IsActive), typeof(bool), typeof(StepperControlView),
            new PropertyMetadata(false, OnPresentationChanged));

    public static readonly DependencyProperty IsAvailableProperty =
        DependencyProperty.Register(nameof(IsAvailable), typeof(bool), typeof(StepperControlView),
            new PropertyMetadata(true, OnPresentationChanged));

    public static readonly DependencyProperty UnavailableTextProperty =
        DependencyProperty.Register(nameof(UnavailableText), typeof(string), typeof(StepperControlView),
            new PropertyMetadata(NumericEditorSemantics.DefaultUnavailableText, OnPresentationChanged));

    public static readonly DependencyProperty DisplayFormatProperty =
        DependencyProperty.Register(nameof(DisplayFormat), typeof(string), typeof(StepperControlView),
            new PropertyMetadata(string.Empty, OnPresentationChanged));

    public StepperControlView()
    {
        InitializeComponent();
        Loaded += (_, _) => RefreshPresentation();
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

    public double Step
    {
        get => (double)GetValue(StepProperty);
        set => SetValue(StepProperty, value);
    }

    public bool IsActive
    {
        get => (bool)GetValue(IsActiveProperty);
        set => SetValue(IsActiveProperty, value);
    }

    public bool IsAvailable
    {
        get => (bool)GetValue(IsAvailableProperty);
        set => SetValue(IsAvailableProperty, value);
    }

    public string UnavailableText
    {
        get => (string)GetValue(UnavailableTextProperty);
        set => SetValue(UnavailableTextProperty, value);
    }

    public string DisplayFormat
    {
        get => (string)GetValue(DisplayFormatProperty);
        set => SetValue(DisplayFormatProperty, value);
    }

    public void Increment() => Nudge(+1);

    public void Decrement() => Nudge(-1);

    private void Nudge(int direction)
    {
        if (!IsAvailable)
        {
            return;
        }

        var step = double.IsNaN(Step) || Step == 0d ? 1d : Math.Abs(Step);
        Value = NumericEditorSemantics.ApplyStep(Value, step, direction, Minimum, Maximum);
        IsActive = true;
    }

    private static void OnPresentationChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is StepperControlView view)
        {
            view.RefreshPresentation();
        }
    }

    private void RefreshPresentation()
    {
        if (ValueText is null || LabelText is null || UnitText is null || UpGlyphText is null || DownGlyphText is null)
        {
            return;
        }

        LabelText.Text = Label ?? string.Empty;
        LabelText.Visibility = string.IsNullOrWhiteSpace(Label) ? Visibility.Collapsed : Visibility.Visible;

        var format = string.IsNullOrWhiteSpace(DisplayFormat) ? null : DisplayFormat;
        ValueText.Text = NumericEditorSemantics.FormatValue(Value, format, IsAvailable, UnavailableText);
        UnitText.Text = IsAvailable ? (Unit ?? string.Empty) : string.Empty;
        UnitText.Visibility = string.IsNullOrWhiteSpace(UnitText.Text) ? Visibility.Collapsed : Visibility.Visible;

        var brushKey = NumericEditorSemantics.ToBrushKey(IsAvailable, IsActive);
        var brush = ThemeBrushResolver.TryGetBrush(this, brushKey);
        if (brush is not null)
        {
            ValueText.Foreground = brush;
            UpGlyphText.Foreground = brush;
            DownGlyphText.Foreground = brush;
            if (RootBorder is not null && brush is SolidColorBrush solid)
            {
                RootBorder.BorderBrush = solid;
            }
        }
    }
}
