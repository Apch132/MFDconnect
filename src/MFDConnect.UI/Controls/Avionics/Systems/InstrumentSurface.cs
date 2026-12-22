using MFDConnect.Shared.Contracts;
using System.Globalization;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Shapes;
using MFDConnect.Shared.Presentation;
using MFDConnect.UI.ViewModels.Mfd;
using Kit = MFDConnect.UI.Controls.Avionics.Systems.EngineSceneKit;

namespace MFDConnect.UI.Controls.Avionics.Systems;

/// <summary>Native, read-only instrument layer. OSB ownership stays with the runtime shell.</summary>
internal sealed partial class InstrumentSurface
{
    private readonly Canvas _canvas;
    private readonly DispatcherTimer _timer = new() { Interval = TimeSpan.FromMilliseconds(100) };
    private readonly Func<Frame> _read;
    private readonly List<TextBlock> _labels = [];
    private readonly List<Line> _lines = [];
    private int _textCount, _lineCount;
    private readonly FontFamily _font = new("Consolas");

    internal sealed record Frame(string Code, string Section, string Link, string Status,
        IEnumerable<SystemsDisplayRow> Rows, IEnumerable<SystemsIndexedItemView>? Items = null);

    private readonly Func<bool>? _civil;
    private Brush? _original;
    private bool _civilPainted;

    private readonly ReservoirView? _tank;
    public InstrumentSurface(Canvas canvas, Func<Frame> read, Func<bool>? civil = null, IAircraftStateService? source = null)
    {
        _canvas = canvas;
        if (source != null && read().Code is "FUEL" or "HYD")
        {
            _tank = new ReservoirView(canvas, source);
            _timer.Interval = TimeSpan.FromMilliseconds(33);
        }
        _civil = civil;
        _read = read;
        canvas.Loaded += (_, _) => { Paint(); _timer.Start(); };
        canvas.Unloaded += (_, _) => _timer.Stop();
        _timer.Tick += (_, _) => Paint();
    }

    private void Label(double x, double y, double w, string value, double size,
        Brush brush, TextAlignment align = TextAlignment.Center)
    {
        if (_textCount == _labels.Count)
        {
            var block = new TextBlock { FontFamily = _font, TextTrimming = TextTrimming.CharacterEllipsis };
            _labels.Add(block);
            _canvas.Children.Add(block);
            Canvas.SetZIndex(block, 1);
        }
        var t = _labels[_textCount++];
        t.Visibility = Visibility.Visible;
        Canvas.SetLeft(t, x);
        Canvas.SetTop(t, y);
        t.Width = w;
        t.TextAlignment = align;
        t.FontSize = size;
        t.Foreground = brush;
        if (t.Text != value) t.Text = value;
    }

    private void Stroke(double x, double y, double a, double b, Brush brush, double weight = 2)
    {
        if (_lineCount == _lines.Count)
        {
            var line = new Line();
            _lines.Add(line);
            _canvas.Children.Add(line);
        }
        var l = _lines[_lineCount++];
        l.Visibility = Visibility.Visible;
        l.X1 = x; l.Y1 = y; l.X2 = a; l.Y2 = b;
        l.Stroke = brush;
        l.StrokeThickness = weight;
    }

