using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Markup;
using MFDConnect.Shared;

namespace MFDConnect.UI.Controls.Containers;

/// <summary>
/// Predictable scroll host (ScrollRegion / ScrollContainer). D1-aware padding; non-touch primary.
/// Presentation only.
/// </summary>
[ContentProperty(Name = nameof(Body))]
public sealed partial class ScrollRegionView : UserControl
{
    public static readonly DependencyProperty BodyProperty =
        DependencyProperty.Register(
            nameof(Body),
            typeof(object),
            typeof(ScrollRegionView),
            new PropertyMetadata(null));

    public ScrollRegionView()
    {
        InitializeComponent();
    }

    public object? Body
    {
        get => GetValue(BodyProperty);
        set => SetValue(BodyProperty, value);
    }

    /// <summary>Doctrine lateral safe inset used as default horizontal padding cue.</summary>
    public static int SafeInsetX => D1Geometry.SafeInsetX;

    /// <summary>Programmatic vertical offset for physical UP/DOWN paging (page VM).</summary>
    public void ScrollToVerticalOffset(double offset)
    {
        Scroller.ChangeView(null, offset, null, disableAnimation: true);
    }

    /// <summary>Current vertical offset.</summary>
    public double VerticalOffset => Scroller.VerticalOffset;
}
