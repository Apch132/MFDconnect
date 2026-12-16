using MFDConnect.UI.Themes;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace MFDConnect.UI.Controls.Avionics;

/// <summary>Status pastille / dot. Presentation only.</summary>
public sealed partial class AvionicsDotView : UserControl
{
    public static readonly DependencyProperty VisualStateProperty =
        DependencyProperty.Register(
            nameof(VisualState),
            typeof(AvionicsVisualState),
            typeof(AvionicsDotView),
            new PropertyMetadata(AvionicsVisualState.Normal, OnChanged));

    public AvionicsDotView()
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
        if (d is AvionicsDotView view)
        {
            view.Refresh();
        }
    }

    private void Refresh()
    {
        if (Dot is null)
        {
            return;
        }

        var brush = ThemeBrushResolver.TryGetBrush(this, AvionicsStateSemantics.ToAccentBrushKey(VisualState));
        if (brush is not null)
        {
            Dot.Fill = brush;
        }

        Opacity = AvionicsStateSemantics.ToOpacity(VisualState);
    }
}
