using System.Globalization;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Media;
using MFDConnect.Shared.Presentation;
using MFDConnect.UI.ViewModels.Mfd;
using Kit = MFDConnect.UI.Controls.Avionics.Systems.EngineSceneKit;

namespace MFDConnect.UI.Controls.Avionics.Systems;

/// <summary>
/// Hybrid V1 system overviews: V2 graphical instruments with the observed-equipment model.
/// Uses the existing pooled text/line renderer and does not infer a circuit topology.
/// </summary>
internal sealed partial class InstrumentSurface
{
    private bool TryPaintHybrid(string code, List<SystemsDisplayRow> rows, SystemsIndexedItemView[] items)
    {
        if (code is not ("FUEL" or "ELEC" or "HYD" or "GEAR")) return false;
        // Preserve the generic detail layout if a future catalogue exposes more components.
        if (items.Length > 4) return false;
        var observed = items.Where(i => i.IsAvailable).ToArray();
        switch (code)
        {
            case "FUEL": HybridFuel(rows, observed); break;
            case "ELEC": HybridElectrical(rows, observed); break;
            case "HYD": HybridHydraulics(rows, observed); break;
            case "GEAR": HybridGear(rows, observed); break;
        }
        return true;
    }

    private static SystemsDisplayRow? Cell(IEnumerable<SystemsDisplayRow> rows, string key) =>
        rows.FirstOrDefault(r => r.Label.Equals(key, StringComparison.OrdinalIgnoreCase));

    private static bool Current(SystemsDisplayRow? row) =>
        row is { IsAvailable: true } && !row.QualityHint.Equals("STALE", StringComparison.OrdinalIgnoreCase);

    private static string Readout(SystemsDisplayRow? row) =>
        row is not { IsAvailable: true } ? "—" :
        Current(row) ? row.ValueText : row.ValueText + " *";

    private static Brush ValueBrush(SystemsDisplayRow? row) =>
        !Current(row) ? Kit.InkMuted : row!.ValueText is "OFF" or "NO" ? Kit.InkMuted : Kit.Green;

    private static double? Level(SystemsDisplayRow? row)
    {
        if (!Current(row) || row!.BarNormalized is not double value || !double.IsFinite(value)) return null;
        return Math.Clamp(value, 0, 1);
    }

    // All bounds are local to the same 768 square as InstrumentSurface.Paint.
    private void Outline(double x, double y, double w, double h, Brush color, double weight = 1.5)
    {
        Stroke(x, y, x + w, y, color, weight);
        Stroke(x + w, y, x + w, y + h, color, weight);
        Stroke(x + w, y + h, x, y + h, color, weight);
        Stroke(x, y + h, x, y, color, weight);
    }

    private void Metric(double x, double y, double width, string title, SystemsDisplayRow? value, double size = 27)
    {
        Label(x, y, width, title, 13, Kit.InkMuted);
        var text = Readout(value);
        Label(x, y + 23, width, text, Math.Min(size, width / (Math.Max(1, text.Length) * .64)), ValueBrush(value));
    }

    private void Tank(double x, double y, double w, double h, string title,
        SystemsDisplayRow? quantity, SystemsDisplayRow? level, bool reservoir = false)
    {
        double bevel = 14;
        var fill = Level(level);
        var color = fill.HasValue || Current(quantity) ? Kit.Green : Kit.InkMuted;
        if (fill is double ratio && ratio > 0)
        {
            // A single thick pooled line forms a fill strictly within the vessel outline.
            var innerHeight = h - 12;
            var filled = innerHeight * ratio;
            Stroke(x + w / 2, y + h - 6 - filled, x + w / 2, y + h - 6, Kit.GreenWash, w - 12);
            // Narrow side bar gives a legible level even on low brightness.
            Stroke(x + 9, y + h - 7 - filled, x + 9, y + h - 7, Kit.Green, 5);
        }
        Stroke(x, y, x + w - bevel, y, color, 2);
        Stroke(x + w - bevel, y, x + w, y + bevel, color, 2);
        Stroke(x + w, y + bevel, x + w, y + h, color, 2);
        Stroke(x + w, y + h, x, y + h, color, 2);
        Stroke(x, y + h, x, y, color, 2);
        foreach (var mark in new[] { .25, .5, .75 })
        {
            double yy = y + h - 6 - (h - 12) * mark;
            Stroke(x + w - 15, yy, x + w - 3, yy, Kit.InkMuted, 1);
        }
        Label(x + 10, y + 10, w - 20, title, Math.Min(16, (w - 20) / Math.Max(1, title.Length) / .64), Kit.Nav);
        var main = Readout(reservoir ? level : quantity);
        Label(x + 15, y + h * .42, w - 30, main,
            Math.Min(25, (w - 30) / Math.Max(1, main.Length) / .64), ValueBrush(reservoir ? level : quantity));
        if (!reservoir)
            Label(x + 15, y + h - 32, w - 30, Readout(level), 16, ValueBrush(level));
        else
            Label(x + 15, y + h - 32, w - 30, "LEVEL", 13, Kit.InkMuted);
    }

