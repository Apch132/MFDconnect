using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace MFDConnect.UI.Controls.Avionics;

/// <summary>Avionics panel chrome with optional title. Presentation only.</summary>
public sealed partial class AvionicsPanelView : UserControl
{
    public static readonly DependencyProperty TitleProperty =
        DependencyProperty.Register(nameof(Title), typeof(string), typeof(AvionicsPanelView),
            new PropertyMetadata(string.Empty, OnChanged));

    public static readonly DependencyProperty BodyProperty =
        DependencyProperty.Register(nameof(Body), typeof(object), typeof(AvionicsPanelView),
            new PropertyMetadata(null));

    public static readonly DependencyProperty VisualStateProperty =
        DependencyProperty.Register(nameof(VisualState), typeof(AvionicsVisualState), typeof(AvionicsPanelView),
            new PropertyMetadata(AvionicsVisualState.Normal, OnChanged));

    public AvionicsPanelView()
    {
        InitializeComponent();
        Loaded += (_, _) => Refresh();
    }

    public string Title
    {
        get => (string)GetValue(TitleProperty);
        set => SetValue(TitleProperty, value);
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
        if (d is AvionicsPanelView v) v.Refresh();
    }

    private void Refresh()
    {
        if (TitleText is null || RootBorder is null) return;
        var hasTitle = !string.IsNullOrWhiteSpace(Title);
        TitleText.Text = Title ?? string.Empty;
        TitleText.Visibility = hasTitle ? Visibility.Visible : Visibility.Collapsed;
        Opacity = AvionicsStateSemantics.ToOpacity(VisualState);
    }
}