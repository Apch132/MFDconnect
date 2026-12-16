using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace MFDConnect.UI.Controls.Avionics;

/// <summary>Caution annunciator strip (amber). Presentation only.</summary>
public sealed partial class AvionicsCautionView : UserControl
{
    public static readonly DependencyProperty MessageProperty =
        DependencyProperty.Register(
            nameof(Message),
            typeof(string),
            typeof(AvionicsCautionView),
            new PropertyMetadata("CAUTION", OnChanged));

    public AvionicsCautionView()
    {
        InitializeComponent();
        Loaded += (_, _) => Refresh();
    }

    public string Message
    {
        get => (string)GetValue(MessageProperty);
        set => SetValue(MessageProperty, value);
    }

    private static void OnChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is AvionicsCautionView view)
        {
            view.Refresh();
        }
    }

    private void Refresh()
    {
        if (MessageDisplay is null)
        {
            return;
        }

        MessageDisplay.Text = string.IsNullOrWhiteSpace(Message) ? "CAUTION" : Message;
    }
}
