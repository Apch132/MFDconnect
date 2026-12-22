using System.Numerics;
using static System.MathF;
using V = System.Numerics.Vector3;

namespace MFDConnect.UI.Controls.Avionics.Systems;

// Small orthographic depth buffer. Static hardware is rasterized once per view;
// only the liquid mesh, optical pass and spray change between frames.
internal sealed partial class FluidCutaway
{
    private readonly int _w, _h;
    private readonly float _width, _depth, _scale;
    private readonly V _right, _up, _eye;
    private readonly V[] _solid;
    private readonly float[] _z, _wet;
    private readonly V[] _normals;
    private readonly record struct Vertex(V P, V N);
    private const int X = FluidField.Nx * 2, Z = FluidField.Nz * 2;
    private readonly Vertex[] _surface = new Vertex[(X + 1) * (Z + 1)];
    private readonly float[] _height = new float[(X + 1) * (Z + 1)];
    private readonly V[] _transmission = new V[1025];
    private FluidMaterial _material;
    private readonly V _frontNormal, _sideNormal;
    private readonly float _side;

    internal FluidCutaway(FluidField field, bool hydraulic, bool mirror, int w, int h)
    {
        _w = w;
        _h = h;
        _width = (float)field.Width;
        _depth = (float)field.Depth;
        _solid = new V[w * h];
        _z = new float[w * h];
        _wet = new float[w * h];
        _normals = new V[w * h];
        Array.Fill(_z, -10);
        const float angle = 19 * PI / 180;
        float c = Cos(angle), s = Sin(angle);
        _side = mirror ? 1 : -1;
        _right = new(c, 0, -s * _side);
        _eye = new(s * _side * c, s, c * c);
        _up = V.Cross(_eye, _right);
        _frontNormal = View(V.UnitZ);
        _sideNormal = View(V.UnitX * _side);
        _scale = Min(w / (_width * c + _depth * s + .2f),
            h / (c + (_depth * c + _width * s) * s + .205f));
        Hardware(field, hydraulic);
        uint grain = 101;
        for (int i = 0; i < _solid.Length; i++)
        {
            grain = unchecked(1664525u * grain + 1013904223);
            _solid[i] *= .966f + (grain >> 24) * .000265f;
        }
    }

    private V View(V p) => new(V.Dot(_right, p), V.Dot(_up, p), V.Dot(_eye, p));
    private V Project(V world)
    {
        var p = View(world - new V(0, .5f, 0));
        return new(_w * .5f + _scale * p.X, _h * .5f - _scale * p.Y, p.Z);
    }

    private static float Sat(float a) => Math.Clamp(a, 0, 1);
    private static float Square(float x) => x * x;
    private static float Band(float x) => Abs(x) > 10 ? 0 : Exp(-Abs(x));
    private static V Studio(V r)
    {
        float t = Sat((r.Y + .55f) / 1.55f);
        return V.Lerp(new(.045f, .07f, .115f), new(.59f, .72f, .84f), t * t * (3 - 2 * t))
            + new V(1, .945f, .84f) * (2.7f * Band((r.Y - .67f - r.X * .21f) * 36))
            + new V(.64f, .86f, 1) * (1.25f * Band((r.Y + .26f + r.X * .38f) * 65))
            + new V(.77f, .87f, 1) * (2.2f * Band((r.X - .39f + r.Z * .3f) * 22))
            + new V(.85f, .96f, 1) * (2.8f * Band((r.X + .7f + r.Y * .32f) * 66));
    }

