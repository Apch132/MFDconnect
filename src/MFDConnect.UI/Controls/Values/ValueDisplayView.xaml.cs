using MFDConnect.UI.Themes;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace MFDConnect.UI.Controls.Values;

/// <summary>
/// Simple value readout with honest unavailable presentation. Presentation only.
/// </summary>
public sealed partial class ValueDisplayView : UserControl
{
    public static readonly DependencyProperty ValueProperty =
        DependencyProperty.Register(
            nameof(Value),
            typeof(string),
            typeof(ValueDisplayView),
            new PropertyMetadata(string.Empty, OnPresentationChanged));

    public static readonly DependencyProperty IsAvailableProperty =
        DependencyProperty.Register(
            nameof(IsAvailable),
            typeof(bool),
            typeof(ValueDisplayView),
            new PropertyMetadata(true, OnPresentationChanged));

    public static readonly DependencyProperty UnavailableTextProperty =
        DependencyProperty.Register(
            nameof(UnavailableText),
            typeof(string),
            typeof(ValueDisplayView),
            new PropertyMetadata(ValuePresentation.DefaultUnavailableText, OnPresentationChanged));

    public ValueDisplayView()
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
        if (d is ValueDisplayView view)
        {
            view.RefreshPresentation();
        }
    }

    private void RefreshPresentation()
    {
        if (DisplayText is null)
        {
            return;
        }

        DisplayText.Text = ValuePresentation.ResolveDisplay(Value, IsAvailable, UnavailableText);
        var brushKey = IsAvailable ? ThemeTokenKeys.InkBrush : ThemeTokenKeys.DisabledBrush;
        var brush = ThemeBrushResolver.TryGetBrush(this, brushKey);
        if (brush is not null)
        {
            DisplayText.Foreground = brush;
        }
    }
}