    private void Paint()
    {
        var f = _read();
        _textCount = _lineCount = 0;
        if (_civil?.Invoke() == true)
        {
            PaintCivil(f);
            ClearUnused();
            return;
        }
        if (_civilPainted)
        {
            _tank?.Hide();
            _canvas.Background = _original;
            _civilPainted = false;
        }
        Label(84, 76, 195, f.Code, 29, Kit.Green, TextAlignment.Left);
        Label(265, 82, 260, f.Section, 20, Kit.Nav);
        Label(518, 84, 166, f.Link, 16, Kit.InkMuted, TextAlignment.Right);
        Stroke(84, 113, 684, 113, Kit.GreenDim);
        Stroke(84, 644, 684, 644, Kit.GreenDim);
        Label(84, 656, 600, f.Status, 16, Kit.Nav);
        var rows = f.Rows.ToList();
        var items = f.Items?.ToArray() ?? [];
        bool overview = f.Section == "OVERVIEW";
        if (!overview && (items.Length == 0 || items.Length > 4))
        {
            foreach (var item in items)
            {
                rows.Add(new(item.Label, item.IsAvailable ? "›" : "—", item.IsAvailable));
                rows.AddRange(item.Rows);
            }
        }
        if (overview && TryPaintHybrid(f.Code, rows, items))
        {
            // Dedicated system synoptics; other sections keep their existing renderer.
        }
        else if (items.Length is > 0 and <= 4 && f.Code is "FUEL" or "ELEC" or "HYD" or "GEAR" or "RADIO" or "HSI"
            && (!overview || f.Code is "FUEL" or "GEAR" or "HYD" or "ELEC"))
        {
            if (f.Code == "GEAR")
            {
                Airframe();
                foreach (var leg in items)
                {
                    var x = leg.Id switch { "left" => 155, "right" => 335, _ => 245 };
                    var y = leg.Id == "nose" ? 272 : 411;
                    var state = leg.Rows.FirstOrDefault(r => r.Label == "STATE");
                    Label(x - 44, y, 88, state?.ValueText ?? "—", 18,
                        state?.ValueText == "TRANSIT" ? Kit.Caution : Kit.Green);
                }
                if (!overview) rows = items.SelectMany(item => item.Rows.Select(row =>
                    row with { Label = item.Label.Split(' ')[0] + " " + row.Label })).ToList();
                List(rows, 423, 133, 264, 490);
            }
            else
            {
                Equipment(items, overview);
                if (overview) List(rows, 88, 352, 592, 284);
            }
        }
        else if (overview && f.Code == "RADIO")
        {
            Frequencies(rows);
        }
        else if (overview && f.Code == "A/P" && rows.Count >= 12)
        {
            var modes = rows.Where(r => !r.Label.Contains("TARGET") && r.Label != "STATUS").ToArray();
            for (int i = 0; i < modes.Length; i++)
            {
                var r = modes[i];
                var x = 86 + i % 3 * 200;
                var y = 138 + i / 3 * 78;
                Label(x, y, 196, r.Label, 17, Kit.Nav);
                Label(x, y + 22, 196, r.IsAvailable ? r.ValueText : "—", 24,
                    r.IsAvailable && r.ValueText != "OFF" ? Kit.Green : Kit.InkMuted);
            }
            Stroke(88, 456, 680, 456, Kit.NavDim);
            List(rows.Where(r => r.Label.Contains("TARGET") || r.Label == "STATUS").ToList(), 89, 478, 590, 150);
        }
        else if (rows.Count == 0) Label(110, 357, 548, "DATA UNAVAILABLE", 23, Kit.InkMuted);
        else if ((f.Code == "HSI" || f.Code == "WX") && rows.Count <= 14 &&
                 rows.Any(r => r.Label == (f.Code == "HSI" ? "HDG MAG" : "WIND DIR")))
        {
            Rose(rows, f.Code == "WX");
            List(rows, 423, 133, 260, 490);
        }
        else if (f.Code == "GEAR" && f.Section == "OVERVIEW" && rows.Count <= 12)
        {
            Airframe();
            List(rows, 427, 133, 254, 490);
        }
        else if (f.Code is "CHKL" or "SETUP" or "HW" or "STATUS" || rows.Count > 14)
        {
            List(rows, 87, 130, 594, 505);
        }
        else
        {
            Instruments(f.Code, rows);
        }
        ClearUnused();
    }

    private readonly Brush CivilBlue = new SolidColorBrush(Windows.UI.Color.FromArgb(255, 8, 24, 40));
    private readonly Brush CivilCyan = new SolidColorBrush(Windows.UI.Color.FromArgb(255, 107, 228, 255));
    private readonly Brush CivilInk = new SolidColorBrush(Windows.UI.Color.FromArgb(255, 242, 249, 255));
    private readonly Brush CivilRule = new SolidColorBrush(Windows.UI.Color.FromArgb(255, 50, 79, 104));

