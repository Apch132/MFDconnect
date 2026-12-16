using MFDConnect.UI.Themes;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace MFDConnect.UI.Controls.Values;

/// <summary>
/// Value + unit pair (e.g. 245 kt). Unit remains visible when available. Presentation only.
/// </summary>
public sealed partial class ValueWithUnitView : UserControl
{
    public static readonly DependencyProperty ValueProperty =
        DependencyProperty.Register(
            nameof(Value),
            typeof(string),
            typeof(ValueWithUnitView),
            new PropertyMetadata(string.Empty, OnPresentationChanged));

    public static readonly DependencyProperty UnitProperty =
        DependencyProperty.Register(
            nameof(Unit),
            typeof(string),
            typeof(ValueWithUnitView),
            new PropertyMetadata(string.Empty, OnPresentationChanged));

    public static readonly DependencyProperty IsAvailableProperty =
        DependencyProperty.Register(
            nameof(IsAvailable),
            typeof(bool),
            typeof(ValueWithUnitView),
            new PropertyMetadata(true, OnPresentationChanged));

    public static readonly DependencyProperty UnavailableTextProperty =
        DependencyProperty.Register(
            nameof(UnavailableText),
            typeof(string),
            typeof(ValueWithUnitView),
            new PropertyMetadata(ValuePresentation.DefaultUnavailableText, OnPresentationChanged));

    public ValueWithUnitView()
    {
        InitializeComponent();
        Loaded += (_, _) => RefreshPresentation();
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
        if (d is ValueWithUnitView view)
        {
            view.RefreshPresentation();
        }
    }

    private void RefreshPresentation()
    {
        if (ValueText is null || UnitText is null)
        {
            return;
        }

        if (!IsAvailable)
        {
            ValueText.Text = ValuePresentation.ResolveDisplay(Value, false, UnavailableText);
            UnitText.Visibility = Visibility.Collapsed;
            ApplyForeground(ThemeTokenKeys.DisabledBrush);
            return;
        }

        ValueText.Text = Value ?? string.Empty;
        UnitText.Text = Unit ?? string.Empty;
        UnitText.Visibility = string.IsNullOrWhiteSpace(Unit)
            ? Visibility.Collapsed
            : Visibility.Visible;
        ApplyForeground(ThemeTokenKeys.InkBrush);
        var unitBrush = ThemeBrushResolver.TryGetBrush(this, ThemeTokenKeys.InkMutedBrush);
        if (unitBrush is not null)
        {
            UnitText.Foreground = unitBrush;
        }
    }

    private void ApplyForeground(string brushKey)
    {
        var brush = ThemeBrushResolver.TryGetBrush(this, brushKey);
        if (brush is not null)
        {
            ValueText.Foreground = brush;
        }
    }
}
