using MFDConnect.UI.Themes;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;

namespace MFDConnect.UI.Controls.Indicators;

/// <summary>
/// Discrete flag indicator (OFF / ON / ARMED / LATCHED). Presentation only — text + glyph.
/// </summary>
public sealed partial class FlagIndicatorView : UserControl
{
    public static readonly DependencyProperty FlagStateProperty =
        DependencyProperty.Register(
            nameof(FlagState),
            typeof(FlagState),
            typeof(FlagIndicatorView),
            new PropertyMetadata(FlagState.Off, OnPresentationChanged));

    public static readonly DependencyProperty LabelProperty =
        DependencyProperty.Register(
            nameof(Label),
            typeof(string),
            typeof(FlagIndicatorView),
            new PropertyMetadata(string.Empty, OnPresentationChanged));

    public static readonly DependencyProperty ShowLabelProperty =
        DependencyProperty.Register(
            nameof(ShowLabel),
            typeof(bool),
            typeof(FlagIndicatorView),
            new PropertyMetadata(true, OnPresentationChanged));

    public FlagIndicatorView()
    {
        InitializeComponent();
        Loaded += (_, _) => RefreshPresentation();
    }

    public FlagState FlagState
    {
        get => (FlagState)GetValue(FlagStateProperty);
        set => SetValue(FlagStateProperty, value);
    }

    public string Label
    {
        get => (string)GetValue(LabelProperty);
        set => SetValue(LabelProperty, value);
    }

    public bool ShowLabel
    {
        get => (bool)GetValue(ShowLabelProperty);
        set => SetValue(ShowLabelProperty, value);
    }

    private static void OnPresentationChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is FlagIndicatorView view)
        {
            view.RefreshPresentation();
        }
    }

    private void RefreshPresentation()
    {
        if (StateText is null || LabelText is null || GlyphText is null)
        {
            return;
        }

        LabelText.Text = Label ?? string.Empty;
        LabelText.Visibility = ShowLabel && !string.IsNullOrWhiteSpace(Label)
            ? Visibility.Visible
            : Visibility.Collapsed;

        StateText.Text = FlagSemantics.ToDisplayLabel(FlagState);
        GlyphText.Text = FlagSemantics.ToGlyph(FlagState);

        var brush = ThemeBrushResolver.TryGetBrush(this, FlagSemantics.ToBrushKey(FlagState))
            ?? StateText.Foreground;
        StateText.Foreground = brush;
        GlyphText.Foreground = brush;
        if (RootBorder is not null && brush is SolidColorBrush solid)
        {
            RootBorder.BorderBrush = solid;
        }
    }
}