    private void PaintCivil(Frame f)
    {
        if (!_civilPainted) _original = _canvas.Background;
        _civilPainted = true;
        _canvas.Background = CivilBlue;
        if (_tank != null)
        {
            _tank.Paint(f);
            return;
        }
        Label(81, 69, 290, f.Code switch { "CHKL"=>"CHECKLIST", "A/P"=>"GUIDANCE", "HYD"=>"HYDRAULICS", _=>f.Code }, 29, CivilInk, TextAlignment.Left);
        Label(321, 78, 365, f.Link, 16, CivilCyan, TextAlignment.Right);
        Stroke(81, 112, 686, 112, CivilCyan);
        Label(81, 128, 606, f.Section, 21, CivilCyan, TextAlignment.Left);
        var rows = f.Rows.ToArray();
        bool overview = f.Section == "OVERVIEW";
        if (!overview && f.Items != null)
            rows = rows.Concat(f.Items.SelectMany(i=>i.Rows.Select(r=>r with { Label=i.Label+" "+r.Label }))).Distinct().ToArray();
        if (overview && f.Code == "RADIO" && rows.Any(r => r.Label == "COM1 ACT"))
        {
            Frequencies(rows.ToList());
            Label(81,658,606,f.Status,16,CivilCyan);
            return;
        }
        const int start = 172;
        var height = Math.Min(50, (642d - start) / Math.Max(1, rows.Length));
        var size = Math.Clamp(height * .53, 10, 20);
        for (int i = 0; i < rows.Length; i++)
        {
            var row = rows[i];
            var y = start + i * height;
            Stroke(81, y, 686, y, CivilRule, 1);
            Label(84, y + 2, 346, row.Label, size, CivilInk, TextAlignment.Left);
            Label(434, y + 2, 250, row.ValueText, size, row.IsAvailable ? CivilCyan : Kit.InkMuted, TextAlignment.Right);
        }
        Stroke(81, 645, 686, 645, CivilRule);
        Label(81, 658, 606, f.Status, 16, CivilCyan);
    }

    private void ClearUnused()
    {
        for (var i = _lineCount; i < _lines.Count; i++) _lines[i].Visibility = Visibility.Collapsed;
        for (var i = _textCount; i < _labels.Count; i++) _labels[i].Visibility = Visibility.Collapsed;
    }

    private void Frequencies(List<SystemsDisplayRow> rows)
    {
        Label(237, 137, 200, "ACTIVE", 18, Kit.Green);
        Label(465, 137, 200, "STANDBY", 18, Kit.Nav);
        var names = new[] { "COM1", "COM2", "NAV1", "NAV2" };
        for (int i = 0; i < names.Length; i++)
        {
            double top = 181 + 83 * i;
            Label(92, top + 8, 118, names[i], 22, Kit.Ink, TextAlignment.Left);
            for (int j = 0; j < 2; j++)
            {
                var cell = rows.FirstOrDefault(r => r.Label == names[i] + (j == 0 ? " ACT" : " STBY"));
                Label(237 + j * 228, top, 200, cell?.IsAvailable == true ? cell.ValueText : "—",
                    28, cell?.IsAvailable == true ? j == 0 ? Kit.Green : Kit.Nav : Kit.InkMuted);
            }
            Stroke(92, top + 56, 676, top + 56, Kit.GreenDim, 1);
        }
        var extras = rows.Where(r => !names.Any(n => r.Label.StartsWith(n, StringComparison.Ordinal))).ToList();
        if (extras.Count != 0) List(extras, 92, 509, 583, 125);
    }

