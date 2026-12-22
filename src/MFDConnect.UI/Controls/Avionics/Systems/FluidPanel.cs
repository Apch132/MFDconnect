using MFDConnect.Shared.Presentation;
using System.Globalization;
using System.Numerics;
using static System.Math;

namespace MFDConnect.UI.Controls.Avionics.Systems;

internal readonly record struct FluidCaption(int X, int Y, int Width, int Size, int Color, string Text, int Align);
internal sealed record FluidPage(string Section, string Link, string Status, SystemsDisplayRow[] Rows,
    FluidSample? Sample, double Seconds);

internal sealed partial class FluidPanel(bool hydraulic)
{
    internal readonly List<FluidCaption> Labels = new(48);
    private readonly FluidMotion _motion = new();
    private readonly FluidField[] _fields =
    [
        new(hydraulic, 101), new(hydraulic, 273), new(hydraulic, 421), new(hydraulic, 649)
    ];
    private readonly Dictionary<(int W, int H, bool Mirror), FluidCutaway> _views = [];
    private readonly double[] _angle = new double[2];
    private FluidSample? _last;
    private double _clock, _seconds;
    private FluidMaterial _liquid;
    private const double Kg = .45359237;

    private void Text(int x, int y, int width, int size, string value, int color = White, int align = 0) =>
        Labels.Add(new(x, y, width, size, color, value, align));
    private static string Num(double? value, string unit = "", string format = "0.0") =>
        value?.ToString(format, CultureInfo.InvariantCulture) is string s ? s + unit : "—";
    private static string Percent(double? value) => Num(value * 100, " %");
    private static string Switch(bool? state) => state switch { true => "ON", false => "OFF", _ => "—" };
    private static string Row(FluidPage page, string key) =>
        page.Rows.FirstOrDefault(r => r.Label == key)?.ValueText ?? "—";

    internal void Render(FluidPage page)
    {
        Array.Copy(Background, Pixels, Pixels.Length);
        Labels.Clear();
        var s = page.Sample;
        Text(75, 67, 220, 26, hydraulic ? "HYDRAULICS" : "FUEL", White, -1);
        if (s == null)
        {
            _last = null;
            Text(693, 67, 220, 18, page.Link, Amber, 1);
            Text(384, 343, 560, 24, "DATA UNAVAILABLE", Amber);
            Text(384, 389, 540, 18, page.Section + "   /   " + page.Status, Muted);
            return;
        }

        double dt = page.Seconds - _seconds;
        bool reset = _last == null || _last.Generation != s.Generation || _last.Aircraft != s.Aircraft
            || dt is < 0 or > .25 || s.Stamp < _last.Stamp || (s.Stamp - _last.Stamp).TotalSeconds > .5;
        _last = s;
        _seconds = page.Seconds;
        _clock = reset ? 0 : _clock + dt;
        var force = _motion.Read(s, reset);
        _liquid = hydraulic ? FluidMaterial.Hydraulic : s.Piston ? FluidMaterial.Avgas : FluidMaterial.Jet;
        void Step(int index, double? level)
        {
            var field = _fields[index];
            if (level == null || reset)
            {
                if (field.Amount != 0 || level.HasValue) field.Reset(level ?? 0);
                return;
            }
            field.Advance(dt, level.Value, force, _liquid);
        }
        Step(0, hydraulic ? s.Reservoir : s.Left.Level);
        if (!hydraulic)
        {
            Step(1, s.Right.Level);
            Step(2, s.Center.Level);
            Step(3, s.Total.Level);
            if (reset) Array.Clear(_angle);
            else
            {
                _angle[0] += dt * Min(15, (s.First.Rpm ?? 0) * .006);
                _angle[1] += dt * Min(15, (s.Second.Rpm ?? 0) * .006);
            }
        }

        Text(384, 68, 175, 17, page.Section, hydraulic ? Violet : s.Piston ? Cyan : 0xf8da88);
        Text(693, 68, 215, 20, hydraulic ? Percent(s.Reservoir) + "   /   RES" :
            s.Pounds != null ? Num(s.Pounds * Kg, " KG", "0") + "   /   FOB" :
            Num(s.Total.Gallons, " GAL") + "   /   FOB", Cyan, 1);
        if (page.Section == "OVERVIEW")
        {
            if (hydraulic) Hydraulics(page, s);
            else Fuel(page, s);
        }
        else if (page.Section == "TANKS") Tanks(s);
        else if (page.Section == "CIRCUITS") Circuit(s);
        else Detail(page, s);
        Text(384, 715, 560, 13, page.Link + "   /   " + page.Status,
            page.Link == "Connected" && page.Status == "Available" ? Muted : Amber);
    }

