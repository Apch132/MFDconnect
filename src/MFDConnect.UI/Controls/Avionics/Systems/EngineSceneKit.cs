using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Shapes;
using Windows.Foundation;
using Windows.UI;
using Windows.UI.Text;
using ShapePath = Microsoft.UI.Xaml.Shapes.Path;

namespace MFDConnect.UI.Controls.Avionics.Systems;

/// <summary>
/// Shared drawing kit for the four frozen ENGINE wireframes (016.7.1C).
/// <para>
/// All brushes are created once and shared, all geometry is built once at composition time,
/// and nothing here allocates per frame. Parts mutate transforms, opacities, sizes and text
/// only — see <see cref="EngineScenePart"/>.
/// </para>
/// <para>
/// Coordinates are expressed in the 768 × 768 useful MFD area. The frozen wireframes are
/// 1024 × 1024, so every measured reference coordinate is scaled by <see cref="MockupScale"/>.
/// </para>
/// </summary>
internal static class EngineSceneKit
{
    /// <summary>Useful MFD area edge, in pixels.</summary>
    public const double Canvas = 768;

    /// <summary>Frozen wireframe edge, in pixels.</summary>
    public const double MockupCanvas = 1024;

    /// <summary>Scale from frozen wireframe coordinates to the 768 × 768 useful area.</summary>
    public const double MockupScale = Canvas / MockupCanvas;

    /// <summary>Horizontal reserve for the shell OSB label strips (left and right).</summary>
    public const double OsbSideReserve = 56;

    /// <summary>Vertical reserve for the shell OSB label strips (top and bottom).</summary>
    public const double OsbVerticalReserve = 28;

    /// <summary>Scales a measured wireframe coordinate into scene space.</summary>
    public static double M(double mockupValue) => mockupValue * MockupScale;

    // ---- Palette (shared instances — never allocate a brush per frame) -------------------------

    public static SolidColorBrush Green { get; } = Freeze(0xFF, 0x5D, 0xFF, 0x91);

    public static SolidColorBrush GreenDim { get; } = Freeze(0xFF, 0x2A, 0x8F, 0x56);

    public static SolidColorBrush GreenFaint { get; } = Freeze(0x40, 0x5D, 0xFF, 0x91);

    public static SolidColorBrush GreenWash { get; } = Freeze(0x1E, 0x5D, 0xFF, 0x91);

    public static SolidColorBrush Nav { get; } = Freeze(0xFF, 0x61, 0xEA, 0xFF);

    public static SolidColorBrush NavDim { get; } = Freeze(0xFF, 0x2A, 0x8A, 0x96);

    public static SolidColorBrush NavFaint { get; } = Freeze(0x40, 0x61, 0xEA, 0xFF);

    public static SolidColorBrush NavWash { get; } = Freeze(0x1E, 0x61, 0xEA, 0xFF);

    public static SolidColorBrush Caution { get; } = Freeze(0xFF, 0xE0, 0x91, 0x1E);

    public static SolidColorBrush CautionDim { get; } = Freeze(0xFF, 0x9A, 0x64, 0x14);

    public static SolidColorBrush CautionWash { get; } = Freeze(0x28, 0xE0, 0x91, 0x1E);

    public static SolidColorBrush Warning { get; } = Freeze(0xFF, 0xE0, 0x45, 0x45);

    public static SolidColorBrush Ink { get; } = Freeze(0xFF, 0xE8, 0xF0, 0xEC);

    public static SolidColorBrush InkMuted { get; } = Freeze(0xFF, 0x8A, 0xA3, 0x94);

    public static SolidColorBrush InkDim { get; } = Freeze(0xFF, 0x5F, 0x73, 0x67);

    public static SolidColorBrush Flame { get; } = Freeze(0xFF, 0xFF, 0x8C, 0x28);

    public static SolidColorBrush FlameCore { get; } = Freeze(0xFF, 0xFF, 0xC2, 0x6A);

    /// <summary>
    /// Monospaced stack for numeric readouts. Required for wireframe fidelity and, more
    /// importantly, for constant digit width — a proportional font makes live values jitter
    /// horizontally on every update.
    /// </summary>
    public static FontFamily ValueFont { get; } = new("Cascadia Mono, Consolas, Segoe UI Variable");

    public static FontFamily LabelFont { get; } = new("Cascadia Mono, Consolas, Segoe UI Variable");

