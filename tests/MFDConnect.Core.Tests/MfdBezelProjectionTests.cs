using MFDConnect.Shared.Models.Builder;
using MFDConnect.Shared.Models.LayoutBuilder;
using MFDConnect.Shared.Models.Mfd;
using G = MFDConnect.Shared.Models.LayoutBuilder.MfdBezelGeometry;

namespace MFDConnect.Core.Tests;

public class MfdBezelProjectionTests
{
    [Theory]
    [InlineData(BuilderOsbEdge.Left, 1, 1)]
    [InlineData(BuilderOsbEdge.Right, 31, -1)]
    [InlineData(BuilderOsbEdge.Top, 42, -1)]
    [InlineData(BuilderOsbEdge.Bottom, 12, 1)]
    public void Physical_axes_round_trip_to_reference(BuilderOsbEdge edge, int first, int direction)
    {
        Assert.Equal(36, G.Buttons.Select(b => b.Hid).Distinct().Count());
        double last = 0;
        for (var i = 1; i <= 9; i++)
        {
            var b = G.At(edge, i);
            Assert.Equal(first + (i - 1) * direction, b.Hid);
            Assert.InRange(b.Axis - G.Span(b) / 2, last - 1e-8, G.Pixels);
            last = b.Axis + G.Span(b) / 2;
            Assert.True(last < G.Pixels);
            Assert.True(b.Horizontal ? b.Cap.Y < G.Screen.Top || b.Cap.Y > G.Screen.Top + G.Screen.Height
                : b.Cap.X < G.Screen.Left || b.Cap.X > G.Screen.Left + G.Screen.Width);
            var coordinate = b.Horizontal ? 254 + b.Axis * 510 / 768 : 297 + b.Axis * 511 / 768;
            double[] expected = b.Horizontal ? [334,378,422,466,510,554,598,642,686]
                : [379.5,423.5,467.5,511.5,555.5,599.5,643.5,687.5,731.5];
            Assert.Equal(expected[i-1], coordinate, 6);
        }
    }
}
