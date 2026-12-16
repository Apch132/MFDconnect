using MFDConnect.Shared.Models.Builder;

namespace MFDConnect.Shared.Models.LayoutBuilder;

/// <summary>Launcher-only optical projection of the approved owner-photo-derived PNG.
/// Coordinates are pixels, not a physical D1 calibration. Runtime geometry remains unchanged.</summary>
public static class MfdLauncherPhotoGeometry
{
    public const double Width = 1205, Height = 1306;
    public const int Pixels = MfdBezelGeometry.Pixels;

    public readonly record struct RectPx(double Left, double Top, double Width, double Height)
    {
        public double X => Left + Width / 2;
        public double Y => Top + Height / 2;
    }

    public sealed record Button(int Hid, BuilderOsbEdge Edge, int Index, RectPx Cap)
    {
        public bool Horizontal => Edge is BuilderOsbEdge.Top or BuilderOsbEdge.Bottom;
        public double Axis => Horizontal
            ? Pixels * (Cap.X - Screen.Left) / Screen.Width
            : Pixels * (Cap.Y - Screen.Top) / Screen.Height;
    }

    // Transparent screen component, measured at alpha < 128 in the approved PNG.
    public static RectPx Screen { get; } = new(187, 334, 831, 824);
    public static IReadOnlyList<Button> Buttons { get; } = Array.AsReadOnly(new[]
    {
        Key(42,276,207,66,67), Key(41,365,206,35,93), Key(40,425,207,65,67),
        Key(39,510,206,36,93), Key(38,571,208,65,66), Key(37,657,206,36,93),
        Key(36,717,207,65,67), Key(35,804,206,36,93), Key(34,863,208,66,66),
        Key(1,33,458,68,64), Key(2,12,551,106,29), Key(3,34,602,68,64),
        Key(4,12,694,106,29), Key(5,34,745,68,64), Key(6,12,837,106,29),
        Key(7,34,887,69,64), Key(8,12,979,106,29), Key(9,35,1028,68,65),
        Key(31,1105,458,69,64), Key(30,1089,551,105,29), Key(29,1105,602,69,64),
        Key(28,1089,694,105,29), Key(27,1105,745,69,64), Key(26,1089,837,105,29),
        Key(25,1105,887,69,64), Key(24,1089,979,105,29), Key(23,1105,1028,69,65),
        Key(12,291,1214,64,66), Key(13,375,1199,31,96), Key(14,432,1214,63,66),
        Key(15,517,1199,31,96), Key(16,572,1214,64,66), Key(17,658,1199,31,96),
        Key(18,713,1214,64,66), Key(19,801,1199,31,96), Key(20,853,1214,64,66),
    });

    private static Button Key(int hid, double x, double y, double w, double h)
    {
        var physical = MfdBezelGeometry.Buttons.Single(b => b.Hid == hid);
        return new(hid, physical.Edge, physical.Index, new(x, y, w, h));
    }

    public static double Span(Button button) => Buttons
        .Where(b => b.Edge == button.Edge && b.Index != button.Index)
        .Min(b => Math.Abs(b.Axis - button.Axis));
}
