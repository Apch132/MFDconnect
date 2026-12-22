using System.Runtime.InteropServices.WindowsRuntime;
using MFDConnect.Shared.Models.Mfd;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Imaging;
using Microsoft.UI.Xaml.Shapes;
using Windows.Foundation;
using Windows.UI;
using K = MFDConnect.UI.Controls.Avionics.Systems.EngineSceneKit;
using ShapePath = Microsoft.UI.Xaml.Shapes.Path;

namespace MFDConnect.UI.Controls.Avionics.Systems;

// All model points use the orthographic render's 1160 x 580 reference frame.
// One texture cache per XAML thread. Rotors, phases and effects are per display.
internal sealed class EngineMechanism
{
    [ThreadStatic] private static Dictionary<string, WeakReference<BitmapImage>>? _cache;
    private static BitmapImage Load(string name)
    {
        _cache ??= new();
        if (_cache.TryGetValue(name, out var weak) && weak.TryGetTarget(out var existing)) return existing;
        // Use the same embedded-stream approach as VirtualMfdView. The unpackaged
        // Launcher must not depend on WinUI's referenced-project asset URI layout.
        var resource = $"MFDConnect.Engine.{name}.jpg";
        var image = new BitmapImage();
        try
        {
            using var stream = typeof(EngineMechanism).Assembly.GetManifestResourceStream(resource)
                ?? throw new InvalidOperationException($"Missing ENGINE illustration: {resource}");
            using var input = stream.AsRandomAccessStream();
            image.SetSource(input);
            _cache[name] = new(image);
        }
        catch (Exception ex)
        {
            // Keep the live gauges/effects available if an illustration cannot be decoded.
            System.Diagnostics.Trace.TraceError($"ENGINE illustration {resource}: {ex}");
        }
        return image;
    }
    // Unpack a private CIV copy. Flood only through the exterior matte so
    // black internal blades keep their opacity. PixelBuffer is premultiplied BGRA.
    [ThreadStatic] private static Dictionary<string, WeakReference<WriteableBitmap>>? _civil;
    private static ImageSource Transparent(string name)
    {
        _civil ??= new();
        if (_civil.TryGetValue(name, out var weak) && weak.TryGetTarget(out var existing)) return existing;
        try
        {
            using var stream = typeof(EngineMechanism).Assembly
                .GetManifestResourceStream($"MFDConnect.Engine.{name}.jpg") ?? throw new InvalidDataException(name);
            using var input = stream.AsRandomAccessStream();
            var copy = new WriteableBitmap(1, 1);
            copy.SetSource(input);
            int w = copy.PixelWidth, h = copy.PixelHeight;
            using var buffer = copy.PixelBuffer.AsStream();
            byte[] pixels = new byte[checked(w * h * 4)];
            buffer.ReadExactly(pixels);
            ClearExterior(pixels, w, h);
            buffer.Position = 0;
            buffer.Write(pixels);
            copy.Invalidate();
            _civil[name] = new(copy);
            return copy;
        }
        catch (Exception ex)
        {
            System.Diagnostics.Trace.TraceError($"CIV texture {name}: {ex}");
            return new WriteableBitmap(1, 1);
        }
    }

    internal static void ClearExterior(byte[] pixels, int w, int h)
    {
        var queue = new Queue<int>();
        void Visit(int index)
        {
            int k = index * 4;
            if (pixels[k+3] != 255) return;
            int peak = Math.Max(pixels[k], Math.Max(pixels[k+1], pixels[k+2]));
            if (peak > 30) return;
            int alpha = Math.Clamp((peak - 9) * 255 / 21, 0, 254);
            pixels[k+3] = (byte)alpha;
            for (int c = k; c < k+3; c++) pixels[c] = (byte)Math.Min(alpha, pixels[c]);
            queue.Enqueue(index);
        }
        for (int x=0; x<w; x++) { Visit(x); Visit((h-1)*w+x); }
        for (int y=0; y<h; y++) { Visit(y*w); Visit(y*w+w-1); }
        while (queue.TryDequeue(out var i))
        {
            if (i%w > 0) Visit(i-1);
            if (i%w < w-1) Visit(i+1);
            if (i>=w) Visit(i-w);
            if (i<w*(h-1)) Visit(i+w);
        }
    }