    private void Tank(int index, double? level, int x, int y, int width, int height)
    {
        if (level == null)
        {
            Text(x, y, width - 18, 17, "LEVEL UNAVAILABLE", Amber);
            return;
        }
        var key = (width, height, index == 1);
        if (!_views.TryGetValue(key, out var view))
            _views[key] = view = new FluidCutaway(_fields[index], hydraulic, key.Item3, width, height);
        view.Render(Pixels, x, y, _fields[index], _liquid);
    }

    private void Wing(int index, int x, FluidTank tank, string caption)
    {
        Text(x, 117, 280, 16, caption + "   /   " + Percent(tank.Level), Muted);
        Text(x, 145, 275, 25, Num(tank.Gallons, " GAL"), tank.Level < .1 ? Amber : Green);
        Tank(index, tank.Level, x, 267, 332, 210);
    }

    private void Fuel(FluidPage page, FluidSample s)
    {
        bool both = s.Left.Level.HasValue && s.Right.Level.HasValue;
        bool twin = s.Engines == 2;
        if (both)
        {
            Wing(0, 218, s.Left, "WING L");
            Wing(1, 550, s.Right, "WING R");
            Pipe(218, 350, 218, 389);
            Pipe(550, 350, 550, 389);
            Pipe(218, 389, 550, 389);
        }
        else
        {
            var (index, tank, name) = s.Total.Level.HasValue ? (3, s.Total, "TOTAL") :
                s.Left.Level.HasValue ? (0, s.Left, "WING L") :
                s.Right.Level.HasValue ? (1, s.Right, "WING R") : (2, s.Center, "CENTER");
            Text(384, 120, 520, 18, name + "   /   " + Percent(tank.Level) + "     " + Num(tank.Gallons, " GAL"), Green);
            Tank(index, tank.Level, 384, 264, 440, 265);
        }

        // MSFS exposes a common pump indication and crossfeed code, not individual
        // left/right pump, valve or transfer readings. Draw a shared manifold.
        Pipe(384, both ? 389 : 367, 384, 526, s.Rate);
        if (both)
        {
            Coupling(218, 389);
            Coupling(550, 389);
        }
        Coupling(384, both ? 389 : 367);
        Pump(384, 427, s.Pump, s.Pump == true && s.Rate > 0);
        Text(278, 416, 115, 14, "PUMP / ANY", Muted);
        Text(278, 438, 105, 18, Switch(s.Pump), s.Pump == true ? Green : Muted);
        Text(500, 416, 125, 14, "TOTAL", Muted);
        Text(500, 438, 135, 18, Num(s.Total.Gallons, " GAL"));
        Text(143, 422, 126, 14, "CAPACITY", Muted);
        Text(143, 445, 132, 17, Num(s.Capacity, " GAL"));
        Text(625, 422, 125, 14, "USABLE", Muted);
        Text(625, 445, 128, 17, Row(page, "USABLE"));
        Text(143, 482, 133, 14, "ENDURANCE", Muted);
        Text(143, 504, 133, 17, Row(page, "ENDURANCE"));
        Text(625, 482, 130, 14, "RANGE", Muted);
        Text(625, 504, 130, 17, Row(page, "RANGE"));
        Text(280, 482, 123, 14, "CROSSFEED", Muted);
        Text(280, 504, 120, 17, s.Crossfeed is int xf ? "CODE " + xf : "—", Cyan);
        Text(493, 482, 123, 14, "CENTER", Muted);
        Text(493, 504, 125, 17, Num(s.Center.Gallons, " GAL"));

        if (twin)
        {
            Pipe(384, 526, 218, 526, s.First.PoundsPerHour);
            Pipe(384, 526, 550, 526, s.Second.PoundsPerHour);
            Coupling(218, 526);
            Coupling(550, 526);
            Coupling(384, 526);
            Engine(218, 0, "ENG 1", s.First);
            Engine(550, 1, "ENG 2", s.Second);
        }
        else
        {
            var feed = s.Engines == 1 ? new FluidFeed(s.First.PoundsPerHour ?? s.Rate, s.First.Rpm) : new FluidFeed(s.Rate, null);
            Engine(384, 0, s.Engines == 1 ? "ENG 1" : "TOTAL", feed);
        }
        if (s.Crossfeed.HasValue)
        {
            Part(1, 384, 490, 70);
            Disc(384, 495, 8, Cyan);
            Disc(384, 495, 6, 0x061527);
            Disc(384, 495, 2, Cyan);
        }
        Text(76, 691, 260, 16, "FOB  " + Percent(s.Total.Level) + "     TANKS  " + Row(page, "TANKS"), Muted, -1);
        Text(692, 691, 355, 17, "FF   " + Row(page, "TOTAL FLOW"), Green, 1);
    }

