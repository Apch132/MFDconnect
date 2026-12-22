using System.IO.Compression;
using System.Runtime.InteropServices;
using static System.Math;

namespace MFDConnect.UI.Controls.Avionics.Systems;

internal sealed partial class FluidPanel
{
    internal readonly int[] Pixels = new int[768 * 768];
    private const int White = 0xf2f7ff, Muted = 0xa6bfd2, Cyan = 0x6be4ff,
        Green = 0x60ffb9, Amber = 0xffc777, Violet = 0xcb9dfa, Rule = 0x35526b;
    private static readonly int[] Background = Backdrop();
    private static readonly int[] Parts = LoadParts();

    // Pump, valve and fan artwork from the supplied fluid study, 100 x 74 BGRA each.
    private static int[] LoadParts()
    {
        using var resource = typeof(FluidPanel).Assembly.GetManifestResourceStream("MFDConnect.Fluids.Fittings")
            ?? throw new InvalidOperationException("Missing fluid fittings");
        using var stream = new GZipStream(resource, CompressionMode.Decompress);
        var parts = new int[100 * 74 * 3];
        stream.ReadExactly(MemoryMarshal.AsBytes(parts.AsSpan()));
        return parts;
    }

    private static int Blend(int a, int b, double t)
    {
        int Channel(int shift) => (int)(((a >> shift) & 255) * (1 - t) + ((b >> shift) & 255) * t + .5);
        return (Channel(16) << 16) | (Channel(8) << 8) | Channel(0);
    }

    private static int[] Backdrop()
    {
        var bitmap = new int[768 * 768];
        for (int y = 0; y < 768; y++)
        {
            int fill = y < 37 || y >= 729 ? 0x030912 :
                y <= 384 ? Blend(0x102437, 0x040f1b, y / 384d) : Blend(0x040f1b, 0x081521, (y - 384) / 384d);
            Array.Fill(bitmap, fill | (255 << 24), 768 * y, 768);
            if (y is 95 or 96 or 666 or 667) Array.Fill(bitmap, Rule | (255 << 24), y * 768 + 74, 620);
        }
        return bitmap;
    }

    private void Dot(int x, int y, int rgb, double alpha = 1)
    {
        if ((uint)x >= 768 || (uint)y >= 768 || alpha <= 0) return;
        ref var p = ref Pixels[y * 768 + x];
        p = (alpha >= 1 ? rgb : Blend(p, rgb, alpha)) | (255 << 24);
    }

    private void Part(int id, int x, int y, int width, double angle = 0)
    {
        double c = 100d / width * Cos(angle), s = 100d / width * Sin(angle);
        int height = angle == 0 ? (int)Ceiling(width * .37) : width / 2;
        for (int dy = -height; dy <= height; dy++)
        for (int dx = -width / 2; dx <= width / 2; dx++)
        {
            int u = (int)(50 + dx * c + dy * s), v = (int)(37 + dy * c - dx * s);
            if ((uint)u >= 100 || (uint)v >= 74) continue;
            int color = Parts[id * 7400 + v * 100 + u];
            Dot(x + dx, y + dy, color, (color >>> 24) / 255d);
        }
    }

    private void Disc(int x, int y, int radius, int color)
    {
        for (int j = -radius; j <= radius; j++)
        for (int i = -radius; i <= radius; i++)
            Dot(x + i, y + j, color, radius + .5 - Sqrt(i * i + j * j));
    }

    // Neutral lines describe the schematic. Directional marks require measured flow.
    private void Pipe(int x, int y, int endX, int endY, double? flow = null, int tint = Green)
    {
        int length = Max(Abs(endX - x), Abs(endY - y)), dx = Sign(endX - x), dy = Sign(endY - y);
        double speed = Clamp((flow ?? 0) * .1, 16, 110);
        for (int j = -6; j <= 6; j++)
        {
            int baseColor = Abs(j) switch
            {
                6 => 0x020a11, 5 => 0x516579, 4 => 0x9dacb8, 3 => 0x243342,
                _ => flow > 0 ? Blend(0x243342, tint, .41) : 0x18232e
            };
            for (int i = 0; i <= length; i++)
            {
                bool pulse = flow > 0 && Abs(j) <= 1 && Abs(IEEERemainder(i - _clock * speed, 24)) < 3.5;
                Dot(x + dx * i + dy * j, y + dy * i + dx * j, pulse ? tint : baseColor);
            }
        }
    }

    private void Pump(int x, int y, bool? on, bool spinning)
    {
        Part(0, x, y, 93);
        Disc(x + 24, y + 6, 6, Muted);
        Disc(x + 24, y + 6, 5, 0x04101c);
        for (int i = 0; i < 4; i++)
        {
            double a = i * PI / 2 + (spinning ? _clock * 14 : 0);
            for (int r = 0; r <= 3; r++)
                Disc(x + 24 + (int)Round(Cos(a) * r), y + 6 + (int)Round(Sin(a) * r), 1, on == true ? Green : Muted);
        }
    }

    private void RuleAt(int x, int y, int width) => Array.Fill(Pixels, Rule | (255 << 24), y * 768 + x, width);

    private void Coupling(int x, int y)
    {
        Disc(x, y, 8, 0x020912);
        Disc(x, y, 7, 0x97afc2);
        Disc(x, y, 5, 0x344c61);
        Disc(x, y, 3, 0x162432);
        Dot(x - 3, y - 4, White);
    }

    private void PressurePort(int x, int y, double? pressure)
    {
        for (int i = -29; i <= 29; i++)
        {
            int color = Blend(0x243849, 0xc3deee, Pow(Max(0, 1 - Abs(i + 10) / 34d), 2));
            for (int j = -11; j <= 10; j++)
            {
                int metal = j is -11 or 10 ? 0x95acbf : j is -10 or 9 ? 0x233440 : color;
                if (Abs(i) < 23 && Abs(j) < 6)
                    metal = Blend(0x101b2c, pressure > 0 ? Violet : Muted, .25 + .65 * (5 - Abs(j + 1)) / 6);
                Dot(x + i, y + j, metal);
            }
        }
    }

    private void Gauge(int x, int y, double? level, int tint)
    {
        for (int j = 0; j < 104; j++)
        for (int i = -23; i <= 23; i++)
        {
            double shine = Pow(Max(0, 1 - Abs(i + 8) / 20d), 1.7);
            int color = Blend(0x25394b, 0xc3deee, shine);
            if (j is > 6 and < 97 && Abs(i) < 17)
                color = level is double p && (97 - j) <= 90 * p
                    ? Blend(0x20172e, tint, .25 + .75 * shine) : Blend(0x122333, 0x56687c, shine);
            Dot(x + i, y + j, color);
        }
        for (int k = 0; k <= 10; k++)
            for (int j = 0; j < (k % 5 == 0 ? 9 : 5); j++) Dot(x - 15 + j, y + 7 + k * 9, White);
    }
}
