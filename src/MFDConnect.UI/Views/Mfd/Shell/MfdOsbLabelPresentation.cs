using MFDConnect.Shared.Models.Builder;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;

namespace MFDConnect.UI.Views.Mfd.Shell;

/// <summary>Shared flag presentation, in logical 768-square units. Independent of physical button axes.
/// Right/bottom insets are trial values until checked on the mounted D1.</summary>
internal static class MfdOsbLabelPresentation
{
    internal const double TopExtent = 28, BottomExtent = 40, LeftExtent = 76, RightExtent = 84;
    internal const double FontSize = 16;

    internal static double Extent(BuilderOsbEdge edge) => edge switch
    {
        BuilderOsbEdge.Top => TopExtent,
        BuilderOsbEdge.Bottom => BottomExtent,
        BuilderOsbEdge.Left => LeftExtent,
        _ => RightExtent,
    };

    internal static (Border Host, TextBlock Label) Create(BuilderOsbEdge edge)
    {
        var horizontal = edge is BuilderOsbEdge.Top or BuilderOsbEdge.Bottom;
        var label = new TextBlock
        {
            FontSize = FontSize,
            FontWeight = Microsoft.UI.Text.FontWeights.SemiBold,
            TextWrapping = TextWrapping.NoWrap,
            TextTrimming = TextTrimming.None,
            MaxLines = 1,
            IsHitTestVisible = false,
            TextAlignment = horizontal ? TextAlignment.Center :
                edge == BuilderOsbEdge.Left ? TextAlignment.Left : TextAlignment.Right,
        };
        var host = new Border
        {
            Child = new Viewbox { Child = label, MaxHeight = 24, Stretch = Stretch.Uniform,
                StretchDirection = StretchDirection.DownOnly },
            Padding = new Thickness(2, 1, 2, 1),
            IsHitTestVisible = false,
            HorizontalAlignment = horizontal ? HorizontalAlignment.Center :
                edge == BuilderOsbEdge.Left ? HorizontalAlignment.Left : HorizontalAlignment.Right,
            VerticalAlignment = !horizontal ? VerticalAlignment.Center :
                edge == BuilderOsbEdge.Top ? VerticalAlignment.Top : VerticalAlignment.Bottom,
            Margin = edge switch
            {
                BuilderOsbEdge.Top => new Thickness(2, 2, 2, 2),
                BuilderOsbEdge.Bottom => new Thickness(2, 2, 2, 12),
                BuilderOsbEdge.Left => new Thickness(4, 0, 4, 0),
                _ => new Thickness(4, 0, 14, 0),
            },
        };
        return (host, label);
    }
}