    private readonly Canvas _model = new() { Width = 1160, Height = 580 };
    private readonly PropulsionFamily _family;
    private readonly ImageSource[] _frames;
    private readonly Image _low = new(), _high = new();
    private readonly Rotor? _prop, _rotor, _second;
    private readonly Canvas _thermal = new(), _combustion = new(), _plume = new(), _fire = new();
    private readonly List<(ShapePath Path, CompositeTransform Motion)> _flames = [];
    private readonly List<(Ellipse Cloud, TranslateTransform Motion)> _smoke = [];
    private readonly List<(Rectangle Line, TranslateTransform Motion)> _flow = [];
    private readonly List<Rectangle> _exhaust = [];
    private readonly TextBlock _missing;
    private EngineMotion? _motion;
    private double _lpRate, _hpRate;
    private double _phaseLow, _phaseHigh, _heat, _boost, _clock;

    internal EngineMechanism(Canvas host, PropulsionFamily family, bool civil = false)
    {
        _family = family;
        bool jet = family == PropulsionFamily.Jet, tp = family == PropulsionFamily.Turboprop;
        var viewport = Add(host, new Canvas
        {
            Width = 632,
            Height = 302,
            Clip = new RectangleGeometry { Rect = new Rect(0, 0, 632, 302) }
        }, 68, 236);
        double scale = jet ? .51 : tp ? .528 : family == PropulsionFamily.Piston ? .519 : .487;
        _model.RenderTransform = new ScaleTransform { ScaleX = scale, ScaleY = scale };
        Add(viewport, _model, (jet ? 350 : family == PropulsionFamily.Helicopter ? 368 : 384) - 68 - 580 * scale, 150 - 290 * scale);
        ImageSource Frame(string name) => civil ? Transparent(name) : Load(name);
        _frames = jet || tp ? Enumerable.Range(0, 8).Select(i => Frame((jet ? "jet" : "prop") + i)).ToArray()
            : [Frame(family == PropulsionFamily.Piston ? "piston" : "heli")];
        foreach (var img in new[] { _low, _high })
        {
            img.Width = 1160; img.Height = 580; img.Stretch = Stretch.Fill;
            img.Source = _frames[0]; Add(_model, img, 0, 0);
        }
        if (jet || tp) _high.Clip = new RectangleGeometry { Rect = new Rect(jet ? 482 : 584, 0, jet ? 279 : 312, 580) };
        else _high.Visibility = Visibility.Collapsed;
        if (tp) _prop = new Rotor(_model, 173, 327, 244, 5, .43, .21, 1);
        if (family == PropulsionFamily.Piston) _prop = new Rotor(_model, 218, 395, 181, 3, .56, .21, 1);
        if (family == PropulsionFamily.Helicopter)
        {
            _rotor = new Rotor(_model, 517, 123, 461, 4, 1, -.05, .203);
            _second = new Rotor(_model, 1080, 233, 139, 4, .97, .04, 1);
        }

        Add(_model, _thermal, 0, 0); Add(_model, _combustion, 0, 0); Add(_model, _plume, 0, 0);
        if (jet || tp)
        {
            double x = jet ? 655 : 777;
            Glow(_thermal, x, 284, 218, 198, 255, 124, 39);
            Glow(_thermal, x + 110, 275, 208, 210, 212, 87, 19);
            Glow(_thermal, x + (jet ? 319 : 194), 253, 212, 196, 135, 73, 28);
            for (int i = 0; i < 7; i++) Glow(_combustion, x, 214 + i * 23, 105, 19, 255, 170, 54);
            for (int i = 0; jet && i < 14; i++)
            {
                var move = new TranslateTransform();
                var stroke = K.Box(_model, 0, 227 + i * 14, 71, 2, null, 0, K.Nav);
                stroke.RenderTransform = move;
                stroke.Opacity = 0;
                _flow.Add((stroke, move));
            }
            if (jet)
            {
                for (int i = -9; i <= 9; i++)
                {
                    var jetLine = K.Box(_model, 1025, 248 + i * 9, 1, 2, null, 0, K.Nav);
                    jetLine.Opacity = 0;
                    _exhaust.Add(jetLine);
                }
                Glow(_plume, 1105, 244, 218, 210, 74, 96, 255);
                for (int i = 0; i < 4; i++)
                {
                    Glow(_plume, 1090 + i * 51, 245 - i * 4, 111, 144 - i * 24, 124, 100, 255);
                    Glow(_plume, 1090 + i * 51, 245 - i * 4, 88, 61 - i * 9, 255, 191, 145);
                }
            }
        }
        else if (_prop != null)
        {
            for (int i = 0; i < 3; i++)
            {
                Glow(_thermal, 554 + i * 130, 302 - i * 22, 166, 172, 221, 115, 42);
                Glow(_thermal, 588 + i * 130, 428 - i * 22, 97, 181, 231, 96, 44);
            }
            Glow(_thermal, 840, 415, 420, 81, 181, 85, 40);
        }
        else
        {
            Glow(_thermal, 335, 368, 250, 209, 255, 116, 39);
            Glow(_thermal, 371, 269, 147, 109, 245, 105, 39);
        }
        Add(_model, _fire, jet ? 646 : tp ? 764 : _prop != null ? 660 : 301, jet ? 284 : tp ? 278 : _prop != null ? 304 : 354);
        Glow(_fire, 0, -12, 350, 230, 255, 55, 8);
        for (int i = 0; i < 7; i++)
        {
            var cloud = Glow(_fire, 0, -74, 145, 111, 162, 177, 183);
            var move = new TranslateTransform();
            cloud.RenderTransform = move; _smoke.Add((cloud, move));
        }
        var brush = Gradient(Color.FromArgb(0, 190, 20, 0), Color.FromArgb(244, 255, 76, 0), Color.FromArgb(255, 255, 232, 99));
        for (int i = 0; i < 17; i++)
        {
            var path = new PathFigure { StartPoint = new(-23, 0), IsClosed = true };
            path.Segments.Add(new BezierSegment { Point1 = new(-44, -62), Point2 = new(51, -65), Point3 = new(18, -165) });
            path.Segments.Add(new BezierSegment { Point1 = new(48, -94), Point2 = new(34, -51), Point3 = new(22, 0) });
            var geometry = new PathGeometry(); geometry.Figures.Add(path);
            var tx = new CompositeTransform();
            var flame = Add(_fire, new ShapePath { Data = geometry, Fill = brush, RenderTransform = tx }, Math.Sin(i * 36) * 83, 12 * Math.Sin(i * 5));
            _flames.Add((flame, tx));
        }
        _missing = EngineCanvas.TextAt(viewport, 176, 132, 280, 18, K.Ink, "DATA N/A");
        Reset();
    }

