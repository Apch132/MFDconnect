using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Markup;

namespace MFDConnect.UI.Controls.Containers;

/// <summary>
/// Simple bordered surface panel. Presentation only.
/// </summary>
[ContentProperty(Name = nameof(Body))]
public sealed partial class BorderedPanelView : UserControl
{
    public static readonly DependencyProperty BodyProperty =
        DependencyProperty.Register(
            nameof(Body),
            typeof(object),
            typeof(BorderedPanelView),
            new PropertyMetadata(null));

    public BorderedPanelView()
    {
        InitializeComponent();
    }

    public object? Body
    {
        get => GetValue(BodyProperty);
        set => SetValue(BodyProperty, value);
    }
}
