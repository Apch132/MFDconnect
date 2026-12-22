using System.Numerics;
using static System.Math;

namespace MFDConnect.UI.Controls.Avionics.Systems;

// Visual profiles from MFDConnect-V2-Fluids. The simulator does not report a chemical grade.
internal readonly record struct FluidMaterial(float Viscosity, Vector3 Loss, float Index)
{
    internal static readonly FluidMaterial Jet = new(1.55f, new(.115f, .245f, .74f), 1.447f);
    internal static readonly FluidMaterial Avgas = new(.75f, new(1.28f, .54f, .11f), 1.415f);
    internal static readonly FluidMaterial Hydraulic = new(11.1f, new(.75f, 1.68f, .22f), 1.46f);
}

// A fixed-step height field in tank coordinates. Amounts are fractions of capacity,
// including detached liquid. The solver has no path back to the telemetry service.
internal sealed class FluidField(bool hydraulic, int seed)
{
    internal const int Nx = 44, Nz = 22;
    internal const double Step = 1d / 120;
    private const int Count = Nx * Nz;
    internal readonly double Width = hydraulic ? 1.32 : 2.08;
    internal readonly double Depth = hydraulic ? .89 : .96;
    internal readonly double[] Height = new double[Count];
    private readonly double[] _u = new double[Count], _v = new double[Count];
    internal readonly double[] Baffles = hydraulic ? [.5] : [15d / Nx, 29d / Nx];
    internal readonly record struct Drop(Vector3 Position, Vector3 Velocity, float Radius, double Volume, float Age);
    private readonly Drop[] _drops = new Drop[60];
    private int _count;
    private long _state = seed;
    private double _elapsed;
    internal ReadOnlySpan<Drop> Drops => _drops.AsSpan(0, _count);
    internal int Emitted { get; private set; }
    internal int Impacts { get; private set; }
    internal int Returned { get; private set; }
    internal double Amount { get; private set; } = -1;
    internal double Volume => Height.Average() + Airborne();

    private double RandomUnit() => (_state = _state * 16807 % 2147483647) / 2147483647d;

    internal void Reset(double fill)
    {
        Amount = Clamp(fill, 0, 1);
        Array.Fill(Height, Amount);
        Array.Clear(_u);
        Array.Clear(_v);
        _count = Emitted = Impacts = Returned = 0;
        _elapsed = 0;
    }

    internal void Advance(double dt, double fill, Vector3 force, FluidMaterial liquid)
    {
        fill = Clamp(fill, 0, 1);
        if (fill == Amount && fill is 0 or 1) return;
        if (dt is < 0 or > .25 || Abs(fill - Amount) > .12 || fill is 0 or 1)
        {
            Reset(fill);
            return;
        }
        if (Amount != fill)
        {
            Amount = fill;
            if (Airborne() >= fill) _count = 0;
            Balance(fill - Airborne());
        }
        _elapsed += dt;
        while (_elapsed >= Step)
        {
            Move(force, liquid.Viscosity);
            _elapsed -= Step;
        }
    }

    private void Move(Vector3 force, double viscosity)
    {
        double dx = Width / Nx, dz = Depth / Nz;
        var damping = Exp(-Step * (1 + .21 * Sqrt(viscosity)));
        var speed = (hydraulic ? 1.36 : 1.04) * (.33 + .67 * Sqrt(4 * Amount * (1 - Amount)));
        double gain = Step * speed * speed;
        var h = Height;
        for (int z = 0, i = 0; z < Nz; z++)
        for (int x = 0; x < Nx; x++, i++)
        {
            var u = x + 1 == Nx ? 0 : damping * (_u[i] + gain * ((h[i] - h[i + 1]) * force.Y / dx + force.X));
            var v = z + 1 == Nz ? 0 : damping * (_v[i] + gain * ((h[i] - h[i + Nx]) * force.Y / dz + force.Z));
            if (hydraulic ? x == 21 : x is 14 or 28)
                u *= z % 9 is >= 2 and < 7 && h[i] > .16 ? .83 : .23;
            _u[i] = Clamp(u, -1.7, h[i] <= .00001 ? 0 : 1.7);
            _v[i] = Clamp(v, -1.7, h[i] <= .00001 ? 0 : 1.7);
        }

        int cell = -1;
        double peak = 0, spread = 0;
        for (int z = 0, i = 0; z < Nz; z++)
        for (int x = 0; x < Nx; x++, i++)
        {
            var rise = ((x > 0 ? _u[i - 1] : 0) - _u[i]) / dx + ((z > 0 ? _v[i - Nx] : 0) - _v[i]) / dz;
            var surface = h[i] + Step * rise;
            if (surface is < 0 or > 1)
            {
                _u[i] *= .54;
                _v[i] *= .54;
                if (x > 0) _u[i - 1] *= .56;
                if (z > 0) _v[i - Nx] *= .56;
            }
            h[i] = Clamp(surface, 0, 1);
            spread += Abs(h[i] - Amount);
            bool wall = x < 2 || z < 2 || x >= Nx - 2 || z >= Nz - 2 ||
                (hydraulic ? Abs(x - 21) < 2 : Abs(x - 14) < 2 || Abs(x - 28) < 2);
            if (wall && surface is > .095 and < .965 && rise > peak)
            {
                peak = rise;
                cell = i;
            }
        }
        var energy = Max(Abs(force.X), Max(Abs(force.Z), Abs(force.Y - 1)));
        if (cell >= 0 && Amount is > .025 and < .975 && (energy > .105 || spread / Count > .055)
            && peak > 1.2 + viscosity * .072 && _count < _drops.Length &&
            RandomUnit() < Min(1, (peak - 1.1) * .34) * Min(1, (energy + .13) * 1.2) * (.61 - .014 * viscosity))
            Eject(cell, peak);

        MoveDrops(force);
        Balance(Amount - Airborne());
    }