    // ---- Text ---------------------------------------------------------------------------------

    /// <summary>
    /// Adds a horizontally centred text block. The text lives in a fixed-width canvas child so
    /// the centre stays stable whatever the string length — no measure pass, no layout jitter.
    /// </summary>
    public static TextBlock CenteredText(
        Canvas host,
        string text,
        double centerX,
        double top,
        double fontSize,
        Brush brush,
        double slotWidth = 240,
        FontWeight? weight = null,
        double letterSpacing = 0)
    {
        var block = new TextBlock
        {
            Text = text,
            FontSize = fontSize,
            FontFamily = LabelFont,
            Foreground = brush,
            Width = slotWidth,
            TextAlignment = TextAlignment.Center,
            CharacterSpacing = (int)(letterSpacing * 1000),
        };

        if (weight is { } w)
        {
            block.FontWeight = w;
        }

        Microsoft.UI.Xaml.Controls.Canvas.SetLeft(block, centerX - (slotWidth / 2));
        Microsoft.UI.Xaml.Controls.Canvas.SetTop(block, top);
        host.Children.Add(block);
        return block;
    }

    /// <summary>Adds a left-aligned text block at an absolute position.</summary>
    public static TextBlock Text(
        Canvas host,
        string text,
        double left,
        double top,
        double fontSize,
        Brush brush,
        FontWeight? weight = null)
    {
        var block = new TextBlock
        {
            Text = text,
            FontSize = fontSize,
            FontFamily = LabelFont,
            Foreground = brush,
        };

        if (weight is { } w)
        {
            block.FontWeight = w;
        }

        Microsoft.UI.Xaml.Controls.Canvas.SetLeft(block, left);
        Microsoft.UI.Xaml.Controls.Canvas.SetTop(block, top);
        host.Children.Add(block);
        return block;
    }

    /// <summary>Adds a right-aligned text block whose right edge sits at <paramref name="right"/>.</summary>
    public static TextBlock RightText(
        Canvas host,
        string text,
        double right,
        double top,
        double fontSize,
        Brush brush,
        double slotWidth = 120)
    {
        var block = new TextBlock
        {
            Text = text,
            FontSize = fontSize,
            FontFamily = LabelFont,
            Foreground = brush,
            Width = slotWidth,
            TextAlignment = TextAlignment.Right,
        };
        Microsoft.UI.Xaml.Controls.Canvas.SetLeft(block, right - slotWidth);
        Microsoft.UI.Xaml.Controls.Canvas.SetTop(block, top);
        host.Children.Add(block);
        return block;
    }

    // ---- Primitive shapes ---------------------------------------------------------------------

    public static Line Stroke(
        Canvas host,
        double x1,
        double y1,
        double x2,
        double y2,
        Brush brush,
        double thickness = 1,
        double opacity = 1,
        DoubleCollection? dashes = null)
    {
        var line = new Line
        {
            X1 = x1,
            Y1 = y1,
            X2 = x2,
            Y2 = y2,
            Stroke = brush,
            StrokeThickness = thickness,
            Opacity = opacity,
        };

        if (dashes is not null)
        {
            line.StrokeDashArray = dashes;
        }

        host.Children.Add(line);
        return line;
    }

    public static Rectangle Box(
        Canvas host,
        double left,
        double top,
        double width,
        double height,
        Brush? stroke,
        double thickness = 1,
        Brush? fill = null,
        double radius = 0,
        double opacity = 1)
    {
        var rect = new Rectangle
        {
            Width = Math.Max(0, width),
            Height = Math.Max(0, height),
            Stroke = stroke,
            StrokeThickness = thickness,
            Fill = fill,
            RadiusX = radius,
            RadiusY = radius,
            Opacity = opacity,
        };
        Microsoft.UI.Xaml.Controls.Canvas.SetLeft(rect, left);
        Microsoft.UI.Xaml.Controls.Canvas.SetTop(rect, top);
        host.Children.Add(rect);
        return rect;
    }