    private void HybridFuel(List<SystemsDisplayRow> rows, SystemsIndexedItemView[] tanks)
    {
        Metric(210, 132, 348, "TOTAL FUEL", Cell(rows, "TOTAL QTY"), 32);
        Metric(85, 139, 125, "CAPACITY", Cell(rows, "TOTAL CAP"), 19);
        Metric(558, 139, 125, "PERCENT", Cell(rows, "PERCENT"), 19);
        if (tanks.Length == 0)
            Label(88, 288, 592, "NO TANK DATA", 22, Kit.InkMuted);
        else
        {
            // Left/center/right are spatial only when those actual IDs are reported.
            var ordered = tanks.OrderBy(t => t.Id switch { "left-main" => 0, "center" => 1, "right-main" => 2, _ => 3 }).ToArray();
            double width = Math.Min(184, (592 - 16 * (ordered.Length - 1)) / ordered.Length);
            for (int i = 0; i < ordered.Length; i++)
            {
                var tank = ordered[i];
                double x = 384 - (ordered.Length * width + (ordered.Length - 1) * 16) / 2 + i * (width + 16);
                double y = tank.Id == "center" && ordered.Length == 3 ? 208 : 226;
                Tank(x, y, width, 144, tank.Label,
                    tank.Rows.FirstOrDefault(r => r.Label.EndsWith(" QTY", StringComparison.Ordinal) || r.Label == "QUANTITY"),
                    tank.Rows.FirstOrDefault(r => r.Label.EndsWith(" LVL", StringComparison.Ordinal)));
            }
        }
        Stroke(88, 395, 680, 395, Kit.GreenDim);
        Label(88, 405, 592, "FUEL CONSUMPTION", 15, Kit.Nav);
        Metric(90, 439, 294, "TOTAL FLOW", Cell(rows, "TOTAL FLOW"), 25);
        Metric(384, 439, 294, "USABLE FUEL", Cell(rows, "USABLE"), 25);
        Label(88, 515, 592, "FEED CONNECTIONS NOT EXPOSED", 13, Kit.InkMuted);
        Metric(90, 553, 294, "ENDURANCE", Cell(rows, "ENDURANCE"), 28);
        Metric(384, 553, 294, "RANGE", Cell(rows, "RANGE"), 28);
        Label(88, 622, 592, $"{tanks.Length} TANKS REPORTED  •  * STALE", 12, Kit.InkMuted);
    }

    private void HybridElectrical(List<SystemsDisplayRow> rows, SystemsIndexedItemView[] sources)
    {
        if (sources.Length == 0)
            Label(88, 197, 592, "NO SOURCE DATA", 22, Kit.InkMuted);
        else
        {
            double w = Math.Min(178, (592 - 14 * (sources.Length - 1)) / sources.Length);
            for (int i = 0; i < sources.Length; i++)
            {
                var s = sources[i];
                double x = 384 - (sources.Length * w + (sources.Length - 1) * 14) / 2 + i * (w + 14);
                var state = Cell(s.Rows, "STATE") ?? Cell(s.Rows, "ON");
                var voltage = Cell(s.Rows, "VOLT");
                var available = Cell(s.Rows, "AVAILABLE");
                var color = ValueBrush(state);
                Outline(x, 145, w, 128, color);
                var name = s.Id switch { "battery" => "BATTERY", "alternator" => "ALTERNATOR", "external" => "EXT PWR", _ => s.Label };
                Label(x + 5, 157, w - 10, name, Math.Min(15, (w - 10) / Math.Max(1, name.Length) / .64), Kit.Nav);
                Metric(x + 5, 183, w - 10, "STATE", state, 26);
                Label(x + 5, 244, w - 10,
                    s.Id == "external" ? "GPU " + Readout(available) : Readout(voltage),
                    16, ValueBrush(s.Id == "external" ? available : voltage));
            }
        }
        Label(88, 290, 592, "SOURCE CONNECTIONS NOT EXPOSED", 13, Kit.InkMuted);
        Stroke(88, 319, 680, 319, Kit.GreenDim);
        var bus = Cell(rows, "BUS VOLT");
        Label(88, 339, 592, "MAIN BUS", 17, Kit.Nav);
        Outline(122, 371, 524, 106, Kit.GreenDim);
        Label(132, 393, 504, Readout(bus), 39, ValueBrush(bus));
        Stroke(144, 461, 624, 461, Current(bus) ? Kit.Green : Kit.InkMuted, 5);
        Metric(89, 506, 196, "BATTERY LOAD", Cell(rows, "CURRENT / LOAD"), 24);
        Metric(285, 506, 196, "BATTERY MASTER", Cell(rows, "BATT MASTER"), 24);
        Metric(481, 506, 196, "ACTIVE SOURCES", Cell(rows, "ACTIVE SOURCES"), 24);
        Label(88, 622, 592, "REPORTED SOURCES / BUS  •  * STALE", 12, Kit.InkMuted);
    }

