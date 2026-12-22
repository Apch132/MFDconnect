using System.Globalization;
using MFDConnect.Shared.Models.Mfd;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Shapes;
using K = MFDConnect.UI.Controls.Avionics.Systems.EngineSceneKit;

namespace MFDConnect.UI.Controls.Avionics.Systems;

// Coordinates are relative to the 768 px visible square. Chrome belongs to the shell.
internal sealed class EngineCanvas : Canvas
{
    private readonly Canvas _main = new(), _sys = new();
    private readonly EngineMechanism _mechanism;
    private readonly TextBlock _engine, _state, _mode, _alert, _detail;
    private readonly Dial[] _dials = new Dial[4];
    private readonly Bar[] _strip = new Bar[3], _rows = new Bar[12];
    private readonly TextBlock[] _names = new TextBlock[9], _flags = new TextBlock[9];
    private readonly Canvas[] _cells = new Canvas[4];
    private readonly TextBlock[] _states = new TextBlock[4], _power = new TextBlock[4];
    private int _selected = -1;
    public PropulsionFamily Family { get; }

    internal static TextBlock TextAt(Canvas host, double x, double y, double width, double size, Brush ink,
        string text = "", TextAlignment align = TextAlignment.Center)
    {
        var t = K.CenteredText(host, text, x + width / 2, y, size, ink, width);
        t.TextAlignment = align;
        t.TextWrapping = TextWrapping.NoWrap;
        return t;
    }

    private static void Put(TextBlock t, string value, Brush? ink = null)
    {
        if (t.Text != value) t.Text = value;
        if (ink != null && t.Foreground != ink) t.Foreground = ink;
    }

    private static Brush Ink(EngineTone tone) => tone switch
    {
        EngineTone.Active => K.Green,
        EngineTone.Warning => K.Warning,
        EngineTone.Caution => K.Caution,
        EngineTone.Unknown => K.InkMuted,
        _ => K.Ink
    };
    private static string Format(EngineMeter m) =>
        m.Value?.ToString(m.Digits switch { 1 => "F1", 2 => "F2", _ => "F0" }, CultureInfo.InvariantCulture) ?? "N/A";
    private static double Ratio(EngineMeter m) => Math.Clamp((m.Value ?? 0) / m.Scale, 0, 1);

    internal EngineCanvas(PropulsionFamily family, bool civil = false)
    {
        Width = Height = 768;
        Family = family;
        IsHitTestVisible = false;
        TextAt(this, 81, 42, 100, 24, K.Ink, "ENGINE", TextAlignment.Left);
        TextAt(this, 192, 47, 135, 17, K.Nav, family.ToString().ToUpperInvariant(), TextAlignment.Left);
        _engine = TextAt(this, 324, 47, 122, 17, K.Green);
        _state = TextAt(this, 449, 47, 157, 17, K.Green);
        _mode = TextAt(this, 608, 43, 79, 21, K.Nav, "", TextAlignment.Right);
        K.Stroke(this, 81, 81, 687, 81, K.NavDim, 1);
        Children.Add(_main);
        Children.Add(_sys);
        _mechanism = new EngineMechanism(_main, family, civil);
        if (civil) Background = new SolidColorBrush(Windows.UI.Color.FromArgb(255, 8, 24, 40));
        for (int i = 0; i < 4; i++)
        {
            _dials[i] = new Dial(_main, 151 + 155 * i);
            var cell = _cells[i] = new Canvas { Width = 143, Height = 61 };
            SetLeft(cell, 81 + 154 * i); SetTop(cell, 626); Children.Add(cell);
            K.Stroke(cell, 0, 0, 143, 0, K.NavDim, 1);
            TextAt(cell, 7, 5, 35, 16, K.Nav, $"E{i + 1}", TextAlignment.Left);
            _states[i] = TextAt(cell, 40, 5, 98, 15, K.Green, "", TextAlignment.Right);
            _power[i] = TextAt(cell, 3, 29, 137, 17, K.Green);
        }
        K.Stroke(_main, 81, 540, 687, 540, K.NavDim, 1);
        for (int i = 0; i < 3; i++) _strip[i] = new Bar(_main, 81 + 207 * i, 550, true);
        TextAt(_sys, 81, 102, 288, 16, K.Nav, family switch
        {
            PropulsionFamily.Jet => "GAS PATH",
            PropulsionFamily.Helicopter => "DRIVE TRAIN",
            PropulsionFamily.Turboprop => "POWER SECTION",
            _ => "COMBUSTION"
        }, TextAlignment.Left);
        TextAt(_sys, 395, 102, 288, 16, K.Nav, "LUBE / FUEL", TextAlignment.Left);
        for (int i = 0; i < 12; i++) _rows[i] = new Bar(_sys, 81 + i / 6 * 314, 135 + i % 6 * 50, false);
        for (int i = 0; i < 9; i++)
        {
            double x = 81 + i % 3 * 207, y = 458 + i / 3 * 48;
            K.Stroke(_sys, x, y - 5, x + 188, y - 5, K.NavDim, 1);
            _names[i] = TextAt(_sys, x, y, 98, 15, K.InkMuted, "", TextAlignment.Left);
            _flags[i] = TextAt(_sys, x + 96, y, 92, 17, K.Green, "", TextAlignment.Right);
        }
        K.Stroke(this, 81, 691, 687, 691, K.NavDim, 1);
        _alert = TextAt(this, 76, 697, 616, 17, K.Ink);
        _detail = TextAt(this, 76, 720, 616, 14, K.InkMuted);
    }

