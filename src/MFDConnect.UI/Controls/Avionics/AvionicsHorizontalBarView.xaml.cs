using MFDConnect.UI.Themes;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace MFDConnect.UI.Controls.Avionics;

/// <summary>Horizontal fill bar (0–1 normalized). Presentation only.</summary>
public sealed partial class AvionicsHorizontalBarView : UserControl
{
    public static readonly DependencyProperty ValueProperty =
        DependencyProperty.Register(
            nameof(Value),
            typeof(double),
            typeof(AvionicsHorizontalBarView),
            new PropertyMetadata(0d, OnChanged));

    public static readonly DependencyProperty VisualStateProperty =
        DependencyProperty.Register(
            nameof(VisualState),
            typeof(AvionicsVisualState),
            typeof(AvionicsHorizontalBarView),
            new PropertyMetadata(AvionicsVisualState.Normal, OnChanged));

    public AvionicsHorizontalBarView()
    {
        InitializeComponent();
        Loaded += (_, _) => Refresh();
    }

    public double Value
    {
        get => (double)GetValue(ValueProperty);
        set => SetValue(ValueProperty, value);
    }

    public AvionicsVisualState VisualState
    {
        get => (AvionicsVisualState)GetValue(VisualStateProperty);
        set => SetValue(VisualStateProperty, value);
    }

    private static void OnChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is AvionicsHorizontalBarView view)
        {
            view.Refresh();
        }
    }

    private void OnTrackSizeChanged(object sender, SizeChangedEventArgs e) => Refresh();

    private void Refresh()
    {
        if (Track is null || Fill is null)
        {
            return;
        }

        var ratio = double.IsNaN(Value) ? 0d : Math.Clamp(Value, 0d, 1d);
        Fill.Width = Track.ActualWidth * ratio;

        var brush = ThemeBrushResolver.TryGetBrush(this, AvionicsStateSemantics.ToAccentBrushKey(VisualState));
        if (brush is not null)
        {
            Fill.Background = brush;
        }

        Opacity = AvionicsStateSemantics.ToOpacity(VisualState);
    }
}