    private void Pressure(double x, double y, double width, SystemsDisplayRow? pressure)
    {
        // The current catalogue reports psf; exact dimensional conversion only.
        // No guessed operating range, needle or redline for an unknown aircraft.
        var text = Readout(pressure);
        if (pressure is { IsAvailable: true, Unit: "psf" } &&
            double.TryParse(pressure.ValueText.Split(' ')[0], NumberStyles.Float, CultureInfo.InvariantCulture, out var psf) &&
            double.IsFinite(psf))
            text = (psf / 144d).ToString("0.#", CultureInfo.InvariantCulture) + " PSI" + (Current(pressure) ? "" : " *");
        double center = x + width / 2, radius = Math.Min(100, width / 2 - 15);
        for (int i = 0; i < 32; i++)
        {
            double a = (140 + i * 260d / 32) * Math.PI / 180;
            double b = (140 + (i + 1) * 260d / 32) * Math.PI / 180;
            Stroke(center + radius * Math.Cos(a), y + radius * Math.Sin(a),
                center + radius * Math.Cos(b), y + radius * Math.Sin(b), Kit.GreenDim, 2);
        }
        Label(x, y - 32, width, "PRESSURE", 15, Kit.Nav);
        Label(x + 10, y - 6, width - 20, text, Math.Min(29, (width - 20) / Math.Max(1, text.Length) / .64), ValueBrush(pressure));
        Label(x, y + 36, width, "NO LIMIT DATA", 11, Kit.InkMuted);
    }

    private void HybridHydraulics(List<SystemsDisplayRow> rows, SystemsIndexedItemView[] circuits)
    {
        // Current catalogue exposes one circuit. Future multi-circuit data uses the
        // existing equipment view until actual connections are provided.
        if (circuits.Length > 1)
        {
            Equipment(circuits, true);
            List(rows, 88, 352, 592, 284);
            return;
        }
        var circuit = circuits.FirstOrDefault();
        var pressure = circuit is null ? Cell(rows, "PRESSURE") : Cell(circuit.Rows, "PRESSURE");
        var level = circuit is null ? Cell(rows, "LEVEL") : Cell(circuit.Rows, "LEVEL");
        var pump = circuit is null ? Cell(rows, "PUMP") : Cell(circuit.Rows, "PUMP");
        Label(88, 139, 592, circuit?.Label ?? "NO CIRCUIT DATA", 18, circuit is null ? Kit.InkMuted : Kit.Nav);
        Pressure(90, 280, 292, pressure);
        if (circuit is not null)
            Tank(460, 181, 176, 199, "RESERVOIR", null, level, reservoir: true);
        else
            Label(416, 269, 260, "—", 32, Kit.InkMuted);
        Stroke(88, 414, 680, 414, Kit.GreenDim);
        // Pump symbol is a status readout, not an asserted hydraulic connection.
        for (int i = 0; i < 24; i++)
        {
            double a = i * Math.PI / 12, b = (i + 1) * Math.PI / 12;
            Stroke(190 + 15 * Math.Cos(a), 463 + 15 * Math.Sin(a),
                190 + 15 * Math.Cos(b), 463 + 15 * Math.Sin(b), ValueBrush(pump));
        }
        Stroke(185, 455, 199, 463, ValueBrush(pump));
        Stroke(199, 463, 185, 471, ValueBrush(pump));
        Stroke(185, 471, 185, 455, ValueBrush(pump));
        Metric(218, 436, 153, "PUMP STATE", pump, 22);
        Metric(390, 436, 288, "ROLE", circuit is null ? null : Cell(circuit.Rows, "ROLE"), 22);
        Stroke(88, 528, 680, 528, Kit.GreenDim);
        Metric(89, 547, 196, "CABIN ALT", Cell(rows, "CABIN ALT"), 23);
        Metric(285, 547, 196, "ΔP", Cell(rows, "ΔP"), 23);
        Metric(481, 547, 196, "OXYGEN", Cell(rows, "OXYGEN"), 23);
        Label(88, 622, 592, "CONNECTIONS NOT EXPOSED  •  * STALE", 12, Kit.InkMuted);
    }

