using MFDConnect.UI.Themes;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace MFDConnect.UI.Controls.Avionics;

/// <summary>Vertical fill bar (0–1 normalized). Presentation only.</summary>
public sealed partial class AvionicsVerticalBarView : UserControl
{
    public static readonly DependencyProperty ValueProperty =
        DependencyProperty.Register(
            nameof(Value),
            typeof(double),
            typeof(AvionicsVerticalBarView),
            new PropertyMetadata(0d, OnChanged));

    public static readonly DependencyProperty VisualStateProperty =
        DependencyProperty.Register(
            nameof(VisualState),
            typeof(AvionicsVisualState),
            typeof(AvionicsVerticalBarView),
            new PropertyMetadata(AvionicsVisualState.Normal, OnChanged));

    public AvionicsVerticalBarView()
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
        if (d is AvionicsVerticalBarView view)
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
        Fill.Height = Track.ActualHeight * ratio;

        var brush = ThemeBrushResolver.TryGetBrush(this, AvionicsStateSemantics.ToAccentBrushKey(VisualState));
        if (brush is not null)
        {
            Fill.Background = brush;
        }

        Opacity = AvionicsStateSemantics.ToOpacity(VisualState);
    }
}