    // Vertex attributes are either a solid colour or a liquid normal.
    private void Triangle(Vertex a, Vertex b, Vertex c, bool liquid)
    {
        V u = b.P - a.P, v = c.P - a.P;
        float det = u.X * v.Y - u.Y * v.X;
        if (Abs(det) < .00001f) return;
        int x0 = Math.Max(0, (int)Min(a.P.X, Min(b.P.X, c.P.X)));
        int x1 = Math.Min(_w - 1, (int)Max(a.P.X, Max(b.P.X, c.P.X)));
        int y0 = Math.Max(0, (int)Min(a.P.Y, Min(b.P.Y, c.P.Y)));
        int y1 = Math.Min(_h - 1, (int)Max(a.P.Y, Max(b.P.Y, c.P.Y)));
        float dx = v.Y / det, dy = -u.Y / det;
        var depth = liquid ? _wet : _z;
        var attr = liquid ? _normals : _solid;
        for (int y = y0; y <= y1; y++)
        {
            float s = (x0 + .5f - a.P.X) * dx - (y + .5f - a.P.Y) * v.X / det;
            float t = (x0 + .5f - a.P.X) * dy + (y + .5f - a.P.Y) * u.X / det;
            for (int x = x0, i = y * _w + x; x <= x1; x++, i++, s += dx, t += dy)
            {
                if (s < -.0001f || t < -.0001f || s + t > 1.0001f) continue;
                float z = a.P.Z + s * u.Z + t * v.Z;
                if (z <= depth[i]) continue;
                depth[i] = z;
                attr[i] = a.N + (b.N - a.N) * s + (c.N - a.N) * t;
            }
        }
    }

    private void Skirt(Vertex a, Vertex b, float ha, float hb, V normal)
    {
        var y = new V(0, _scale * _up.Y, -_eye.Y);
        var c = new Vertex(a.P + y * ha, normal);
        var d = new Vertex(b.P + y * hb, normal);
        a = new(a.P, normal);
        b = new(b.P, normal);
        Triangle(a, b, d, true);
        Triangle(a, c, d, true);
    }

    private void Mesh(double[] h)
    {
        const int stride = X + 1, n = FluidField.Nx;
        float dx = _width / X, dz = _depth / Z;
        for (int z = 0, i = 0; z <= Z; z++)
        for (int x = 0; x <= X; x++, i++)
        {
            float a = Math.Clamp(x * .5f - .5f, 0, n - 1.001f);
            float b = Math.Clamp(z * .5f - .5f, 0, FluidField.Nz - 1.001f);
            int k = (int)a + (int)b * n;
            a -= (int)a;
            b -= (int)b;
            float f = (float)((1 - b) * (h[k] * (1 - a) + h[k + 1] * a)
                + b * (h[k + n] * (1 - a) + h[k + n + 1] * a));
            float edge = Min(Min(x, X - x) * dx, Min(z, Z - z) * dz);
            _height[i] = Sat(f + .019f * Band(edge * 80) * Sat(f * 25));
        }
        for (int z = 0, i = 0; z <= Z; z++)
        for (int x = 0; x <= X; x++, i++)
        {
            float slopeX = (_height[x == 0 ? i : i - 1] - _height[x == X ? i : i + 1]) / (2 * dx);
            float slopeZ = (_height[z == 0 ? i : i - stride] - _height[z == Z ? i : i + stride]) / (2 * dz);
            var p = Project(new((x - X / 2) * dx, _height[i], (z - Z / 2) * dz));
            var a = _surface[i] = new(p, View(V.Normalize(new(slopeX, 1, slopeZ))));
            if (x != 0 && z != 0)
            {
                var opposite = _surface[i - stride - 1];
                Triangle(a, opposite, _surface[i - 1], true);
                Triangle(a, opposite, _surface[i - stride], true);
            }
            if (z == Z && x > 0) Skirt(a, _surface[i - 1], _height[i], _height[i - 1], _frontNormal);
            if (x == (_side > 0 ? X : 0) && z > 0)
                Skirt(a, _surface[i - stride], _height[i], _height[i - stride], _sideNormal);
        }
    }

    private void Spray(FluidField field)
    {
        foreach (var drop in field.Drops)
        {
            var p = Project((drop.Position - new V(.5f, 0, .5f)) * new V(_width, 1, _depth));
            float stretch = 1 + Abs(drop.Velocity.Y) * .28f;
            float rx = Max(.8f, drop.Radius * _scale / Sqrt(stretch)), ry = rx * stretch;
            for (int y = Math.Max(0, (int)(p.Y - ry)); y <= Min(_h - 1, p.Y + ry); y++)
            for (int x = Math.Max(0, (int)(p.X - rx)); x <= Min(_w - 1, p.X + rx); x++)
            {
                float a = (x + .5f - p.X) / rx, b = (p.Y - y - .5f) / ry, r = a * a + b * b;
                if (r >= 1) continue;
                int i = y * _w + x;
                float z = p.Z + drop.Radius * Sqrt(1 - r);
                if (z <= _wet[i]) continue;
                _wet[i] = z;
                // Encode the spray material by the length of the normal.
                _normals[i] = new V(a, b, Sqrt(1 - r)) * 2;
            }
        }
    }

