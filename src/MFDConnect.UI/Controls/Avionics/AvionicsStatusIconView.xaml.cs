using MFDConnect.UI.Themes;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace MFDConnect.UI.Controls.Avionics;

/// <summary>Status glyph icon driven by visual state. Presentation only.</summary>
public sealed partial class AvionicsStatusIconView : UserControl
{
    public static readonly DependencyProperty VisualStateProperty =
        DependencyProperty.Register(
            nameof(VisualState),
            typeof(AvionicsVisualState),
            typeof(AvionicsStatusIconView),
            new PropertyMetadata(AvionicsVisualState.Normal, OnChanged));

    public AvionicsStatusIconView()
    {
        InitializeComponent();
        Loaded += (_, _) => Refresh();
    }

    public AvionicsVisualState VisualState
    {
        get => (AvionicsVisualState)GetValue(VisualStateProperty);
        set => SetValue(VisualStateProperty, value);
    }

    private static void OnChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is AvionicsStatusIconView view)
        {
            view.Refresh();
        }
    }

    private void Refresh()
    {
        if (GlyphDisplay is null)
        {
            return;
        }

        GlyphDisplay.Text = AvionicsStateSemantics.ToGlyph(VisualState);
        var brush = ThemeBrushResolver.TryGetBrush(this, AvionicsStateSemantics.ToAccentBrushKey(VisualState));
        if (brush is not null)
        {
            GlyphDisplay.Foreground = brush;
        }

        Opacity = AvionicsStateSemantics.ToOpacity(VisualState);
    }
}
