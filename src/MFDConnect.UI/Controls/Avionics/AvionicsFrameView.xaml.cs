using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace MFDConnect.UI.Controls.Avionics;

/// <summary>Lightweight avionics frame. Presentation only.</summary>
public sealed partial class AvionicsFrameView : UserControl
{
    public static readonly DependencyProperty BodyProperty =
        DependencyProperty.Register(
            nameof(Body),
            typeof(object),
            typeof(AvionicsFrameView),
            new PropertyMetadata(null));

    public static readonly DependencyProperty VisualStateProperty =
        DependencyProperty.Register(
            nameof(VisualState),
            typeof(AvionicsVisualState),
            typeof(AvionicsFrameView),
            new PropertyMetadata(AvionicsVisualState.Normal, OnChanged));

    public AvionicsFrameView()
    {
        InitializeComponent();
        Loaded += (_, _) => Refresh();
    }

    public object? Body
    {
        get => GetValue(BodyProperty);
        set => SetValue(BodyProperty, value);
    }

    public AvionicsVisualState VisualState
    {
        get => (AvionicsVisualState)GetValue(VisualStateProperty);
        set => SetValue(VisualStateProperty, value);
    }

    private static void OnChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is AvionicsFrameView view)
        {
            view.Refresh();
        }
    }

    private void Refresh()
    {
        if (RootBorder is null)
        {
            return;
        }

        Opacity = AvionicsStateSemantics.ToOpacity(VisualState);
    }
}
