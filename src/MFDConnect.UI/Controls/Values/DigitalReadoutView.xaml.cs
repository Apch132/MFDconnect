using MFDConnect.UI.Themes;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace MFDConnect.UI.Controls.Values;

/// <summary>
/// Monospace digital readout for dense MFD numeric display. Presentation only.
/// </summary>
public sealed partial class DigitalReadoutView : UserControl
{
    public static readonly DependencyProperty ValueProperty =
        DependencyProperty.Register(
            nameof(Value),
            typeof(string),
            typeof(DigitalReadoutView),
            new PropertyMetadata(string.Empty, OnPresentationChanged));

    public static readonly DependencyProperty IsAvailableProperty =
        DependencyProperty.Register(
            nameof(IsAvailable),
            typeof(bool),
            typeof(DigitalReadoutView),
            new PropertyMetadata(true, OnPresentationChanged));

    public static readonly DependencyProperty UnavailableTextProperty =
        DependencyProperty.Register(
            nameof(UnavailableText),
            typeof(string),
            typeof(DigitalReadoutView),
            new PropertyMetadata("---", OnPresentationChanged));

    public DigitalReadoutView()
    {
        InitializeComponent();
        Loaded += (_, _) => RefreshPresentation();
    }

    public string Value
    {
        get => (string)GetValue(ValueProperty);
        set => SetValue(ValueProperty, value);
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
        if (d is DigitalReadoutView view)
        {
            view.RefreshPresentation();
        }
    }

    private void RefreshPresentation()
    {
        if (DigitsText is null)
        {
            return;
        }

        DigitsText.Text = ValuePresentation.ResolveDisplay(Value, IsAvailable, UnavailableText);
        var brushKey = IsAvailable ? ThemeTokenKeys.PhosphorBrush : ThemeTokenKeys.DisabledBrush;
        var brush = ThemeBrushResolver.TryGetBrush(this, brushKey);
        if (brush is not null)
        {
            DigitsText.Foreground = brush;
        }
    }
}
