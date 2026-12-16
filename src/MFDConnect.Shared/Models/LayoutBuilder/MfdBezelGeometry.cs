using MFDConnect.Shared.Models.Builder;
using MFDConnect.Shared.Models.Mfd;

namespace MFDConnect.Shared.Models.LayoutBuilder;

/// <summary>Front view, millimetres from the outer top left, X right and Y down.
/// Only the outer dimensions are dimensioned (MFD1 manual v1.4 p.5).
/// Opening and caps are historical optical estimates retained for the runtime D1 geometry; the Launcher photo uses MfdLauncherPhotoGeometry.
/// Replace the optical survey with mounted D1 measurements here, never in the views.</summary>
public static class MfdBezelGeometry
{
    public const double Width = 167, Height = 185;
    public const int Pixels = 768;
    public const bool IsPhysicallyCalibrated = false;
    public const double PhotoLeft = 149, PhotoTop = 89, PhotoWidth = 721, PhotoHeight = 798;

    public readonly record struct RectMm(double Left, double Top, double Width, double Height)
    {
        public double X => Left + Width / 2;
        public double Y => Top + Height / 2;
    }

    public sealed record Button(int Hid, BuilderOsbEdge Edge, int Index, RectMm Cap)
    {
        public bool Horizontal => Edge is BuilderOsbEdge.Top or BuilderOsbEdge.Bottom;
        public double Axis => Horizontal
            ? Pixels * (Cap.X - Screen.Left) / Screen.Width
            : Pixels * (Cap.Y - Screen.Top) / Screen.Height;
    }

    private static RectMm Survey(double left, double top, double w, double h) =>
        new((left - PhotoLeft) * Width / PhotoWidth, (top - PhotoTop) * Height / PhotoHeight,
            w * Width / PhotoWidth, h * Height / PhotoHeight);

    public static RectMm Screen { get; } = Survey(254, 297, 510, 511);
    public static IReadOnlyList<Button> Buttons { get; } = Array.AsReadOnly(new[]
    {
        // Independent cap bounds in source pixels, including narrow interleaved keys.
        Key(42,314,208,40,40), Key(41,369,208,18,53), Key(40,402,208,40,40),
        Key(39,457,208,18,53), Key(38,490,208,40,40), Key(37,545,208,18,53),
        Key(36,578,208,40,40), Key(35,633,208,18,53), Key(34,666,208,40,40),
        Key(1,162,360,40,39), Key(2,162,415,48,17), Key(3,162,448,40,39),
        Key(4,162,503,48,17), Key(5,162,536,40,39), Key(6,162,591,48,17),
        Key(7,162,624,40,39), Key(8,162,679,48,17), Key(9,162,712,40,39),
        Key(31,817,360,40,39), Key(30,810,415,48,17), Key(29,817,448,40,39),
        Key(28,810,503,48,17), Key(27,817,536,40,39), Key(26,810,591,48,17),
        Key(25,817,624,40,39), Key(24,810,679,48,17), Key(23,817,712,40,39),
        Key(12,314,834,40,40), Key(13,369,826,18,48), Key(14,402,834,40,40),
        Key(15,457,826,18,48), Key(16,490,834,40,40), Key(17,545,826,18,48),
        Key(18,578,834,40,40), Key(19,633,826,18,48), Key(20,666,834,40,40),
    });

    private static Button Key(int hid, double x, double y, double w, double h)
    {
        if (!MfdModuleNavigationRules.TryMapPhysicalToOsb(CarrierAceHidLayout.ToPhysicalInputId(hid),
                out var edge, out var index))
            throw new InvalidOperationException($"Invalid OSB HID {hid}");
        return new(hid, edge, index, Survey(x, y, w, h));
    }

    public static Button At(BuilderOsbEdge edge, int index) =>
        Buttons.Single(b => b.Edge == edge && b.Index == index);

    // Symmetric cell around the projected axis, bounded by the closest neighbour.
    public static double Span(Button button) =>
        Buttons.Where(b => b.Edge == button.Edge && b.Index != button.Index)
            .Min(b => Math.Abs(b.Axis - button.Axis));
}
