using static System.MathF;
using V = System.Numerics.Vector3;

namespace MFDConnect.UI.Controls.Avionics.Systems;

internal sealed partial class FluidCutaway
{
    private static readonly V[] Tint =
    [
        new(.71f,.81f,.9f), new(.17f,.23f,.31f), new(.99f,.65f,.25f),
        new(.32f,.52f,.67f), new(.055f,.084f,.12f), new(.94f,.97f,.99f)
    ];
    private static readonly float[] Specular = [.47f,.65f,.58f,.55f,.65f,.8f];

    private void Face(V a, V b, V c, V d, int material)
    {
        var n = View(V.Normalize(V.Cross(b - a, d - a)));
        if (n.Z < 0) n = -n;
        float diffuse = V.Dot(n, new V(-.25f, .78f, .58f));
        var reflection = Studio(2 * n.Z * n - V.UnitZ);
        var color = Tint[material] * (new V(.515f + .38f * diffuse) + reflection * Specular[material])
            + new V(.32f, .44f, .53f) * Pow(1 - n.Z, 3);
        Vertex Point(V p) => new(Project(p), V.Clamp(color * (.79f + .17f * p.Y + .1f * p.Z), V.Zero, V.One));
        var first = Point(a);
        var last = Point(c);
        Triangle(first, Point(b), last, false);
        Triangle(first, last, Point(d), false);
    }

    private void Box(float x, float y, float z, float w, float h, float depth, int material)
    {
        var p = new V(x - w / 2, y - h / 2, z - depth / 2);
        var u = V.UnitX * w;
        var v = V.UnitY * h;
        var f = V.UnitZ * depth;
        // Bevels catch the strip lights on the long edges of the metal frame.
        float radius = Min(.012f, Min(h, depth) * .23f);
        var lip = V.UnitY * radius;
        var inset = V.UnitZ * radius;
        var front = p + f;
        var top = p + v;
        var edge = front + v;
        Face(front + lip, front + lip + u, edge - lip + u, edge - lip, material);
        Face(top, top + u, edge + u - inset, edge - inset, material);
        Face(edge - inset, edge - inset + u, edge - lip + u, edge - lip, material);
        Face(front + lip, front + lip + u, front - inset + u, front - inset, material);
        if (_side > 0) p += u;
        Face(p, p + f, p + f + v, p + v, material);
    }

    private void Tube(float x, float y, float z, float radius, float length, int material, int axis = 0, int count = 16)
    {
        var dir = axis == 1 ? V.UnitX : axis == 2 ? V.UnitZ : V.UnitY;
        var a = axis == 1 ? V.UnitY : V.UnitX;
        var b = V.Cross(dir, a);
        var end = new V(x, y, z) + dir * (V.Dot(_eye, dir) > 0 ? length / 2 : -length / 2);
        var delta = (V.Dot(_eye, dir) > 0 ? -length : length) * dir;
        var prev = end + a * radius;
        for (int j = 1; j <= count; j++)
        {
            float t = j * Tau / count;
            var next = end + (Cos(t) * a + Sin(t) * b) * radius;
            Face(prev, next, next + delta, prev + delta, material);
            if (radius >= .045f)
            {
                var a0 = V.Lerp(end, prev, .91f);
                var a1 = V.Lerp(end, next, .91f);
                var lift = V.Normalize(-delta) * .004f;
                Face(prev, next, a1 + lift, a0 + lift, material);
            }
            Face(end, prev, next, next, material);
            prev = next;
        }
    }

    // Six openings per rib. Sweep each elliptical lip to the boundary of its cell.
    private void Rib(float x, float d)
    {
        for (int row = 0; row < 3; row++)
        for (int side = -1; side <= 1; side += 2)
        {
            float y = .22f + row * .3f, z = side * d * .226f;
            float top = row == 2 ? .98f : y + .15f, bottom = row == 0 ? 0 : y - .15f;
            for (int j = 0; j < 32; j++)
            {
                (V inner, V outer) Edge(int k)
                {
                    float t = k * (Tau / 32);
                    // Square perimeter parameterization keeps all four corners.
                    float sy = Cos(t), sz = Sin(t), scale = Max(Abs(sy), Abs(sz));
                    var inner = new V(x, y + sy * .115f, z + sz * .132f);
                    var outer = new V(x, (top + bottom) / 2 + sy / scale * (top - bottom) / 2,
                        (side + sz / scale) * d / 4);
                    return (inner, outer);
                }
                var (a, b) = Edge(j);
                var (c, e) = Edge(j + 1);
                var thickness = V.UnitX * (_side * .018f);
                Face(a, b, e, c, 3);
                Face(a + thickness, b + thickness, e + thickness, c + thickness, 3);
                Face(a, a + thickness, c + thickness, c, 1);
            }
        }
        foreach (float z in new[] { -.5f * d + .016f, .5f * d - .016f })
            Box(x, .5f, z, .044f, .98f, .022f, 0);
        Box(x, .987f, 0, .049f, .036f, d, 0);
        Box(x, 1.005f, 0, .042f, .006f, d, 5);
    }

