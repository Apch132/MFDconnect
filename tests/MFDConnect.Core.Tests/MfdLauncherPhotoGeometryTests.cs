using MFDConnect.Shared.Models.LayoutBuilder;
using P = MFDConnect.Shared.Models.LayoutBuilder.MfdLauncherPhotoGeometry;
using G = MFDConnect.Shared.Models.LayoutBuilder.MfdBezelGeometry;

namespace MFDConnect.Core.Tests;

public sealed class MfdLauncherPhotoGeometryTests
{
    [Fact]
    public void Photo_keeps_all_physical_HID_routes_and_non_overlapping_labels()
    {
        Assert.Equal(36, P.Buttons.Select(b => b.Hid).Distinct().Count());
        Assert.Equal(G.Buttons.Select(b => (b.Hid, b.Edge, b.Index)),
            P.Buttons.Select(b => (b.Hid, b.Edge, b.Index)));
        Assert.Equal(new P.RectPx(187, 334, 831, 824), P.Screen);
        foreach (var group in P.Buttons.GroupBy(b => b.Edge))
        {
            double previous = 0;
            foreach (var b in group.OrderBy(b => b.Index))
            {
                var span = P.Span(b);
                Assert.InRange(b.Axis - span / 2, previous - 1e-8, P.Pixels);
                previous = b.Axis + span / 2;
                Assert.InRange(previous, 0, P.Pixels);
                Assert.InRange(b.Cap.Left, 0, P.Width - b.Cap.Width);
                Assert.InRange(b.Cap.Top, 0, P.Height - b.Cap.Height);
                Assert.True(b.Horizontal
                    ? b.Cap.Top + b.Cap.Height <= P.Screen.Top || b.Cap.Top >= P.Screen.Top + P.Screen.Height
                    : b.Cap.Left + b.Cap.Width <= P.Screen.Left || b.Cap.Left >= P.Screen.Left + P.Screen.Width);
            }
        }
        // New photo must not silently recalibrate the runtime D1 geometry.
        Assert.Equal(new G.RectMm((254 - 149) * 167d / 721, (297 - 89) * 185d / 798,
            510 * 167d / 721, 511 * 185d / 798), G.Screen);
    }
}