    internal void Reset() { _selected = -1; _mechanism.Reset(); }
    internal void Advance(double dt) => _mechanism.Advance(dt);

    internal void Apply(EngineMonitorPresentation panel, bool systems)
    {
        if (_selected != panel.Selected) { Reset(); _selected = panel.Selected; }
        var active = panel.Summary[_selected];
        Put(_engine, $"ENG {_selected + 1} / {panel.Summary.Length}");
        string state = active.State;
        if (Family == PropulsionFamily.Turboprop && state == "RUN")
        {
            string extra = panel.Flags[7].Value == "ON" ? "FTHR" : panel.Flags[8].Value == "ON" ? "REV" : panel.Flags[6].Value;
            if (extra != "N/A") state += " · " + extra;
        }
        Put(_state, state, Ink(active.Tone));
        Put(_mode, systems ? "SYS" : "MAIN");
        _main.Visibility = systems ? Visibility.Collapsed : Visibility.Visible;
        _sys.Visibility = systems ? Visibility.Visible : Visibility.Collapsed;
        if (systems)
        {
            for (int i = 0; i < 6; i++) { _rows[i].Apply(panel.Left[i]); _rows[i + 6].Apply(panel.Right[i]); }
            for (int i = 0; i < 9; i++)
            {
                var f = panel.Flags[i];
                Put(_names[i], f.Label);
                Put(_flags[i], f.Value, f.Value == "N/A" ? K.InkMuted : Ink(f.Tone));
            }
        }
        else
        {
            for (int i = 0; i < 4; i++) _dials[i].Apply(panel.Main[i]);
            for (int i = 0; i < 3; i++) _strip[i].Apply(panel.Secondary[i]);
            _mechanism.Update(panel.Motion);
        }
        var urgent = new List<string>();
        var info = new List<string>();
        for (int i = 0; i < 4; i++)
        {
            var cell = _cells[i];
            cell.Visibility = i < panel.Summary.Length ? Visibility.Visible : Visibility.Collapsed;
            if (i >= panel.Summary.Length) continue;
            var s = panel.Summary[i];
            cell.Background = i == panel.Selected ? K.NavWash : null;
            Put(_states[i], s.State, Ink(s.Tone));
            Put(_power[i], s.Power.Label + " " + Format(s.Power), s.Power.Value.HasValue ? K.Green : K.InkMuted);
            string both = string.Join("/", s.Alerts.Where(a => a is "FIRE" or "FAIL"));
            if (both.Length > 0) urgent.Add($"E{i + 1} {both}");
            if (s.Alerts.Any(a => a is not ("FIRE" or "FAIL"))) info.Add($"E{i + 1} CHECK");
        }
        if (panel.OilWarning == true) info.Insert(0, "OIL PRESS");
        string alert = urgent.Count > 0 ? string.Join("  ", urgent) : string.Join("  ", info);
        _alert.FontSize = alert.Length > 52 ? 14 : 17;
        Put(_alert, alert, urgent.Count > 0 ? K.Warning : K.Caution);
        string details = string.Join(" / ", active.Alerts.Where(a => a is not ("FIRE" or "FAIL")));
        if (urgent.Count > 0 && info.Count > 0) details = string.Join(" ", info);
        Put(_detail, details, K.Caution);
    }

