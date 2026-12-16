using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace MFDConnect.UI.Controls.Avionics;

/// <summary>Warning annunciator strip (red). Presentation only.</summary>
public sealed partial class AvionicsWarningView : UserControl
{
    public static readonly DependencyProperty MessageProperty =
        DependencyProperty.Register(
            nameof(Message),
            typeof(string),
            typeof(AvionicsWarningView),
            new PropertyMetadata("WARNING", OnChanged));

    public AvionicsWarningView()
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
        if (d is AvionicsWarningView view)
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

        MessageDisplay.Text = string.IsNullOrWhiteSpace(Message) ? "WARNING" : Message;
    }
}
