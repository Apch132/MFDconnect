using MFDConnect.UI.Controls.Avionics.Systems;
using MFDConnect.Shared.Presentation;
using System.Diagnostics;
using System.Numerics;
using static System.Math;

// No simulator, UI, network or production data injection. Uses the exact C#
// renderer sources and embedded fittings referenced by the Windows application.
static void Check(bool ok, string detail)
{
    if (!ok) throw new InvalidOperationException(detail);
}

static Vector3 Turbulence(double t)
{
    double u = Min(1, 2 * t) * Clamp((8 - t) * 1.25, 0, 1);
    double a = .93 * u, bank = u * 17 * Sin(t * 3.1) * PI / 180, pitch = u * 12 * Cos(t * 3.7) * PI / 180;
    return new((float)(Sin(bank) * Cos(pitch) + a * (.44 * Sin(t * 5.7) + .39 * Sin(t * 12.7) + .18 * Cos(t * 19))),
        (float)(Cos(bank) * Cos(pitch) + a * (.47 * Sin(t * 9.1) + .26 * Sin(t * 17.3))),
        (float)(Sin(pitch) + a * (.34 * Cos(t * 7.7) + .22 * Sin(t * 15.3))));
}

foreach (bool hyd in new[] { false, true })
{
    string name = hyd ? "HYD" : "FUEL";
    var material = hyd ? FluidMaterial.Hydraulic : FluidMaterial.Jet;
    var field = new FluidField(hyd, 101);
    double error = 0;
    foreach (double level in new[] { 0, .01, .025, .448, .5, .69, .975, .99, 1 })
    {
        field.Reset(level);
        for (int i = 1; i <= 16 * 120; i++)
        {
            field.Advance(FluidField.Step, level, Turbulence(i / 120d), material);
            error = Max(error, Abs(field.Volume - level));
            Check(field.Height.All(v => v is >= 0 and <= 1), "surface outside tank");
            foreach (var drop in field.Drops)
                Check(drop.Position is { X: >= 0 and <= 1, Y: >= 0 and <= 1, Z: >= 0 and <= 1 }, "spray outside tank");
        }
        Check(error < 1e-9, "volume drift");
        Check(field.Drops.Length == 0 && field.Emitted == field.Returned, "lost spray");
        if (level is <= .025 or >= .975) Check(field.Emitted == 0, "near-empty/full spray");
        else
        {
            Check(field.Emitted > 0 && field.Impacts > 0, "missing spray");
            Console.WriteLine($"{name} {level:P1}: emitted {field.Emitted}, impacts {field.Impacts}, returned {field.Returned}");
        }
    }
    Console.WriteLine($"{name}: max volume error {error:E3}");
    field.Reset(.5);
    for (int i = 0; i < 240; i++) field.Advance(1d / 30, .5, Vector3.UnitY, material);
    Check(field.Emitted == 0 && field.Height.All(v => v == .5), "non-stationary rest");
    for (int i = 0; i < 200; i++)
    {
        double fill = .5 + Sin(i / 30d) * .15;
        field.Advance(1d / 30, fill, Turbulence(i / 30d), material);
        Check(Abs(fill - field.Volume) < 1e-9, "telemetry quantity changed");
    }
    field.Advance(1, .6, Vector3.UnitY, material);
    Check(field.Height.All(v => v == .6) && field.Drops.Length == 0, "reset after pause");

    var sample = new FluidSample
    {
        Aircraft = name, Stamp = DateTimeOffset.UnixEpoch, Reservoir = .99, PressurePsf = 0, HydraulicSwitch = false,
        Left = new(.615, 349.3), Right = new(.445, 252.7), Center = new(0, 0), Total = new(.53, 602),
        Engines = 2, First = new(2028, 2000), Second = new(2028, 2000), Rate = 4056, Pump = true, Crossfeed = 0
    };
    var panel = new FluidPanel(hyd);
    SystemsDisplayRow[] rows = [new("TOTAL FLOW", "4056.0 lb/h", true), new("CIRCUITS", "1", true)];
    var frame = new FluidPage("OVERVIEW", "Connected", "Available", rows, sample, 0);
    foreach (var section in hyd ? new[] { "OVERVIEW", "CIRCUITS", "STATUS" } :
        new[] { "OVERVIEW", "FLOW", "TANKS", "RANGE", "STATUS" })
    {
        panel.Render(frame with { Section = section });
        Check(panel.Pixels.All(c => (c >>> 24) == 255), "transparent image");
        Check(panel.Labels.Any(c => c.Text == section), "missing section");
    }
    panel.Render(frame with { Sample = null });
    Check(panel.Labels.Any(c => c.Text == "DATA UNAVAILABLE"), "stale output");
    panel.Render(frame with { Sample = sample with { Left = default, Right = default, Total = new(25.8 / 57.6, 25.8) } });
    Check(panel.Labels.Any(c => c.Text.Contains(hyd ? "99.0 %" : "44.8 %")), "incorrect fill");
}

var motion = new FluidMotion();
for (int i = 0; i < 120; i++)
{
    double heading = (359 + i * .05 * Tan(PI / 6) * 9.80665 / (.514444 * 120) * 180 / PI) % 360;
    var f = motion.Read(new FluidSample { Bank = 30, Heading = heading, Speed = 120, Stamp = DateTimeOffset.UnixEpoch.AddSeconds(i * .05) }, i == 0);
    if (i > 30) Check(Abs(f.X) < .001, "coordinated turn");
}

static void Benchmark(bool hydraulic)
{
    var panel = new FluidPanel(hydraulic);
    var sample = new FluidSample
    {
        Left = new(.615, 180), Right = new(.445, 130), Reservoir = .69, Total = new(.53, 310),
        Engines = 2, Rate = 300, First = new(150, 2000), Second = new(150, 2000), Pump = true
    };
    var elapsed = new double[240];
    for (int i = -60; i < elapsed.Length; i++)
    {
        double t = (i + 60) / 30d;
        var frame = new FluidPage("OVERVIEW", "Connected", "Available", [], sample with
        {
            Stamp = DateTimeOffset.UnixEpoch.AddSeconds(t), Bank = 24 * Sin(t * 3.1), Pitch = 15 * Cos(t * 3.7)
        }, t);
        long start = Stopwatch.GetTimestamp();
        panel.Render(frame);
        if (i >= 0) elapsed[i] = Stopwatch.GetElapsedTime(start).TotalMilliseconds;
    }
    Array.Sort(elapsed);
    Console.WriteLine($"{(hydraulic ? "HYD" : "FUEL")} raster only: median {elapsed[120]:F2} ms, p95 {elapsed[227]:F2} ms");
}

Console.WriteLine("Fluid checks passed. Single panel:");
Benchmark(false);
Benchmark(true);
Console.WriteLine("Concurrent panels:");
Parallel.Invoke(() => Benchmark(false), () => Benchmark(true));
