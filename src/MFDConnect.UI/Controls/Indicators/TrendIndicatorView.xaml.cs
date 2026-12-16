using MFDConnect.UI.Themes;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace MFDConnect.UI.Controls.Indicators;

/// <summary>
/// Trend direction indicator (glyph + label). Presentation only.
/// </summary>
public sealed partial class TrendIndicatorView : UserControl
{
    public static readonly DependencyProperty DirectionProperty =
        DependencyProperty.Register(
            nameof(Direction),
            typeof(TrendDirection),
            typeof(TrendIndicatorView),
            new PropertyMetadata(TrendDirection.Unknown, OnPresentationChanged));

    public static readonly DependencyProperty TextProperty =
        DependencyProperty.Register(
            nameof(Text),
            typeof(string),
            typeof(TrendIndicatorView),
            new PropertyMetadata(string.Empty, OnPresentationChanged));

    public static readonly DependencyProperty ShowLabelProperty =
        DependencyProperty.Register(
            nameof(ShowLabel),
            typeof(bool),
            typeof(TrendIndicatorView),
            new PropertyMetadata(true, OnPresentationChanged));

    public TrendIndicatorView()
    {
        InitializeComponent();
        Loaded += (_, _) => RefreshPresentation();
    }

    public TrendDirection Direction
    {
        get => (TrendDirection)GetValue(DirectionProperty);
        set => SetValue(DirectionProperty, value);
    }

    public string Text
    {
        get => (string)GetValue(TextProperty);
        set => SetValue(TextProperty, value);
    }

    public bool ShowLabel
    {
        get => (bool)GetValue(ShowLabelProperty);
        set => SetValue(ShowLabelProperty, value);
    }

    private static void OnPresentationChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is TrendIndicatorView view)
        {
            view.RefreshPresentation();
        }
    }

    private void RefreshPresentation()
    {
        if (GlyphText is null || LabelText is null)
        {
            return;
        }

        GlyphText.Text = TrendSemantics.ToGlyph(Direction);
        LabelText.Text = string.IsNullOrWhiteSpace(Text)
            ? TrendSemantics.ToDisplayLabel(Direction)
            : Text;
        LabelText.Visibility = ShowLabel ? Visibility.Visible : Visibility.Collapsed;

        var brushKey = Direction switch
        {
            TrendDirection.Rising => ThemeTokenKeys.OkBrush,
            TrendDirection.Falling => ThemeTokenKeys.CautionBrush,
            TrendDirection.Flat => ThemeTokenKeys.InkMutedBrush,
            _ => ThemeTokenKeys.DisabledBrush,
        };
        var brush = ThemeBrushResolver.TryGetBrush(this, brushKey);
        if (brush is not null)
        {
            GlyphText.Foreground = brush;
            LabelText.Foreground = brush;
        }
    }
}