    private void Equipment(SystemsIndexedItemView[] items, bool compact)
    {
        // Only project reported equipment. No inferred fuel paths, buses or crossfeed links.
        double width = 596.0 / items.Length;
        for (int i = 0; i < items.Length; i++)
        {
            var item = items[i];
            var left = 86 + i * width;
            double top = compact ? 130 : 161;
            double bottom = compact ? 331 : 595;
            var color = item.IsAvailable ? Kit.Green : Kit.InkMuted;
            Label(left + 3, top, width - 6, item.Label, Math.Min(20, width / 10), Kit.Nav);
            Stroke(left + 8, top + 32, left + width - 8, top + 32, Kit.NavDim, 1);
            var level = item.HasBar ? item.BarValue : item.Rows.FirstOrDefault(r => r.BarNormalized.HasValue)?.BarNormalized;
            if (level is double l && double.IsFinite(l) && item.IsAvailable)
            {
                double full = top + 49, empty = bottom - 14;
                Stroke(left + 22, full, left + 22, empty, Kit.GreenFaint, 14);
                Stroke(left + 22, empty - (empty - full) * Math.Clamp(l, 0, 1), left + 22, empty, color, 12);
                for (int j = 0; j <= 4; j++)
                {
                    double y = full + (empty - full) * j / 4;
                    Stroke(left + 10, y, left + 32, y, Kit.InkMuted, 1);
                }
            }
            double step = (bottom - top - 48) / Math.Max(item.Rows.Count, 1);
            for (int j = 0; j < item.Rows.Count; j++)
            {
                var r = item.Rows[j];
                var x = left + (level.HasValue ? 38 : 8);
                var w = left + width - x - 5;
                Label(x, top + 42 + j * step, w, r.Label.Replace(item.Label + " ", ""), Math.Min(16, step * .37), Kit.InkMuted);
                Label(x, top + 42 + j * step + Math.Min(step * .42, 23), w,
                    r.IsAvailable ? r.ValueText : "—", Math.Min(23, Math.Min(w / 6, step * .5)), color);
            }
        }
    }

    private void List(List<SystemsDisplayRow> rows, double x, double y, double width, double height)
    {
        int columns = rows.Count > 16 && width > 500 ? 2 : 1;
        int n = Math.Max(1, (rows.Count + columns - 1) / columns);
        double step = Math.Min(56, height / n);
        double w = width / columns - (columns == 2 ? 10 : 0);
        double size = Math.Clamp(Math.Min(step * .55, w / 16), 11, 21);
        for (int i = 0; i < rows.Count; i++)
        {
            var r = rows[i];
            var left = x + (i / n) * (w + 20);
            var top = y + i % n * step;
            var active = r.Label.StartsWith("›", StringComparison.Ordinal);
            Label(left, top, w * .53, r.Label, size, active ? Kit.Green : Kit.Nav, TextAlignment.Left);
            Label(left + w * .53, top, w * .47, r.IsAvailable ? r.ValueText : "—",
                size, r.IsAvailable ? Kit.Green : Kit.InkMuted, TextAlignment.Right);
            Stroke(left, top + step - 6, left + w, top + step - 6, Kit.GreenFaint, 1);
        }
    }