    public static Ellipse Circle(
        Canvas host,
        double centerX,
        double centerY,
        double radius,
        Brush? stroke,
        double thickness = 1,
        Brush? fill = null,
        double opacity = 1,
        DoubleCollection? dashes = null)
    {
        var ellipse = new Ellipse
        {
            Width = radius * 2,
            Height = radius * 2,
            Stroke = stroke,
            StrokeThickness = thickness,
            Fill = fill,
            Opacity = opacity,
        };

        if (dashes is not null)
        {
            ellipse.StrokeDashArray = dashes;
        }

        Microsoft.UI.Xaml.Controls.Canvas.SetLeft(ellipse, centerX - radius);
        Microsoft.UI.Xaml.Controls.Canvas.SetTop(ellipse, centerY - radius);
        host.Children.Add(ellipse);
        return ellipse;
    }

    public static Polygon Poly(
        Canvas host,
        Brush? stroke,
        Brush? fill,
        double thickness,
        params Point[] points)
    {
        var polygon = new Polygon
        {
            Stroke = stroke,
            StrokeThickness = thickness,
            Fill = fill,
        };
        foreach (var point in points)
        {
            polygon.Points.Add(point);
        }

        host.Children.Add(polygon);
        return polygon;
    }

    /// <summary>Small filled triangle pointer, used for the limit markers on the wireframes.</summary>
    public static Polygon Pointer(
        Canvas host,
        double tipX,
        double tipY,
        double size,
        Brush fill,
        PointerDirection direction)
    {
        var points = direction switch
        {
            PointerDirection.Right =>
                new[] { new Point(tipX, tipY), new Point(tipX - size, tipY - size * 0.7), new Point(tipX - size, tipY + size * 0.7) },
            PointerDirection.Left =>
                new[] { new Point(tipX, tipY), new Point(tipX + size, tipY - size * 0.7), new Point(tipX + size, tipY + size * 0.7) },
            PointerDirection.Up =>
                new[] { new Point(tipX, tipY), new Point(tipX - size * 0.7, tipY + size), new Point(tipX + size * 0.7, tipY + size) },
            _ =>
                new[] { new Point(tipX, tipY), new Point(tipX - size * 0.7, tipY - size), new Point(tipX + size * 0.7, tipY - size) },
        };

        return Poly(host, null, fill, 0, points);
    }

    // ---- Arcs ---------------------------------------------------------------------------------

    /// <summary>
    /// Builds an arc path. Angles are in degrees, 0° pointing right and growing clockwise,
    /// matching the gauge sweeps measured on the wireframes.
    /// </summary>
    public static ShapePath Arc(
        Canvas host,
        double centerX,
        double centerY,
        double radius,
        double startDegrees,
        double sweepDegrees,
        Brush brush,
        double thickness,
        double opacity = 1)
    {
        var path = new ShapePath
        {
            Stroke = brush,
            StrokeThickness = thickness,
            StrokeLineJoin = PenLineJoin.Round,
            StrokeStartLineCap = PenLineCap.Round,
            StrokeEndLineCap = PenLineCap.Round,
            Data = ArcGeometry(centerX, centerY, radius, startDegrees, sweepDegrees),
            Opacity = opacity,
        };
        host.Children.Add(path);
        return path;
    }

    public static PathGeometry ArcGeometry(
        double centerX,
        double centerY,
        double radius,
        double startDegrees,
        double sweepDegrees)
    {
        var figure = new PathFigure
        {
            StartPoint = OnCircle(centerX, centerY, radius, startDegrees),
            IsClosed = false,
        };
        figure.Segments.Add(new ArcSegment
        {
            Point = OnCircle(centerX, centerY, radius, startDegrees + sweepDegrees),
            Size = new Size(radius, radius),
            SweepDirection = sweepDegrees >= 0 ? SweepDirection.Clockwise : SweepDirection.Counterclockwise,
            IsLargeArc = Math.Abs(sweepDegrees) > 180,
        });
        var geometry = new PathGeometry();
        geometry.Figures.Add(figure);
        return geometry;
    }

    /// <summary>
    /// Creates an arc whose sweep is mutated per frame by moving the existing
    /// <see cref="ArcSegment"/> endpoint. No geometry is rebuilt.
    /// </summary>
    public static MutableArc MutableArc(
        Canvas host,
        double centerX,
        double centerY,
        double radius,
        double startDegrees,
        double maxSweepDegrees,
        Brush brush,
        double thickness)
    {
        var segment = new ArcSegment
        {
            Point = OnCircle(centerX, centerY, radius, startDegrees),
            Size = new Size(radius, radius),
            SweepDirection = maxSweepDegrees >= 0 ? SweepDirection.Clockwise : SweepDirection.Counterclockwise,
            IsLargeArc = false,
        };
        var figure = new PathFigure
        {
            StartPoint = OnCircle(centerX, centerY, radius, startDegrees),
            IsClosed = false,
        };
        figure.Segments.Add(segment);
        var geometry = new PathGeometry();
        geometry.Figures.Add(figure);
        var path = new ShapePath
        {
            Stroke = brush,
            StrokeThickness = thickness,
            StrokeStartLineCap = PenLineCap.Flat,
            StrokeEndLineCap = PenLineCap.Flat,
            Data = geometry,
        };
        host.Children.Add(path);
        return new MutableArc(path, segment, centerX, centerY, radius, startDegrees, maxSweepDegrees);
    }