    private void Engine(int x, int index, string title, FluidFeed feed)
    {
        Pipe(x, 526, x, 588, feed.PoundsPerHour);
        Part(2, x, 609, 100, _angle[index]);
        Text(x - 93, 591, 92, 15, title, Muted);
        Text(x - 93, 614, 92, 18, feed.PoundsPerHour switch { > 0 => "FEED", 0 => "ZERO", _ => "—" },
            feed.PoundsPerHour > 0 ? Green : Muted);
        Text(x + 93, 596, 102, 24, Num(feed.PoundsPerHour * Kg, "", "0"));
        Text(x + 93, 622, 95, 14, "KG/H", Muted);
    }

    private void Hydraulics(FluidPage page, FluidSample s)
    {
        Text(384, 120, 400, 16, s.Reservoir.HasValue ? "RES   /   PRIMARY" : "RES", Muted);
        Tank(0, s.Reservoir, 384, 291, 404, 340);
        Gauge(124, 234, s.Reservoir, Violet);
        Text(124, 214, 98, 14, "LEVEL", Muted);
        Text(124, 360, 100, 19, Percent(s.Reservoir), Violet);
        Text(640, 214, 100, 14, "CIRCUITS", Muted);
        Text(640, 242, 98, 23, Row(page, "CIRCUITS"));
        Text(640, 311, 100, 14, "OXYGEN", Muted);
        Text(640, 340, 107, 18, Row(page, "OXYGEN"));
        // The switch is not proof of flow or pump RPM. Terminate the
        // pressure take-off at the readout, without drawing a second circuit.
        Pipe(384, 433, 384, 557);
        Pipe(384, 557, 537, 557);
        Coupling(384, 438);
        Coupling(384, 557);
        Coupling(537, 557);
        Pump(384, 495, s.HydraulicSwitch, false);
        Text(262, 483, 130, 15, "PUMP SW 1", Muted);
        Text(262, 509, 120, 21, Switch(s.HydraulicSwitch), s.HydraulicSwitch == true ? Green : Amber);
        Text(536, 481, 164, 15, "PRESSURE", Muted);
        Text(536, 509, 164, 21, Num(s.PressurePsf / 144, " PSI"), Cyan);
        PressurePort(537, 545, s.PressurePsf);
        RuleAt(76, 573, 616);
        Text(208, 593, 245, 16, "CABIN ALT", Muted);
        Text(208, 622, 245, 23, Row(page, "CABIN ALT"));
        Text(556, 593, 245, 16, "CABIN  ΔP", Muted);
        Text(556, 622, 245, 23, Row(page, "ΔP"));
        Text(76, 691, 300, 17, "PRESS   " + Row(page, "PRESSURE"), Green, -1);
        Text(692, 691, 280, 17, "RES   " + Percent(s.Reservoir), Cyan, 1);
    }

    private void Circuit(FluidSample s)
    {
        if (s.PressurePsf == null && s.Reservoir == null)
        {
            Text(384, 360, 550, 20, "CIRCUIT DATA UNAVAILABLE", Amber);
            return;
        }
        Text(384, 120, 480, 17, "PRIMARY   /   " + Percent(s.Reservoir), Violet);
        Tank(0, s.Reservoir, 384, 372, 634, 454);
        Text(76, 630, 290, 18, "SW1   " + Switch(s.HydraulicSwitch), Muted, -1);
        Text(692, 630, 300, 18, "PRESS   " + Num(s.PressurePsf, " PSF"), Cyan, 1);
        Text(384, 691, 500, 17, "PRIMARY   /   " + Num(s.PressurePsf / 144, " PSI"), Green);
    }

    private void Tanks(FluidSample s)
    {
        Wing(0, 218, s.Left, "LEFT MAIN");
        Wing(1, 550, s.Right, "RIGHT MAIN");
        RuleAt(76, 389, 616);
        Text(384, 411, 530, 17, "CENTER   /   " + Percent(s.Center.Level) + "     " + Num(s.Center.Gallons, " GAL"), Green);
        Tank(2, s.Center.Level, 384, 542, 385, 236);
        Text(76, 691, 290, 17, "TOTAL   " + Num(s.Total.Gallons, " GAL"), Cyan, -1);
        Text(692, 691, 280, 17, "CAP   " + Num(s.Capacity, " GAL"), Muted, 1);
    }

    private void Detail(FluidPage page, FluidSample s)
    {
        var level = hydraulic ? s.Reservoir : s.Total.Level;
        Tank(hydraulic ? 0 : 3, level, 384, 223, 380, 234);
        float spacing = Min(44f, 308f / Max(1, page.Rows.Length));
        for (int i = 0; i < page.Rows.Length; i++)
        {
            var row = page.Rows[i];
            int y = 347 + (int)(spacing * i);
            RuleAt(78, y, 612);
            Text(80, y + (int)(spacing / 2), 239, 15, row.Label, Muted, -1);
            Text(690, y + (int)(spacing / 2), 364, 16, row.ValueText, row.IsAvailable ? Cyan : Muted, 1);
        }
        Text(384, 691, 510, 17, (hydraulic ? "RES   " : "FOB   ") + Percent(level), Green);
    }
}
