using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Markup;
using MFDConnect.Shared;

namespace MFDConnect.UI.Controls.Layout;

/// <summary>
/// D1 physical frame host: hidden band + 768×768 visible viewport at y=256.
/// Safe padding uses the doctrine lateral guide. Presentation only.
/// </summary>
[ContentProperty(Name = nameof(Body))]
public sealed partial class MfdContentFrameView : UserControl
{
    public static readonly DependencyProperty BodyProperty =
        DependencyProperty.Register(
            nameof(Body),
            typeof(object),
            typeof(MfdContentFrameView),
            new PropertyMetadata(null));

    public MfdContentFrameView()
    {
        InitializeComponent();
        Width = D1Geometry.PhysicalWidth;
        Height = D1Geometry.PhysicalHeight;
        VisibleViewport.Margin = new Thickness(0, D1Geometry.VisibleOffsetY, 0, 0);
        VisibleViewport.Width = D1Geometry.VisibleWidth;
        VisibleViewport.Height = D1Geometry.VisibleHeight;
    }

    public object? Body
    {
        get => GetValue(BodyProperty);
        set => SetValue(BodyProperty, value);
    }

    /// <summary>Doctrine-aligned visible offset (y).</summary>
    public static int VisibleOffsetY => D1Geometry.VisibleOffsetY;

    /// <summary>Doctrine-aligned visible size (square).</summary>
    public static int VisibleSize => D1Geometry.VisibleHeight;

    /// <summary>Doctrine-aligned lateral safe inset.</summary>
    public static int SafeInsetX => D1Geometry.SafeInsetX;
}