    private void Hardware(FluidField field, bool hydraulic)
    {
        float w = _width, d = _depth, t = w / 2, n = d / 2;
        Box(0, .5f, -n - .025f, w, .999f, .045f, 0);
        Box(0, -.024f, 0, w, .05f, d, 1);
        for (int j = 0; j < 8; j++)
        {
            float x = w * (j - 3.5f) / 8;
            Box(x, .5f, -n + .004f, .026f, .95f, .021f, 3);
            foreach (float y in new[] { .12f, .87f }) Tube(x, y, -n + .018f, .013f, .014f, 5, 2, 6);
        }
        foreach (float y in new[] { .15f, .84f })
        {
            Tube(0, y, -n + .052f, .024f, w, 1, 1);
            foreach (float x in new[] { -.38f, -.16f, .16f, .38f }) Tube(x * w, y, -n + .052f, .033f, .035f, 2, 1);
        }
        foreach (int side in new[] { -1, 1 })
        {
            float x = side * (t + .014f);
            foreach (float z in new[] { -n, n })
            {
                Box(x, .5f, z, .052f, 1.05f, .06f, 0);
                Box(x, .5f, z, .018f, .98f, .07f, 3);
                Box(x + .018f, .5f, z + .032f, .006f, .97f, .01f, 5);
                foreach (float y in new[] { .08f, .17f, .84f, .93f }) Tube(x, y, z + .035f, .015f, .015f, 1, 2, 6);
            }
            foreach (float y in new[] { 0f, 1f })
            {
                Box(x, y, 0, .07f, .076f, d + .08f, 1);
                Box(x, y + .008f, 0, .074f, .022f, d + .09f, 5);
                Box(x - .026f, y + .038f, 0, .006f, .004f, d + .07f, 0);
            }
            foreach (float z in new[] { -.35f * d, .35f * d })
            {
                Tube(x, .5f, z, .014f, 1, 5);
                Tube(x, .08f, z, .026f, .08f, 2);
            }
            foreach (float y in new[] { .06f, .94f }) Box(side * t, y, 0, .028f, .032f, d, 2);
            x = side * .39f * w;
            Tube(x, .51f, -.14f, .019f, .96f, 0);
            foreach (float y in new[] { .09f, .13f, .8f, .93f }) Tube(x, y, -.14f, .035f, .041f, 2);
            Tube(x, .058f, -.14f, .092f, .084f, 1);
            foreach (float y in new[] { .033f, .065f, .091f }) Tube(x, y, -.14f, .096f, .008f, 5);
            Tube(x, 1.027f, -.14f, .092f, .046f, 0);
            Tube(x, 1.065f, -.14f, .056f, .042f, 2, 0, 8);
        }
        foreach (float y in new[] { 0f, 1f })
        foreach (float z in new[] { -n, n })
        {
            Box(0, y, z, w + .095f, .065f, .065f, 1);
            Box(0, y + .014f, z + .03f, w + .08f, .012f, .014f, 0);
            Box(0, y + .033f, z + .016f, w + .065f, .003f, .006f, 0);
            for (int j = 0; j <= 10; j++) Tube((j / 10f - .5f) * w, y - .009f, z + .038f, .011f, .012f, 5, 2, 6);
        }
        foreach (var baffle in field.Baffles) Rib(((float)baffle - .5f) * w, d);
        if (hydraulic)
        {
            const float x = -.22f, z = .11f;
            Tube(x, .74f, z, .046f, .61f, 1);
            Tube(x, .98f, z, .106f, .065f, 2, 0, 8);
            Tube(x, 1.034f, z, .087f, .055f, 0, 0, 12);
            foreach (float y in new[] { .5f, .55f, .88f }) Tube(x, y, z, .067f, .024f, 5);
            Tube(x, .33f, z, .117f, .34f, 4);
            for (int j = 0; j < 15; j++) Tube(x, .178f + .022f * j, z, .122f, .009f, j % 3 == 0 ? 2 : 0);
            for (int j = 0; j < 10; j++) Tube(x + .117f * Cos(j * Tau / 10), .34f, z + .117f * Sin(j * Tau / 10), .008f, .34f, 1);
            Tube(.23f, .12f, .15f, .115f, .049f, 0);
            Tube(.23f, .16f, .15f, .082f, .051f, 2, 0, 8);
            for (int j = 0; j < 13; j++) Tube(.23f, .18f + j * .013f, .15f, .072f, .009f, 3);
            foreach (float y in new[] { .22f, .8f }) Box(t - .125f, y, n + .016f, .19f, .014f, .013f, 2);
        }
        else
        {
            for (int j = -1; j <= 1; j++)
            {
                float x = j * .68f;
                Tube(x, .045f, .18f, .115f, .044f, 0);
                Tube(x, .072f, .18f, .079f, .019f, 1);
                Tube(x, .09f, .18f, .029f, .026f, 2, 0, 6);
                for (int k = 0; k < 6; k++)
                    Tube(x + .091f * Cos(k * PI / 3), .071f, .18f + .091f * Sin(k * PI / 3), .009f, .013f, 5, 0, 6);
            }
        }
        for (int j = 0; j < 21; j++) Box(-t + .062f, .075f + .042f * j, n + .015f, j % 5 == 0 ? .092f : .046f, .007f, .012f, 5);
    }
}