    private void Instruments(string code, List<SystemsDisplayRow> rows)
    {
        var count = rows.Count;
        var cols = count == 1 ? 1 : 2;
        var lines = (count + cols - 1) / cols;
        double h = Math.Min(150, 500.0 / lines);
        double w = 596.0 / cols;
        for (int i = 0; i < count; i++)
        {
            var r = rows[i];
            double x = 86 + (i % cols) * w, y = 380 - lines * h / 2 + i / cols * h;
            var color = r.IsAvailable ? Kit.Green : Kit.InkMuted;
            var radio = code == "RADIO" && r.Label.Contains("STBY", StringComparison.Ordinal);
            var size = Math.Min(h * .42, code == "RADIO" ? 37 : 32);
            Label(x + 5, y + 3, w - 10, r.Label, Math.Min(18, h * .23), Kit.Nav);
            Label(x + 5, y + h * .33, w - 10, r.IsAvailable ? r.ValueText : "—",
                Math.Min(size, (w - 10) * 1.65 / Math.Max(1, r.ValueText.Length)), radio ? Kit.Nav : color);
            if (r.IsAvailable && r.BarNormalized is double level && double.IsFinite(level))
            {
                double end = x + 24 + Math.Clamp(level, 0, 1) * (w - 48);
                Stroke(x + 24, y + h - 10, x + w - 24, y + h - 10, Kit.GreenDim, 2);
                Stroke(x + 24, y + h - 10, end, y + h - 10, Kit.Green, 6);
                for (var t = 0; t <= 4; t++)
                {
                    double tick = x + 24 + (w - 48) * t / 4;
                    Stroke(tick, y + h - 17, tick, y + h - 5, Kit.Ink, 1);
                }
            }
            else
            {
                Stroke(x + 18, y + 4, x + 18, y + h - 12, Kit.GreenDim, 1);
                Stroke(x + 18, y + 4, x + 34, y + 4, Kit.GreenDim, 1);
                Stroke(x + w - 34, y + h - 12, x + w - 18, y + h - 12, Kit.GreenDim, 1);
                Stroke(x + w - 18, y + h - 25, x + w - 18, y + h - 12, Kit.GreenDim, 1);
            }
        }
    }

    private void Rose(List<SystemsDisplayRow> rows, bool wind)
    {
        const double x = 244, y = 360;
        double? Read(string label)
        {
            var row = rows.FirstOrDefault(r => r.Label == label && r.IsAvailable);
            return row != null && double.TryParse(row.ValueText.Split('°')[0].Trim(),
                NumberStyles.Float, CultureInfo.InvariantCulture, out var v) && double.IsFinite(v) ? v : null;
        }
        var angle = Read(wind ? "WIND DIR" : "HDG MAG");
        if (angle == null) { Label(100, 342, 288, "—", 36, Kit.InkMuted); return; }
        double origin = wind ? 0 : angle.Value;
        for (var d = 0; d < 360; d += 5)
        {
            var a = (d - origin) * Math.PI / 180;
            double dx = Math.Sin(a), dy = -Math.Cos(a);
            var r = d % 30 == 0 ? 123 : d % 10 == 0 ? 132 : 138;
            Stroke(x + r * dx, y + r * dy, x + 144 * dx, y + 144 * dy, Kit.Green);
            if (d % 30 == 0)
                Label(x + 105 * dx - 20, y + 105 * dy - 11, 40,
                    d switch { 0 => "N", 90 => "E", 180 => "S", 270 => "W", _ => (d / 10).ToString("00") }, 18, Kit.Green);
        }
        Label(141, 160, 206, $"{angle:000}°", 32, Kit.Green);
        var course = wind ? angle + 180 : Read("CRS / OBS") ?? Read("CRS");
        if (course is double c)
        {
            double a = (c - origin) * Math.PI / 180, dx = Math.Sin(a), dy = -Math.Cos(a);
            Stroke(x - 80 * dx, y - 80 * dy, x + 80 * dx, y + 80 * dy, Kit.Nav, 3);
            foreach (int side in new[] { -1, 1 })
                Stroke(x + 80 * dx, y + 80 * dy, x + 59 * dx + side * 10 * dy, y + 59 * dy - side * 10 * dx, Kit.Nav, 3);
        }
        if (!wind)
        {
            Stroke(x - 25, y, x + 25, y, Kit.Ink, 3);
            Stroke(x, y - 26, x, y + 27, Kit.Ink, 3);
            Stroke(x - 10, y + 21, x + 10, y + 21, Kit.Ink, 3);
        }
    }

    private void Airframe()
    {
        (int X, int Y)[] side = [(0, 190), (13, 236), (16, 317), (144, 390), (144, 410),
            (17, 375), (12, 484), (61, 521), (61, 537), (0, 515)];
        foreach (int sign in new[] { -1, 1 })
            for (var i = 1; i < side.Length; i++)
                Stroke(245 + sign * side[i - 1].X, side[i - 1].Y, 245 + sign * side[i].X, side[i].Y, Kit.Nav);
    }
}