    // The V2 airframe is schematic, not an aircraft-specific silhouette. Gear
    // positions are observed, not lock indications. Flaps are handle commands.
    private void HybridGear(List<SystemsDisplayRow> rows, SystemsIndexedItemView[] legs)
    {
        (double X, double Y)[] outline =
        [
            (384, 143), (375, 161), (369, 190), (365, 242),
            (136, 354), (136, 381), (365, 324), (369, 459),
            (310, 495), (310, 514), (384, 491), (458, 514),
            (458, 495), (399, 459), (403, 324), (632, 381),
            (632, 354), (403, 242), (399, 190), (393, 161), (384, 143)
        ];
        for (int i = 1; i < outline.Length; i++)
            Stroke(outline[i - 1].X, outline[i - 1].Y, outline[i].X, outline[i].Y, Kit.GreenDim, 2);

        void Leg(string id, double x, double y, string name)
        {
            var leg = legs.FirstOrDefault(l => l.Id == id);
            if (leg is null) return;
            var position = Cell(leg.Rows, "POSITION");
            var state = Cell(leg.Rows, "STATE");
            var level = Level(position);
            var color = !Current(position) ? Kit.InkMuted :
                state?.ValueText == "TRANSIT" ? Kit.Caution :
                state?.ValueText == "DOWN" ? Kit.Green : Kit.Nav;
            if (level is double travel)
            {
                Stroke(x, y - 18, x, y - 18 + 24 * travel, color, 3);
                Outline(x - 11, y + 6, 22, 34, color, 2);
                if (travel > 0) Stroke(x, y + 38 - 30 * travel, x, y + 38, color, 12);
            }
            else Outline(x - 11, y + 6, 22, 34, Kit.InkMuted);
            Label(x - 62, y + 44, 124, name, 13, Kit.Nav);
            Label(x - 62, y + 62, 124, Current(position) ? Readout(state) : Readout(position), 17, color);
        }

        Leg("nose", 384, 210, "CENTER / NOSE");
        Leg("left", 265, 339, "LEFT");
        Leg("right", 503, 339, "RIGHT");
        if (legs.Length == 0) Label(88, 286, 592, "NO GEAR POSITION DATA", 17, Kit.InkMuted);

        var flaps = Cell(rows, "FLAPS CMD");
        var flapLevel = Level(flaps);
        var flapColor = Current(flaps) ? Kit.Nav : Kit.InkMuted;
        foreach (int side in new[] { -1, 1 })
        {
            double outer = 384 + side * 208, inner = 384 + side * 68;
            Stroke(outer, 350, inner, 314, flapColor, 2);
            Stroke(inner, 314, inner, 333, flapColor, 2);
            Stroke(inner, 333, outer, 369, flapColor, 2);
            Stroke(outer, 369, outer, 350, flapColor, 2);
            if (flapLevel is double amount && amount > 0)
                Stroke(outer, 359, outer + (inner - outer) * amount, 359 - 36 * amount, flapColor, 7);
        }
        // Only one command value: do not claim independent left/right flap travel.
        Metric(105, 392, 150, "FLAPS CMD", flaps, 22);
        Metric(513, 392, 150, "SPOILERS CMD", Cell(rows, "SPOILERS"), 22);

        Metric(90, 529, 170, "BRAKE L", Cell(rows, "BRAKE L"), 26);
        Metric(260, 529, 248, "PARK BRAKE", Cell(rows, "PARKING BRK"), 24);
        Metric(508, 529, 170, "BRAKE R", Cell(rows, "BRAKE R"), 26);
        Stroke(88, 590, 680, 590, Kit.GreenDim);
        // Aggregate only observed, current legs; never substitute handle or lock state.
        var positions = legs.Select(l => Cell(l.Rows, "POSITION")).ToArray();
        var current = positions.Count(Current);
        var down = positions.Count(r => Level(r) is double p && p >= .9);
        Label(88, 604, 592,
            current == 0 ? "GEAR POSITION UNAVAILABLE" : $"{down}/{current} REPORTED LEGS DOWN",
            16, current == 0 ? Kit.InkMuted : Kit.Green);
        Label(88, 625, 592, "SCHEMATIC • LOCK STATE NOT EXPOSED • * STALE", 11, Kit.InkMuted);
    }
}