    private readonly record struct Optics(V Reflection, V T, float Fresnel, float Glint);
    private Optics Light(V n)
    {
        if (n.Z < 0) n = -n;
        V r = 2 * n.Z * n - V.UnitZ;
        float eta = 1 / _material.Index;
        float f = Square((1 - eta) / (1 + eta));
        var t = (eta * n.Z - Sqrt(1 - eta * eta * (1 - n.Z * n.Z))) * n - eta * V.UnitZ;
        float glint = Sat(V.Dot(r, new V(-.4f, .75f, -.53f)));
        glint = Square(Square(Square(Square(Square(Square(glint))))));
        return new(Studio(r), t, Min(.85f, f + (1 - f) * Square(Square(1 - n.Z)) + .07f), glint);
    }

    private static int Pack(V c)
    {
        c = V.Clamp(c, V.Zero, V.One) * 255;
        return unchecked((int)0xff000000) | ((int)c.X << 16) | ((int)c.Y << 8) | (int)c.Z;
    }

    internal void Render(int[] target, int cx, int cy, FluidField field, FluidMaterial liquid)
    {
        if (_material != liquid)
        {
            _material = liquid;
            for (int i = 0; i <= 1024; i++)
            {
                var a = -liquid.Loss * (.045f + i * (2.4f * 1.32f / 1024));
                _transmission[i] = new(Exp(a.X), Exp(a.Y), Exp(a.Z));
            }
        }
        Array.Copy(_z, _wet, _z.Length);
        if (field.Amount > .00001) Mesh(field.Height);
        Spray(field);
        var front = Light(_frontNormal);
        var side = Light(_sideNormal);
        for (int y = 0, i = 0; y < _h; y++)
        {
            int dst = (cy - _h / 2 + y) * 768 + cx - _w / 2;
            for (int x = 0; x < _w; x++, i++, dst++)
            {
                float len = _wet[i] - _z[i];
                if (_z[i] < -9 && len <= 0) continue;
                var c = _solid[i];
                if (len > .0002f)
                {
                    var n = _normals[i];
                    bool drop = n.LengthSquared() > 2;
                    bool panel = n == _frontNormal || n == _sideNormal;
                    if (!panel) n = V.Normalize(n);
                    var optics = panel ? (n == _frontNormal ? front : side) : Light(n);
                    float offset = .42f * _scale * Min(1.3f, len);
                    int sx = (int)(x + .5f + optics.T.X * offset), sy = (int)(y + .5f - optics.T.Y * offset);
                    if ((uint)sx < _w && (uint)sy < _h && _wet[i] - _z[sy * _w + sx] is > .001f and < 2.65f)
                        c = _solid[sy * _w + sx];
                    var tr = _transmission[(int)(Min(2.4f, len / Max(.4f, -optics.T.Z)) * (1024 / 2.4f))];
                    if (drop)
                        c = V.Lerp(c, _transmission[131], .27f) + optics.Reflection * .36f + new V(.38f * Square(1 - n.Z));
                    else
                    {
                        var body = (new V(.13f) + c * .85f) * tr + .23f * V.SquareRoot(tr) * (V.One - tr)
                            + tr * (.09f * Square(Max(0, n.Y)));
                        c = V.Lerp(body, optics.Reflection, optics.Fresnel) + new V(optics.Glint * .65f)
                            + .31f * V.Max(V.Zero, optics.Reflection - new V(.85f));
                    }
                }
                // Grazing glass reflections depend on the face orientation and
                // tank coordinates, so the two sides are optically distinct.
                float glass = .026f;
                if (_normals[i] == _sideNormal && len > .0002f) glass += .054f;
                float stripe = (x - _w * .5f) * .5f / _scale + (y - _h * .5f) * .32f / _scale;
                glass += .036f * Sat((stripe - .28f) * 18) * Sat((.48f - stripe) * 14);
                target[dst] = Pack(V.Lerp(c, new(.63f, .82f, 1), glass));
            }
        }
    }
}