    private static T Add<T>(Canvas host, T child, double x, double y) where T : FrameworkElement
    {
        Canvas.SetLeft(child, x); Canvas.SetTop(child, y); host.Children.Add(child); return child;
    }

    private static LinearGradientBrush Gradient(params Color[] colors)
    {
        var g = new LinearGradientBrush { StartPoint = new(.5, 0), EndPoint = new(.5, 1) };
        for (int i = 0; i < colors.Length; i++) g.GradientStops.Add(new GradientStop { Color = colors[i], Offset = (double)i / (colors.Length - 1) });
        return g;
    }

    private static Ellipse Glow(Canvas host, double x, double y, double w, double h, byte red, byte green, byte blue)
    {
        var brush = new RadialGradientBrush();
        brush.GradientStops.Add(new GradientStop { Color = Color.FromArgb(226, red, green, blue), Offset = 0 });
        brush.GradientStops.Add(new GradientStop { Color = Color.FromArgb(0, red, green, blue), Offset = 1 });
        return Add(host, new Ellipse { Width = w, Height = h, Fill = brush }, x - w / 2, y - h / 2);
    }

    internal void Reset()
    {
        _motion = null;
        _lpRate = _hpRate = _phaseLow = _phaseHigh = _clock = _heat = _boost = 0;
        _plume.Opacity = _combustion.Opacity = _thermal.Opacity = _fire.Opacity = 0;
        _low.Source = _high.Source = _frames[0];
        foreach (var item in _flow) item.Line.Opacity = 0;
        foreach (var line in _exhaust) line.Opacity = 0;
        _prop?.Reset(); _rotor?.Reset(); _second?.Reset();
    }

