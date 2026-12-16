using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace MFDConnect.UI.Controls.Avionics;

/// <summary>Secondary info row (annotation + muted value). Presentation only.</summary>
public sealed partial class AvionicsSecondaryInfoView : UserControl
{
    public static readonly DependencyProperty LabelProperty =
        DependencyProperty.Register(
            nameof(Label),
            typeof(string),
            typeof(AvionicsSecondaryInfoView),
            new PropertyMetadata(string.Empty, OnChanged));

    public static readonly DependencyProperty TextProperty =
        DependencyProperty.Register(
            nameof(Text),
            typeof(string),
            typeof(AvionicsSecondaryInfoView),
            new PropertyMetadata(string.Empty, OnChanged));

    public static readonly DependencyProperty VisualStateProperty =
        DependencyProperty.Register(
            nameof(VisualState),
            typeof(AvionicsVisualState),
            typeof(AvionicsSecondaryInfoView),
            new PropertyMetadata(AvionicsVisualState.Normal, OnChanged));

    public AvionicsSecondaryInfoView()
    {
        InitializeComponent();
        Loaded += (_, _) => Refresh();
    }

    public string Label
    {
        get => (string)GetValue(LabelProperty);
        set => SetValue(LabelProperty, value);
    }

    public string Text
    {
        get => (string)GetValue(TextProperty);
        set => SetValue(TextProperty, value);
    }

    public AvionicsVisualState VisualState
    {
        get => (AvionicsVisualState)GetValue(VisualStateProperty);
        set => SetValue(VisualStateProperty, value);
    }

    private static void OnChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is AvionicsSecondaryInfoView view)
        {
            view.Refresh();
        }
    }

    private void Refresh()
    {
        if (LabelDisplay is null || ValueDisplay is null)
        {
            return;
        }

        LabelDisplay.Text = Label ?? string.Empty;
        ValueDisplay.Text = string.IsNullOrWhiteSpace(Text) ? "—" : Text;
        Opacity = AvionicsStateSemantics.ToOpacity(VisualState);
    }
}
