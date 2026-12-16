using MFDConnect.UI.Themes;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;

namespace MFDConnect.UI.Controls.Status;

/// <summary>
/// Semantic status badge (level + text + optional glyph). Presentation only — never color-only.
/// </summary>
public sealed partial class StatusBadgeView : UserControl
{
    public static readonly DependencyProperty LevelProperty =
        DependencyProperty.Register(
            nameof(Level),
            typeof(StatusLevel),
            typeof(StatusBadgeView),
            new PropertyMetadata(StatusLevel.Normal, OnPresentationChanged));

    public static readonly DependencyProperty TextProperty =
        DependencyProperty.Register(
            nameof(Text),
            typeof(string),
            typeof(StatusBadgeView),
            new PropertyMetadata(string.Empty, OnPresentationChanged));

    public static readonly DependencyProperty ShowGlyphProperty =
        DependencyProperty.Register(
            nameof(ShowGlyph),
            typeof(bool),
            typeof(StatusBadgeView),
            new PropertyMetadata(true, OnPresentationChanged));

    public StatusBadgeView()
    {
        InitializeComponent();
        Loaded += (_, _) => RefreshPresentation();
    }

    public StatusLevel Level
    {
        get => (StatusLevel)GetValue(LevelProperty);
        set => SetValue(LevelProperty, value);
    }

    public string Text
    {
        get => (string)GetValue(TextProperty);
        set => SetValue(TextProperty, value);
    }

    public bool ShowGlyph
    {
        get => (bool)GetValue(ShowGlyphProperty);
        set => SetValue(ShowGlyphProperty, value);
    }

    private static void OnPresentationChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is StatusBadgeView view)
        {
            view.RefreshPresentation();
        }
    }

    private void RefreshPresentation()
    {
        if (LabelText is null || GlyphText is null)
        {
            return;
        }

        var label = string.IsNullOrWhiteSpace(Text)
            ? StatusSemantics.ToDisplayLabel(Level)
            : Text;
        LabelText.Text = label;

        GlyphText.Text = StatusSemantics.ToGlyph(Level);
        GlyphText.Visibility = ShowGlyph ? Visibility.Visible : Visibility.Collapsed;

        var brush = ThemeBrushResolver.TryGetBrush(this, StatusSemantics.ToBrushKey(Level))
            ?? LabelText.Foreground;
        LabelText.Foreground = brush;
        GlyphText.Foreground = brush;
        if (RootBorder is not null && brush is SolidColorBrush solid)
        {
            RootBorder.BorderBrush = solid;
        }
    }
}