    internal void Update(EngineMotion next)
    {
        bool missing = next.Low == null && next.High == null && next.Prop == null && next.Rotor == null &&
            next.SecondaryRotor == null && next.HeatC == null && !next.Fire;
        _missing.Visibility = missing ? Visibility.Visible : Visibility.Collapsed;
        _model.Opacity = missing ? .34 : 1;
        _motion = next;
        _fire.Opacity = next.Fire ? 1 : 0;
        if (next.Fire || next.Afterburner == null) _boost = _plume.Opacity = 0;
        if (next.Burning != true) _combustion.Opacity = 0;
        if (next.HeatC == null) _heat = 0;
    }

    // Visual angular rates are deliberately slowed to avoid strobing. No value feeds telemetry.
    internal void Advance(double dt)
    {
        if (_motion is not { } m) return;
        dt = Math.Clamp(dt, 0, .08);
        _clock += dt;
        if (_frames.Length > 1)
        {
            static double Rate(double? rpm) => Math.Clamp((rpm ?? 0) / 100, 0, 1.5);
            _lpRate = m.Low is null ? 0 : K.Approach(_lpRate, Rate(m.Low), dt, 5);
            _hpRate = m.High is null ? 0 : K.Approach(_hpRate, Rate(m.High), dt, 6);
            _phaseLow = (_phaseLow + dt * _lpRate * 1.72) % 1;
            _phaseHigh = (_phaseHigh + dt * _hpRate * 2.83) % 1;
            var lp = _frames[(int)(_phaseLow * 8)];
            var hp = _frames[(int)(_phaseHigh * 8)];
            if (_low.Source != lp) _low.Source = lp;
            if (_high.Source != hp) _high.Source = hp;
            for (int i = 0; i < _flow.Count; i++)
            {
                var part = _flow[i];
                part.Motion.X = -51 + ((_phaseLow + i * .328) % 1) * 162;
                part.Line.Opacity = .5 * Rate(m.Low);
            }
        }
        for (int i = 0; i < _exhaust.Count; i++)
        {
            var line = _exhaust[i];
            double strength = Math.Clamp((m.NozzleThrust ?? 0) / 100, 0, 1);
            line.Opacity = m.Fire ? 0 : strength * (.12 + .05 * Math.Sin(_clock * 15 + i * 36));
            line.Width = (160 + 120 * _boost) * (1 + .11 * Math.Sin(_clock * 15 + i * 36));
        }
        _prop?.Advance(dt, m.Prop, 1800, m.Pitch, m.Feather);
        _rotor?.Advance(dt, m.Rotor, 390, null, null);
        _second?.Advance(dt, m.SecondaryRotor, 1800, null, null, m.TailPitch);
        // Tint only. The saturation point is not an alarm threshold.
        double heat = Math.Clamp((m.HeatC ?? 0) / (_family == PropulsionFamily.Piston ? 245 : 920), 0, 1);
        _heat = K.Approach(_heat, heat, dt, heat > _heat ? 3 : .8);
        _thermal.Opacity = _heat * .8;
        _combustion.Opacity = m.Burning == true ? .41 + .08 * Math.Sin(_clock * 9) : 0;
        _boost = K.Approach(_boost, m.Afterburner == true ? 1 : 0, dt, 4);
        _plume.Opacity = m.Fire ? 0 : _boost * (.91 + .06 * Math.Sin(_clock * 17));
        if (!m.Fire) return;
        for (int i = 0; i < _flames.Count; i++)
        {
            double phase = _clock * 7 + i * 81.3;
            var (path, tx) = _flames[i];
            tx.ScaleY = .76 + .41 * Math.Sin(phase * .64);
            tx.ScaleX = .94 + .28 * Math.Cos(phase);
            tx.Rotation = 9 + 13 * Math.Sin(phase * .9);
            path.Opacity = .73 + .24 * Math.Cos(phase * .7);
        }
        for (int i = 0; i < _smoke.Count; i++)
        {
            var (cloud, tx) = _smoke[i];
            double t = (_clock * .54 + i / 7d) % 1;
            tx.X = 58 * t + 39 * Math.Sin(i * 7 + t); tx.Y = -158 * t; cloud.Opacity = .32 * (1 - t);
        }
    }