    /// <summary>Adds evenly spaced radial ticks along an arc (minor + major lengths).</summary>
    public static void ArcTicks(
        Canvas host,
        double centerX,
        double centerY,
        double radius,
        double startDegrees,
        double sweepDegrees,
        int intervals,
        int majorEvery,
        Brush brush,
        double minorLength,
        double majorLength,
        double thickness = 1,
        bool outward = true)
    {
        for (var i = 0; i <= intervals; i++)
        {
            var t = intervals == 0 ? 0 : (double)i / intervals;
            var angle = startDegrees + (sweepDegrees * t);
            var isMajor = majorEvery > 0 && i % majorEvery == 0;
            var length = isMajor ? majorLength : minorLength;
            var inner = outward ? radius : radius - length;
            var outer = outward ? radius + length : radius;
            var a = OnCircle(centerX, centerY, inner, angle);
            var b = OnCircle(centerX, centerY, outer, angle);
            Stroke(host, a.X, a.Y, b.X, b.Y, brush, isMajor ? thickness + 0.4 : thickness, isMajor ? 1 : 0.75);
        }
    }

    public static Point OnCircle(double centerX, double centerY, double radius, double degrees)
    {
        var radians = degrees * Math.PI / 180.0;
        return new Point(
            centerX + (radius * Math.Cos(radians)),
            centerY + (radius * Math.Sin(radians)));
    }

    public static DoubleCollection Dashes(params double[] pattern)
    {
        var collection = new DoubleCollection();
        foreach (var value in pattern)
        {
            collection.Add(value);
        }

        return collection;
    }

    /// <summary>Exponential approach towards a target, frame-rate independent.</summary>
    public static double Approach(double current, double target, double dtSeconds, double rate) =>
        current + ((target - current) * Math.Clamp(dtSeconds * rate, 0, 1));

    private static SolidColorBrush Freeze(byte a, byte r, byte g, byte b) =>
        new(Color.FromArgb(a, r, g, b));
}

/// <summary>Direction a <see cref="EngineSceneKit.Pointer"/> triangle points to.</summary>
internal enum PointerDirection
{
    Right,
    Left,
    Up,
    Down,
}

/// <summary>An arc whose sweep can be updated without rebuilding geometry.</summary>
internal sealed class MutableArc(
    ShapePath path,
    ArcSegment segment,
    double centerX,
    double centerY,
    double radius,
    double startDegrees,
    double maxSweepDegrees)
{
    private double _lastFraction = double.NaN;

    public ShapePath Path { get; } = path;

    /// <summary>Sets the filled fraction (0–1). No-op when the change is sub-pixel.</summary>
    public void SetFraction(double fraction)
    {
        var clamped = Math.Clamp(fraction, 0, 1);
        if (!double.IsNaN(_lastFraction) && Math.Abs(clamped - _lastFraction) < 0.0004)
        {
            return;
        }

        _lastFraction = clamped;
        var sweep = maxSweepDegrees * clamped;
        segment.Point = EngineSceneKit.OnCircle(centerX, centerY, radius, startDegrees + sweep);
        segment.IsLargeArc = Math.Abs(sweep) > 180;
        Path.Visibility = clamped <= 0.0005 ? Visibility.Collapsed : Visibility.Visible;
    }
}

/// <summary>
/// A composable piece of an ENGINE scene. Parts build their geometry once in the constructor
/// and only mutate cheap properties afterwards.
/// </summary>
internal abstract class EngineScenePart
{
    /// <summary>Advances animation state. Called on every compositor frame.</summary>
    public virtual void Advance(double dtSeconds)
    {
    }

    /// <summary>Returns the part to its powered-down visual state.</summary>
    public virtual void ResetVisual()
    {
    }
}
