using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace MFDConnect.UI.Controls.Avionics;

/// <summary>Avionics field label (uppercase-friendly). Presentation only.</summary>
public sealed partial class AvionicsLabelView : UserControl
{
    public static readonly DependencyProperty TextProperty =
        DependencyProperty.Register(
            nameof(Text),
            typeof(string),
            typeof(AvionicsLabelView),
            new PropertyMetadata(string.Empty, OnChanged));

    public static readonly DependencyProperty IsOsbProperty =
        DependencyProperty.Register(
            nameof(IsOsb),
            typeof(bool),
            typeof(AvionicsLabelView),
            new PropertyMetadata(false, OnChanged));

    public AvionicsLabelView()
    {
        InitializeComponent();
        Loaded += (_, _) => Refresh();
    }

    public string Text
    {
        get => (string)GetValue(TextProperty);
        set => SetValue(TextProperty, value);
    }

    public bool IsOsb
    {
        get => (bool)GetValue(IsOsbProperty);
        set => SetValue(IsOsbProperty, value);
    }

    private static void OnChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is AvionicsLabelView view)
        {
            view.Refresh();
        }
    }

    private void Refresh()
    {
        if (LabelDisplay is null)
        {
            return;
        }

        var text = Text ?? string.Empty;
        LabelDisplay.Text = IsOsb ? text.ToUpperInvariant() : text;
        LabelDisplay.FontWeight = IsOsb
            ? Microsoft.UI.Text.FontWeights.SemiBold
            : Microsoft.UI.Text.FontWeights.Normal;
        LabelDisplay.CharacterSpacing = IsOsb ? 40 : 0;
    }
}