    private sealed class Rotor
    {
        private readonly RotateTransform _turn = new();
        private readonly Canvas _blades;
        private readonly Ellipse _disk;
        private readonly List<ScaleTransform> _pitch = [];
        private double _speed;

        internal Rotor(Canvas host, double x, double y, double radius, int count, double sx, double shear, double sy)
        {
            var plane = Add(host, new Canvas
            {
                RenderTransform = new MatrixTransform
                { Matrix = new Matrix(sx, shear, 0, sy, 0, 0) }
            }, x, y);
            _disk = Add(plane, new Ellipse
            {
                Width = 2 * radius,
                Height = 2 * radius,
                Fill = new SolidColorBrush(Color.FromArgb(65, 153, 187, 209)),
                Stroke = K.CautionDim,
                StrokeThickness = 3
            }, -radius, -radius);
            _blades = Add(plane, new Canvas { RenderTransform = _turn }, 0, 0);
            double w = radius * (sy < 1 ? .04 : .105);
            var metal = new LinearGradientBrush { StartPoint = new(0, 0), EndPoint = new(1, 0) };
            byte[] shades = [31, 122, 55, 163, 36];
            for (int j = 0; j < 5; j++) metal.GradientStops.Add(new GradientStop
            { Offset = j * .25, Color = Color.FromArgb(255, shades[j], (byte)(shades[j] + 13), (byte)(shades[j] + 24)) });
            for (int i = 0; i < count; i++)
            {
                var arm = Add(_blades, new Canvas { RenderTransform = new RotateTransform { Angle = 360d * i / count } }, 0, 0);
                var tx = new ScaleTransform(); _pitch.Add(tx);
                var blade = Add(arm, new Canvas { RenderTransform = tx }, 0, 0);
                var fig = new PathFigure { StartPoint = new(-w * .4, 0), IsClosed = true };
                fig.Segments.Add(new BezierSegment { Point1 = new(-w * .45, -radius * .32), Point2 = new(-w * 1.35, -radius * .46), Point3 = new(-w * .22, -radius * .985) });
                fig.Segments.Add(new LineSegment { Point = new(w * .69, -radius) });
                fig.Segments.Add(new BezierSegment { Point1 = new(w, -radius * .56), Point2 = new(w * 1.54, -radius * .39), Point3 = new(w * .4, 0) });
                var geo = new PathGeometry(); geo.Figures.Add(fig);
                Add(blade, new ShapePath { Data = geo, Fill = metal }, 0, 0);
                K.Box(blade, -w * .22, -radius * .984, w * .91, radius * .037, null, 0, K.Caution);
                K.Box(blade, -w * .47, -radius * .24, w * .95, radius * .15, null, 0, K.InkMuted);
            }
            double hub = Math.Min(43, radius * .16);
            Add(plane, new Ellipse
            {
                Width = hub * 2,
                Height = hub * 2,
                Fill = Gradient(
                Color.FromArgb(255, 218, 231, 241), Color.FromArgb(255, 47, 63, 80), Color.FromArgb(255, 114, 140, 159))
            }, -hub, -hub);
        }
        internal void Reset() { _speed = 0; _turn.Angle = 0; _disk.Opacity = 0; }
        internal void Advance(double dt, double? rpm, double visualRate, double? pitch, bool? feather, double? tailPitch = null)
        {
            _speed = rpm == null ? 0 : K.Approach(_speed, Math.Clamp(rpm.Value / visualRate, 0, 1.5), dt, 5);
            _turn.Angle = (_turn.Angle + dt * _speed * 780) % 360;
            double blend = Math.Clamp((_speed - .13) * 1.1, 0, 1);
            _disk.Opacity = blend;
            _blades.Opacity = rpm == null ? .32 : 1 - .73 * blend;
            double width = tailPitch.HasValue ? .4 + .6 * Math.Clamp(Math.Abs(tailPitch.Value), 0, 1)
                : feather == true ? .2 : pitch.HasValue ? .24 + .76 * Math.Abs(Math.Cos(pitch.Value * Math.PI / 180)) : 1;
            foreach (var tx in _pitch) tx.ScaleX = width;
        }
    }
}

