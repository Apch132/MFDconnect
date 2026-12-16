using MFDConnect.UI.Themes;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace MFDConnect.UI.Controls.Avionics;

/// <summary>State badge with glyph + label (never color-only). Presentation only.</summary>
public sealed partial class AvionicsStateBadgeView : UserControl
{
    public static readonly DependencyProperty VisualStateProperty =
        DependencyProperty.Register(
            nameof(VisualState),
            typeof(AvionicsVisualState),
            typeof(AvionicsStateBadgeView),
            new PropertyMetadata(AvionicsVisualState.Normal, OnChanged));

    public static readonly DependencyProperty TextProperty =
        DependencyProperty.Register(
            nameof(Text),
            typeof(string),
            typeof(AvionicsStateBadgeView),
            new PropertyMetadata(string.Empty, OnChanged));

    public static readonly DependencyProperty ShowGlyphProperty =
        DependencyProperty.Register(
            nameof(ShowGlyph),
            typeof(bool),
            typeof(AvionicsStateBadgeView),
            new PropertyMetadata(true, OnChanged));

    public AvionicsStateBadgeView()
    {
        InitializeComponent();
        Loaded += (_, _) => Refresh();
    }

    public AvionicsVisualState VisualState
    {
        get => (AvionicsVisualState)GetValue(VisualStateProperty);
        set => SetValue(VisualStateProperty, value);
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

    private static void OnChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is AvionicsStateBadgeView view)
        {
            view.Refresh();
        }
    }

    private void Refresh()
    {
        if (LabelDisplay is null || GlyphDisplay is null || RootBorder is null)
        {
            return;
        }

        LabelDisplay.Text = string.IsNullOrWhiteSpace(Text)
            ? AvionicsStateSemantics.ToDisplayLabel(VisualState)
            : Text;
        GlyphDisplay.Text = AvionicsStateSemantics.ToGlyph(VisualState);
        GlyphDisplay.Visibility = ShowGlyph ? Visibility.Visible : Visibility.Collapsed;

        var brush = ThemeBrushResolver.TryGetBrush(this, AvionicsStateSemantics.ToAccentBrushKey(VisualState));
        if (brush is not null)
        {
            LabelDisplay.Foreground = brush;
            GlyphDisplay.Foreground = brush;
            RootBorder.BorderBrush = brush;
        }

        var fill = ThemeBrushResolver.TryGetBrush(this, AvionicsStateSemantics.ToFillBrushKey(VisualState));
        if (fill is not null)
        {
            RootBorder.Background = fill;
        }

        Opacity = AvionicsStateSemantics.ToOpacity(VisualState);
    }
}