    private sealed class Dial
    {
        private readonly TextBlock _label, _value, _unit, _max;
        private readonly MutableArc _arc;
        private readonly Line _marker;
        private readonly RotateTransform _rotation = new();
        internal Dial(Canvas panel, double x)
        {
            K.Arc(panel, x, 172, 60, 140, 260, K.NavFaint, 6);
            _arc = K.MutableArc(panel, x, 172, 60, 140, 260, K.Green, 5);
            K.ArcTicks(panel, x, 172, 54, 140, 260, 20, 5, K.InkMuted, 4, 9, 1, false);
            _marker = K.Stroke(panel, x + 44, 172, x + 66, 172, K.Ink, 3);
            _rotation.CenterX = x; _rotation.CenterY = 172;
            _marker.RenderTransform = _rotation;
            _label = TextAt(panel, x - 50, 137, 100, 16, K.Nav);
            _value = TextAt(panel, x - 59, 155, 118, 30, K.Green);
            _unit = TextAt(panel, x - 38, 192, 76, 14, K.InkMuted);
            TextAt(panel, x - 66, 214, 44, 13, K.InkMuted, "0");
            _max = TextAt(panel, x + 22, 214, 51, 13, K.InkMuted);
        }
        internal void Apply(EngineMeter m)
        {
            Put(_label, m.Label); Put(_value, Format(m), m.Value.HasValue ? K.Green : K.InkMuted);
            Put(_unit, m.Unit); Put(_max, m.Scale.ToString(CultureInfo.InvariantCulture));
            _arc.SetFraction(Ratio(m));
            _marker.Visibility = m.Value.HasValue ? Visibility.Visible : Visibility.Collapsed;
            _rotation.Angle = 140 + 260 * Ratio(m);
        }
    }

    private sealed class Bar
    {
        private readonly TextBlock _label, _value, _unit;
        private readonly Rectangle _bar, _tick;
        private readonly double _start;
        private readonly double _width;
        internal Bar(Canvas host, double x, double y, bool compact)
        {
            _width = compact ? 91 : 288;
            _label = TextAt(host, x, y, 115, 16, compact ? K.Nav : K.Ink, "", TextAlignment.Left);
            _unit = TextAt(host, x + (compact ? 124 : 226), y, 64, 14, K.InkMuted, "", TextAlignment.Right);
            _value = TextAt(host, x + (compact ? 89 : 118), y + (compact ? 22 : -6), compact ? 101 : 109, 22, K.Green, "", TextAlignment.Right);
            double top = y + (compact ? 40 : 28);
            K.Box(host, x, top, _width, 5, null, 0, K.NavFaint);
            _bar = K.Box(host, x, top, 0, 5, null, 0, K.Green);
            if (!compact)
            {
                var black = new SolidColorBrush(Microsoft.UI.Colors.Black);
                for (int i = 1; i < 10; i++) K.Box(host, x + i * _width / 10, top - 1, 2, 7, null, 0, black);
            }
            _start = x - 1;
            _tick = K.Box(host, x, top - 4, 2, 13, null, 0, K.Ink);
        }
        internal void Apply(EngineMeter m)
        {
            Put(_label, m.Label); Put(_unit, m.Unit);
            Put(_value, Format(m), m.Value.HasValue ? K.Green : K.InkMuted);
            _bar.Width = Ratio(m) * _width;
            _tick.Visibility = m.Value.HasValue ? Visibility.Visible : Visibility.Collapsed;
            SetLeft(_tick, _start + _bar.Width);
        }
    }
}

