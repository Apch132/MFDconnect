using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Markup;

namespace MFDConnect.UI.Controls.Layout;

/// <summary>
/// Generic content panel with Dark Tactical padding. Presentation only.
/// </summary>
[ContentProperty(Name = nameof(Body))]
public sealed partial class ContentPanelView : UserControl
{
    public static readonly DependencyProperty BodyProperty =
        DependencyProperty.Register(
            nameof(Body),
            typeof(object),
            typeof(ContentPanelView),
            new PropertyMetadata(null));

    public ContentPanelView()
    {
        InitializeComponent();
    }

    public object? Body
    {
        get => GetValue(BodyProperty);
        set => SetValue(BodyProperty, value);
    }
}