    private void Eject(int cell, double peak)
    {
        double x = (cell % Nx + .5) / Nx, z = (cell / Nx + .5) / Nz;
        var p = new Vector3((float)x, (float)Height[cell], (float)z);
        for (int i = 0; i < Min(4, peak * .84) && _count < _drops.Length; i++)
        {
            double r = .006 + RandomUnit() * .015;
            double volume = 4 * PI / 3 * r * r * r / (Width * Depth);
            var vx = (x > .5 ? -1 : 1) * (.08 + RandomUnit() * .68) / Width;
            var vz = (z > .5 ? -1 : 1) * (.08 + RandomUnit() * .62) / Depth;
            var vy = .6 + RandomUnit() * Min(2.2, peak * .6);
            _drops[_count++] = new(p, new((float)vx, (float)vy, (float)vz), (float)r, volume, 0);
            Emitted++;
        }
    }

    private void Bounce(ref float x, ref float v, float r)
    {
        if (x >= r && x <= 1 - r) return;
        x = Clamp(x, r, 1 - r);
        v *= -.34f;
        Impacts++;
    }

    internal static bool Opening(double y, double z, double depth)
    {
        double dy = (y - Clamp(Round((y - .22) / .3), 0, 2) * .3 - .22) / .115;
        double dz = (Abs(z - .5) - .226) * depth / .132;
        return dy * dy + dz * dz < 1;
    }

    private void MoveDrops(Vector3 force)
    {
        const float dt = (float)Step;
        var acceleration = 7 * new Vector3(force.X / (float)Width, -force.Y, force.Z / (float)Depth);
        for (int i = _count - 1; i >= 0; i--)
        {
            var drop = _drops[i];
            var v = drop.Velocity + acceleration * dt;
            var p = drop.Position + v * dt;
            Bounce(ref p.X, ref v.X, drop.Radius / (float)Width);
            Bounce(ref p.Z, ref v.Z, drop.Radius / (float)Depth);
            foreach (var baffle in Baffles)
            {
                if ((p.X - baffle) * (drop.Position.X - baffle) > 0 || Opening(p.Y, p.Z, Depth)) continue;
                p.X = (float)baffle - Sign(v.X) * .013f;
                v.X *= -.4f;
                Impacts++;
            }
            if (p.Y > 1 - drop.Radius)
            {
                p.Y = 1 - drop.Radius;
                v.Y *= -.32f;
                Impacts++;
            }
            int j = (int)(p.X * Nx) + Nx * (int)(p.Z * Nz);
            if (p.Y <= Height[j] && (v.Y < 0 || drop.Age > .045) || drop.Age > 1.5 || Amount > .997)
            {
                _drops[i] = _drops[--_count];
                Returned++;
                Height[j] = Min(1, Height[j] + drop.Volume * Count);
                var impulse = Min(.05, drop.Radius * Abs(v.Y) * 1.15);
                if (j % Nx < Nx - 1) _u[j] += impulse;
                if (j % Nx > 0) _u[j - 1] -= impulse;
                if (j < Count - Nx) _v[j] += impulse;
                if (j >= Nx) _v[j - Nx] -= impulse;
            }
            else _drops[i] = drop with { Position = p, Velocity = v, Age = drop.Age + dt };
        }
    }

    private double Airborne()
    {
        double sum = 0;
        foreach (var d in Drops) sum += d.Volume;
        return sum;
    }

    // Redistribute the residual in proportion to available headroom (or liquid).
    private void Balance(double target)
    {
        double sum = 0;
        foreach (double h in Height) sum += h;
        double delta = Count * target - sum;
        if (Abs(delta) < 1e-10) return;
        double scale = delta < 0 ? target * Count / sum : Count * (1 - target) / (Count - sum);
        for (int i = 0; i < Count; i++)
            Height[i] = delta < 0 ? Height[i] * scale : 1 - (1 - Height[i]) * scale;
    }
}
