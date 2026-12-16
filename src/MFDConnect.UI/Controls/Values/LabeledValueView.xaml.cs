using MFDConnect.UI.Themes;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace MFDConnect.UI.Controls.Values;

/// <summary>
/// Label + value + unit row. Presentation only.
/// </summary>
public sealed partial class LabeledValueView : UserControl
{
    public static readonly DependencyProperty LabelProperty =
        DependencyProperty.Register(
            nameof(Label),
            typeof(string),
            typeof(LabeledValueView),
            new PropertyMetadata(string.Empty, OnPresentationChanged));

    public static readonly DependencyProperty ValueProperty =
        DependencyProperty.Register(
            nameof(Value),
            typeof(string),
            typeof(LabeledValueView),
            new PropertyMetadata(string.Empty, OnPresentationChanged));

    public static readonly DependencyProperty UnitProperty =
        DependencyProperty.Register(
            nameof(Unit),
            typeof(string),
            typeof(LabeledValueView),
            new PropertyMetadata(string.Empty, OnPresentationChanged));

    public static readonly DependencyProperty IsAvailableProperty =
        DependencyProperty.Register(
            nameof(IsAvailable),
            typeof(bool),
            typeof(LabeledValueView),
            new PropertyMetadata(true, OnPresentationChanged));

    public static readonly DependencyProperty UnavailableTextProperty =
        DependencyProperty.Register(
            nameof(UnavailableText),
            typeof(string),
            typeof(LabeledValueView),
            new PropertyMetadata(ValuePresentation.DefaultUnavailableText, OnPresentationChanged));

    public LabeledValueView()
    {
        InitializeComponent();
        Loaded += (_, _) => RefreshPresentation();
    }

    public string Label
    {
        get => (string)GetValue(LabelProperty);
        set => SetValue(LabelProperty, value);
    }

    public string Value
    {
        get => (string)GetValue(ValueProperty);
        set => SetValue(ValueProperty, value);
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

    public string UnavailableText
    {
        get => (string)GetValue(UnavailableTextProperty);
        set => SetValue(UnavailableTextProperty, value);
    }

    private static void OnPresentationChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is LabeledValueView view)
        {
            view.RefreshPresentation();
        }
    }

    private void RefreshPresentation()
    {
        if (LabelText is null || ValueText is null || UnitText is null)
        {
            return;
        }

        LabelText.Text = Label ?? string.Empty;

        if (!IsAvailable)
        {
            ValueText.Text = ValuePresentation.ResolveDisplay(Value, false, UnavailableText);
            UnitText.Visibility = Visibility.Collapsed;
            var disabled = ThemeBrushResolver.TryGetBrush(this, ThemeTokenKeys.DisabledBrush);
            if (disabled is not null)
            {
                ValueText.Foreground = disabled;
            }

            return;
        }

        ValueText.Text = Value ?? string.Empty;
        UnitText.Text = Unit ?? string.Empty;
        UnitText.Visibility = string.IsNullOrWhiteSpace(Unit)
            ? Visibility.Collapsed
            : Visibility.Visible;

        var ink = ThemeBrushResolver.TryGetBrush(this, ThemeTokenKeys.InkBrush);
        if (ink is not null)
        {
            ValueText.Foreground = ink;
        }
    }
}
