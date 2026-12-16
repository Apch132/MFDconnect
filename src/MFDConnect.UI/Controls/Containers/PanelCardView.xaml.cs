using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Markup;

namespace MFDConnect.UI.Controls.Containers;

/// <summary>
/// Interaction grouping card (PanelCard / Card). Use only when grouping aids scan — not decorative.
/// Presentation only.
/// </summary>
[ContentProperty(Name = nameof(Body))]
public sealed partial class PanelCardView : UserControl
{
    public static readonly DependencyProperty TitleProperty =
        DependencyProperty.Register(
            nameof(Title),
            typeof(string),
            typeof(PanelCardView),
            new PropertyMetadata(string.Empty));

    public static readonly DependencyProperty BodyProperty =
        DependencyProperty.Register(
            nameof(Body),
            typeof(object),
            typeof(PanelCardView),
            new PropertyMetadata(null));

    public PanelCardView()
    {
        InitializeComponent();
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
}
