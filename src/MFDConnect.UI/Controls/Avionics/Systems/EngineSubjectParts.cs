using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Shapes;
using Windows.Foundation;
using ShapePath = Microsoft.UI.Xaml.Shapes.Path;

namespace MFDConnect.UI.Controls.Avionics.Systems;

/// <summary>
/// A rotating disc drawn edge-on. Used for every compressor / turbine stage of the jet cutaway:
/// a spoked circle is rotated, then flattened horizontally, which reads as a spinning stage in
/// side view. One <see cref="RotateTransform"/> per stage is mutated per frame — no geometry is
/// rebuilt and nothing is allocated.
/// </summary>
internal sealed class EdgeOnDisc
{
    private readonly RotateTransform _rotate;

    public EdgeOnDisc(
        Canvas host,
        double centerX,
        double centerY,
        double radius,
        double flatten,
        int blades,
        Brush stroke,
        double thickness = 1.2,
        Brush? rim = null)
    {
        ArgumentNullException.ThrowIfNull(host);

        var disc = new Canvas { Width = radius * 2, Height = radius * 2 };
        _rotate = new RotateTransform { CenterX = radius, CenterY = radius };
        disc.RenderTransform = new TransformGroup
        {
            Children =
            {
                _rotate,
                new ScaleTransform { CenterX = radius, CenterY = radius, ScaleX = flatten, ScaleY = 1 },
            },
        };

        disc.Children.Add(new Ellipse
        {
            Width = radius * 2,
            Height = radius * 2,
            Stroke = rim ?? stroke,
            StrokeThickness = thickness,
        });

        for (var i = 0; i < blades; i++)
        {
            var angle = i * (Math.PI * 2 / blades);
            disc.Children.Add(new Line
            {
                X1 = radius + (radius * 0.16 * Math.Cos(angle)),
                Y1 = radius + (radius * 0.16 * Math.Sin(angle)),
                X2 = radius + (radius * 0.97 * Math.Cos(angle)),
                Y2 = radius + (radius * 0.97 * Math.Sin(angle)),
                Stroke = stroke,
                StrokeThickness = thickness,
            });
        }

        Canvas.SetLeft(disc, centerX - radius);
        Canvas.SetTop(disc, centerY - radius);
        host.Children.Add(disc);
    }

    public double Angle
    {
        get => _rotate.Angle;
        set => _rotate.Angle = value;
    }
}

/// <summary>
/// Jet turbine cutaway from the frozen jet wireframe: intake cone, fan, LP and HP compressor
/// stages, combustor, turbine stages, exhaust cone and nozzle.
/// <para>
/// N1 drives the fan and LP stages, N2 the HP stages, so the two spools visibly turn at
/// different speeds whenever both values are present. When only N1 exists the HP stages follow
/// N1 rather than standing still — documented as illustrative, not a second measurement.
/// </para>
/// </summary>
internal sealed class TurbineCutawayPart : EngineScenePart
{
    private readonly EdgeOnDisc[] _lpStages;
    private readonly EdgeOnDisc[] _hpStages;
    private readonly List<Polygon> _exhaustArrows = [];
    private readonly List<Line> _flowLines = [];
    private readonly Ellipse _combustorGlow;
    private readonly ShapePath _spinUpper;
    private readonly ShapePath _spinLower;
    private double _lpAngle;
    private double _hpAngle;
    private double _lpVisual;
    private double _hpVisual;
    private double _lpTarget;
    private double _hpTarget;
    private double _phase;
    private bool _n2Measured;

    public TurbineCutawayPart(Canvas host, double left, double centerY, double width, double height)
    {
        ArgumentNullException.ThrowIfNull(host);

        var right = left + width;
        var halfHeight = height / 2;
        var axisY = centerY;

        // --- Casing profile (top half then mirrored bottom half) --------------------------------
        var fanX = left + (width * 0.16);
        var coreStartX = left + (width * 0.30);
        var coreEndX = left + (width * 0.56);
        var turbineX = left + (width * 0.72);
        var nozzleX = left + (width * 0.86);

        var fanRadius = halfHeight * 0.96;
        var coreRadius = halfHeight * 0.40;
        var turbineRadius = halfHeight * 0.78;
        var nozzleRadius = halfHeight * 0.52;

        DrawCasing(host, left, axisY, fanX, coreStartX, coreEndX, turbineX, nozzleX, right, fanRadius, coreRadius, turbineRadius, nozzleRadius);

        // --- Axis ------------------------------------------------------------------------------
        EngineSceneKit.Stroke(host, left - 20, axisY, right + 12, axisY, EngineSceneKit.NavDim, 1, 0.8, EngineSceneKit.Dashes(14, 5, 3, 5));

        // --- Intake cone -----------------------------------------------------------------------
        EngineSceneKit.Poly(host, EngineSceneKit.Nav, EngineSceneKit.NavWash, 1.6,
            new Point(left, axisY),
            new Point(fanX - 6, axisY - (fanRadius * 0.34)),
            new Point(fanX - 6, axisY + (fanRadius * 0.34)));

        // --- Fan + LP stages -------------------------------------------------------------------
        _lpStages =
        [
            new EdgeOnDisc(host, fanX, axisY, fanRadius * 0.98, 0.20, 14, EngineSceneKit.Nav, 1.3, EngineSceneKit.Nav),
            new EdgeOnDisc(host, coreStartX + (width * 0.03), axisY, coreRadius * 0.92, 0.16, 10, EngineSceneKit.Nav, 1.1),
            new EdgeOnDisc(host, turbineX + (width * 0.055), axisY, turbineRadius * 0.80, 0.18, 12, EngineSceneKit.Nav, 1.2),
        ];

        // --- HP compressor / turbine stages ----------------------------------------------------
        var hpStages = new List<EdgeOnDisc>();
        for (var i = 0; i < 7; i++)
        {
            var x = coreStartX + (width * 0.075) + (i * (coreEndX - coreStartX - (width * 0.06)) / 6.0);
            hpStages.Add(new EdgeOnDisc(host, x, axisY, coreRadius * (0.86 - (i * 0.045)), 0.13, 8, EngineSceneKit.Nav, 1));
        }

        hpStages.Add(new EdgeOnDisc(host, turbineX - (width * 0.015), axisY, coreRadius * 0.78, 0.14, 8, EngineSceneKit.Nav, 1.1));
        _hpStages = [.. hpStages];

        // --- Combustor -------------------------------------------------------------------------
        _combustorGlow = EngineSceneKit.Circle(
            host,
            (coreEndX + turbineX) / 2,
            axisY,
            coreRadius * 0.62,
            EngineSceneKit.Flame,
            1.2,
            EngineSceneKit.CautionWash,
            0.25);

        // --- Exhaust flow arrows ---------------------------------------------------------------
        for (var i = 0; i < 5; i++)
        {
            var y = axisY - (nozzleRadius * 0.72) + (i * nozzleRadius * 0.36);
            var line = EngineSceneKit.Stroke(host, right + 6, y, right + 44, y, EngineSceneKit.Flame, 1.8, 0.5);
            _flowLines.Add(line);
            var arrow = EngineSceneKit.Pointer(host, right + 52, y, 8, EngineSceneKit.Flame, PointerDirection.Right);
            arrow.Opacity = 0.5;
            _exhaustArrows.Add(arrow);
        }

        // --- Rotation direction indicators (dashed arcs above and below the core) ---------------
        _spinUpper = EngineSceneKit.Arc(host, (fanX + coreEndX) / 2, axisY, halfHeight * 1.12, 212, 78, EngineSceneKit.Green, 1.6, 0.35);
        _spinUpper.StrokeDashArray = EngineSceneKit.Dashes(8, 6);
        _spinLower = EngineSceneKit.Arc(host, (fanX + coreEndX) / 2, axisY, halfHeight * 1.12, 70, 78, EngineSceneKit.Green, 1.6, 0.35);
        _spinLower.StrokeDashArray = EngineSceneKit.Dashes(8, 6);
        EngineSceneKit.Pointer(host, EngineSceneKit.OnCircle((fanX + coreEndX) / 2, axisY, halfHeight * 1.12, 212).X, EngineSceneKit.OnCircle((fanX + coreEndX) / 2, axisY, halfHeight * 1.12, 212).Y, 7, EngineSceneKit.GreenDim, PointerDirection.Left);
        EngineSceneKit.Pointer(host, EngineSceneKit.OnCircle((fanX + coreEndX) / 2, axisY, halfHeight * 1.12, 148).X, EngineSceneKit.OnCircle((fanX + coreEndX) / 2, axisY, halfHeight * 1.12, 148).Y, 7, EngineSceneKit.GreenDim, PointerDirection.Right);
    }

    /// <summary>Sets spool targets. Null values park the spool instead of inventing rotation.</summary>
    public void SetTargets(double? n1Percent, double? n2Percent)
    {
        _lpTarget = n1Percent is { } n1 ? Math.Clamp(n1, 0, 130) : 0;
        _n2Measured = n2Percent.HasValue;
        _hpTarget = n2Percent is { } n2 ? Math.Clamp(n2, 0, 130) : _lpTarget;
    }

    /// <summary>Exhaust intensity follows EGT when it is available (0–1 normalised).</summary>
    public double ExhaustIntensity { get; set; }

    public override void Advance(double dtSeconds)
    {
        _lpVisual = EngineSceneKit.Approach(_lpVisual, _lpTarget, dtSeconds, 2.2);
        _hpVisual = EngineSceneKit.Approach(_hpVisual, _hpTarget, dtSeconds, 2.8);
        _phase += dtSeconds;

        // Distinct spool speeds: the HP spool turns faster per unit of indicated percentage.
        _lpAngle = Wrap(_lpAngle + (_lpVisual * dtSeconds * 5.4));
        _hpAngle = Wrap(_hpAngle - (_hpVisual * dtSeconds * (_n2Measured ? 8.6 : 7.0)));

        foreach (var stage in _lpStages)
        {
            stage.Angle = _lpAngle;
        }

        foreach (var stage in _hpStages)
        {
            stage.Angle = _hpAngle;
        }

        var burn = Math.Clamp(_hpVisual / 100.0, 0, 1);
        _combustorGlow.Opacity = 0.12 + (burn * (0.55 + (0.12 * Math.Sin(_phase * 7))));

        var thrust = Math.Clamp(Math.Max(_lpVisual, _hpVisual) / 100.0, 0, 1);
        var heat = Math.Clamp(ExhaustIntensity, 0, 1);
        var flow = Math.Max(thrust, heat);
        for (var i = 0; i < _flowLines.Count; i++)
        {
            var pulse = 0.5 + (0.5 * Math.Sin((_phase * 9) - (i * 0.8)));
            var opacity = 0.08 + (flow * (0.35 + (0.55 * pulse)));
            _flowLines[i].Opacity = opacity;
            _exhaustArrows[i].Opacity = opacity;
        }

        var spinPulse = _lpVisual > 1 ? 0.3 + (0.35 * (0.5 + (0.5 * Math.Sin(_phase * 5)))) : 0.12;
        _spinUpper.Opacity = spinPulse;
        _spinLower.Opacity = spinPulse;
    }

    public override void ResetVisual()
    {
        _lpAngle = _hpAngle = 0;
        _lpVisual = _hpVisual = 0;
        _lpTarget = _hpTarget = 0;
        _phase = 0;
        ExhaustIntensity = 0;
        foreach (var stage in _lpStages)
        {
            stage.Angle = 0;
        }

        foreach (var stage in _hpStages)
        {
            stage.Angle = 0;
        }
    }

    private static double Wrap(double angle) => angle % 360.0;

    private static void DrawCasing(
        Canvas host,
        double left,
        double axisY,
        double fanX,
        double coreStartX,
        double coreEndX,
        double turbineX,
        double nozzleX,
        double right,
        double fanRadius,
        double coreRadius,
        double turbineRadius,
        double nozzleRadius)
    {
        // Upper and lower casing outlines, mirrored about the axis.
        for (var sign = -1; sign <= 1; sign += 2)
        {
            EngineSceneKit.Poly(host, EngineSceneKit.Nav, null, 1.7,
                new Point(fanX - 14, axisY + (sign * fanRadius * 0.30)),
                new Point(fanX - 14, axisY + (sign * fanRadius)),
                new Point(coreStartX, axisY + (sign * fanRadius * 0.92)),
                new Point(coreStartX + 6, axisY + (sign * coreRadius)),
                new Point(coreEndX, axisY + (sign * coreRadius * 0.86)),
                new Point(turbineX - 10, axisY + (sign * coreRadius * 0.96)),
                new Point(turbineX, axisY + (sign * turbineRadius)),
                new Point(nozzleX, axisY + (sign * turbineRadius * 0.94)),
                new Point(right, axisY + (sign * nozzleRadius)));

            // Bypass duct line.
            EngineSceneKit.Stroke(
                host,
                coreStartX,
                axisY + (sign * fanRadius * 0.62),
                turbineX - 6,
                axisY + (sign * turbineRadius * 0.66),
                EngineSceneKit.NavDim,
                1.1,
                0.7);
        }

        // Core shaft.
        EngineSceneKit.Stroke(host, coreEndX, axisY - (coreRadius * 0.18), turbineX, axisY - (coreRadius * 0.18), EngineSceneKit.NavDim, 1.2, 0.85);
        EngineSceneKit.Stroke(host, coreEndX, axisY + (coreRadius * 0.18), turbineX, axisY + (coreRadius * 0.18), EngineSceneKit.NavDim, 1.2, 0.85);
        _ = left;
    }
}

/// <summary>
/// Afterburner plume at the nozzle. Drawn only from a real afterburner signal — no signal means
/// no flame at any throttle setting (doctrine 016.7 §11).
/// </summary>
internal sealed class AfterburnerPart : EngineScenePart
{
    private readonly List<Polygon> _tongues = [];
    private readonly List<ScaleTransform> _stretches = [];
    private readonly double _baseX;
    private bool _signalAvailable;
    private bool _active;
    private double _throttle;
    private double _intensity;
    private double _phase;

    public AfterburnerPart(Canvas host, double baseX, double centerY, double length, double height)
    {
        ArgumentNullException.ThrowIfNull(host);
        _baseX = baseX;

        for (var i = 0; i < 4; i++)
        {
            var scale = 1.0 - (i * 0.18);
            var brush = i < 2 ? EngineSceneKit.FlameCore : EngineSceneKit.Flame;
            var tongue = EngineSceneKit.Poly(host, null, brush, 0,
                new Point(baseX, centerY - (height * 0.5 * scale)),
                new Point(baseX + (length * 0.42 * scale), centerY - (height * 0.32 * scale)),
                new Point(baseX + (length * scale), centerY),
                new Point(baseX + (length * 0.42 * scale), centerY + (height * 0.32 * scale)),
                new Point(baseX, centerY + (height * 0.5 * scale)));
            tongue.Opacity = 0;

            // One transform per tongue, created here and mutated per frame — a new
            // ScaleTransform every frame would allocate on the render path.
            var stretch = new ScaleTransform { CenterX = baseX, CenterY = centerY, ScaleX = 1, ScaleY = 1 };
            tongue.RenderTransform = stretch;
            _stretches.Add(stretch);
            _tongues.Add(tongue);
        }
    }

    public void SetState(bool signalAvailable, bool active, double? throttleNormalized)
    {
        _signalAvailable = signalAvailable;
        _active = signalAvailable && active;
        _throttle = throttleNormalized is { } t ? Math.Clamp(t, 0, 1) : 0;
    }

    public override void Advance(double dtSeconds)
    {
        var target = _active ? 0.45 + (0.55 * _throttle) : 0;
        _intensity = EngineSceneKit.Approach(_intensity, target, dtSeconds, 3.5);
        _phase += dtSeconds;

        for (var i = 0; i < _tongues.Count; i++)
        {
            if (!_signalAvailable || _intensity <= 0.01)
            {
                _tongues[i].Opacity = 0;
                continue;
            }

            var flicker = 0.78 + (0.22 * Math.Sin((_phase * 22) + (i * 1.9)));
            _tongues[i].Opacity = Math.Clamp(_intensity * flicker * (1.0 - (i * 0.12)), 0, 1);
            _stretches[i].ScaleX = 0.85 + (0.3 * _intensity) + (0.05 * Math.Sin((_phase * 15) + i));
        }

        _ = _baseX;
    }

    public override void ResetVisual()
    {
        _intensity = 0;
        _phase = 0;
        _active = false;
        foreach (var tongue in _tongues)
        {
            tongue.Opacity = 0;
        }

        foreach (var stretch in _stretches)
        {
            stretch.ScaleX = 1;
        }
    }
}

/// <summary>
/// Front-view propeller disc. Blade count and hub styling switch between the turboprop and
/// piston wireframes. Rotation follows real propeller RPM; a ghost copy fades in with speed to
/// read as motion blur, and feather rotates the blades edge-on when the projector reports it.
/// </summary>
internal sealed class PropellerDiscPart : EngineScenePart
{
    private readonly Canvas _bladeGroup;
    private readonly Canvas _ghostGroup;
    private readonly RotateTransform _bladeRotate;
    private readonly RotateTransform _ghostRotate;
    private readonly Ellipse? _blurRing;
    private readonly double _referenceRpm;
    private double _angle;
    private double _visualRpm;
    private double _targetRpm;
    private bool _feather;
    private double _featherBlend;

    public PropellerDiscPart(
        Canvas host,
        double centerX,
        double centerY,
        double radius,
        int blades,
        Brush accent,
        double referenceRpm,
        bool showBlurRing = true,
        double bladeWidth = 0.16)
    {
        ArgumentNullException.ThrowIfNull(host);
        _referenceRpm = Math.Max(1, referenceRpm);

        // Static reference circles from the wireframe.
        EngineSceneKit.Circle(host, centerX, centerY, radius, accent, 1.8);
        EngineSceneKit.Circle(host, centerX, centerY, radius * 0.72, accent, 1.1, null, 0.45, EngineSceneKit.Dashes(9, 8));

        if (showBlurRing)
        {
            _blurRing = EngineSceneKit.Circle(host, centerX, centerY, radius * 0.88, accent, 5, null, 0);
        }

        _ghostGroup = BuildBlades(host, centerX, centerY, radius, blades, accent, bladeWidth, 1.0);
        _ghostGroup.Opacity = 0;
        _ghostRotate = new RotateTransform { CenterX = radius, CenterY = radius };
        _ghostGroup.RenderTransform = _ghostRotate;

        _bladeGroup = BuildBlades(host, centerX, centerY, radius, blades, accent, bladeWidth, 1.7);
        _bladeRotate = new RotateTransform { CenterX = radius, CenterY = radius };
        _bladeGroup.RenderTransform = _bladeRotate;

        // Hub / spinner.
        EngineSceneKit.Circle(host, centerX, centerY, radius * 0.09, accent, 2, EngineSceneKit.GreenWash);
        EngineSceneKit.Circle(host, centerX, centerY, radius * 0.035, accent, 1.4, accent);
    }

    public void SetTargets(double? propRpm, bool feather)
    {
        _targetRpm = propRpm is { } rpm ? Math.Max(0, rpm) : 0;
        _feather = feather;
    }

    public override void Advance(double dtSeconds)
    {
        // Inertia: propellers spool far more slowly than a needle moves.
        _visualRpm = EngineSceneKit.Approach(_visualRpm, _targetRpm, dtSeconds, 1.6);
        _featherBlend = EngineSceneKit.Approach(_featherBlend, _feather ? 1 : 0, dtSeconds, 2.5);

        var normalized = Math.Clamp(_visualRpm / _referenceRpm, 0, 1.4);
        _angle = (_angle + (normalized * dtSeconds * 620)) % 360.0;
        _bladeRotate.Angle = _angle;
        _ghostRotate.Angle = _angle - (18 + (normalized * 26));

        // Progressive blur: the ghost blade set and the rim fade in with speed.
        _ghostGroup.Opacity = Math.Clamp((normalized - 0.12) * 0.55, 0, 0.4);
        if (_blurRing is not null)
        {
            _blurRing.Opacity = Math.Clamp((normalized - 0.3) * 0.35, 0, 0.22);
        }

        // Feather reads as blades turning edge-on: narrow them horizontally.
        _bladeGroup.Opacity = 1.0 - (_featherBlend * 0.45);
    }

    public override void ResetVisual()
    {
        _angle = 0;
        _visualRpm = 0;
        _targetRpm = 0;
        _featherBlend = 0;
        _bladeRotate.Angle = 0;
        _ghostRotate.Angle = 0;
        _ghostGroup.Opacity = 0;
        if (_blurRing is not null)
        {
            _blurRing.Opacity = 0;
        }
    }

    private static Canvas BuildBlades(
        Canvas host,
        double centerX,
        double centerY,
        double radius,
        int blades,
        Brush accent,
        double bladeWidth,
        double thickness)
    {
        var group = new Canvas { Width = radius * 2, Height = radius * 2 };
        for (var i = 0; i < blades; i++)
        {
            var angle = (i * (Math.PI * 2 / blades)) - (Math.PI / 2);
            var tipR = radius * 0.94;
            var rootR = radius * 0.10;
            var width = radius * bladeWidth;

            var cos = Math.Cos(angle);
            var sin = Math.Sin(angle);
            var perpX = -sin;
            var perpY = cos;

            var blade = new Polygon
            {
                Stroke = accent,
                StrokeThickness = thickness,
                StrokeLineJoin = PenLineJoin.Round,
            };
            blade.Points.Add(new Point(radius + (rootR * cos) + (perpX * width * 0.55), radius + (rootR * sin) + (perpY * width * 0.55)));
            blade.Points.Add(new Point(radius + (tipR * 0.62 * cos) + (perpX * width), radius + (tipR * 0.62 * sin) + (perpY * width)));
            blade.Points.Add(new Point(radius + (tipR * cos) + (perpX * width * 0.42), radius + (tipR * sin) + (perpY * width * 0.42)));
            blade.Points.Add(new Point(radius + (tipR * cos) - (perpX * width * 0.42), radius + (tipR * sin) - (perpY * width * 0.42)));
            blade.Points.Add(new Point(radius + (tipR * 0.62 * cos) - (perpX * width), radius + (tipR * 0.62 * sin) - (perpY * width)));
            blade.Points.Add(new Point(radius + (rootR * cos) - (perpX * width * 0.55), radius + (rootR * sin) - (perpY * width * 0.55)));
            group.Children.Add(blade);
        }

        Canvas.SetLeft(group, centerX - radius);
        Canvas.SetTop(group, centerY - radius);
        host.Children.Add(group);
        return group;
    }
}

/// <summary>
/// Helicopter plan view from the frozen wireframe: fuselage, main rotor head with blades,
/// tail boom and tail rotor, plus the dashed rotor disc and FWD reference.
/// <para>
/// Main rotor rotation follows Nr. The tail rotor follows its own measured blade pitch when the
/// simulator publishes it; otherwise it turns with Nr as an illustration and is never presented
/// as a measurement.
/// </para>
/// </summary>
internal sealed class RotorDiscPart : EngineScenePart
{
    private readonly Canvas _mainBlades;
    private readonly RotateTransform _mainRotate;
    private readonly Canvas _tailBlades;
    private readonly RotateTransform _tailRotate;
    private readonly Ellipse _discRing;
    private readonly TextBlock? _tailNote;
    private double _mainAngle;
    private double _tailAngle;
    private double _visualNr;
    private double _targetNr;
    private double _tailPitch;
    private bool _tailMeasured;

    public RotorDiscPart(
        Canvas host,
        double centerX,
        double centerY,
        double rotorRadius,
        Brush accent,
        TextBlock? tailNote = null)
    {
        ArgumentNullException.ThrowIfNull(host);
        _tailNote = tailNote;

        // Rotor disc reference + crosshair.
        _discRing = EngineSceneKit.Circle(host, centerX, centerY, rotorRadius, accent, 1.3, null, 0.55, EngineSceneKit.Dashes(10, 8));
        EngineSceneKit.Stroke(host, centerX, centerY - rotorRadius - 18, centerX, centerY + rotorRadius + 18, accent, 1, 0.4, EngineSceneKit.Dashes(9, 7));
        EngineSceneKit.Stroke(host, centerX - rotorRadius - 30, centerY, centerX + rotorRadius + 150, centerY, accent, 1, 0.4, EngineSceneKit.Dashes(9, 7));

        // Fuselage (nose left, tail right) + tail boom.
        var bodyHalf = rotorRadius * 0.15;
        EngineSceneKit.Poly(host, accent, null, 1.6,
            new Point(centerX - (rotorRadius * 0.78), centerY),
            new Point(centerX - (rotorRadius * 0.62), centerY - bodyHalf),
            new Point(centerX + (rotorRadius * 0.18), centerY - bodyHalf),
            new Point(centerX + (rotorRadius * 0.30), centerY - (bodyHalf * 0.55)),
            new Point(centerX + (rotorRadius * 0.30), centerY + (bodyHalf * 0.55)),
            new Point(centerX + (rotorRadius * 0.18), centerY + bodyHalf),
            new Point(centerX - (rotorRadius * 0.62), centerY + bodyHalf),
            new Point(centerX - (rotorRadius * 0.78), centerY));

        // Cabin frame lines.
        for (var i = 1; i <= 4; i++)
        {
            var x = centerX - (rotorRadius * 0.62) + (i * rotorRadius * 0.16);
            EngineSceneKit.Stroke(host, x, centerY - bodyHalf, x, centerY + bodyHalf, accent, 1, 0.7);
        }

        var tailX = centerX + (rotorRadius * 1.06);
        EngineSceneKit.Poly(host, accent, null, 1.5,
            new Point(centerX + (rotorRadius * 0.28), centerY - (bodyHalf * 0.34)),
            new Point(tailX, centerY - (bodyHalf * 0.20)),
            new Point(tailX, centerY + (bodyHalf * 0.20)),
            new Point(centerX + (rotorRadius * 0.28), centerY + (bodyHalf * 0.34)));

        // Rotor head.
        EngineSceneKit.Box(host, centerX - (rotorRadius * 0.09), centerY - (rotorRadius * 0.11), rotorRadius * 0.18, rotorRadius * 0.22, accent, 1.5, EngineSceneKit.GreenWash);

        _mainBlades = BuildBlades(host, centerX, centerY, rotorRadius * 0.97, 5, accent, rotorRadius * 0.035);
        _mainRotate = new RotateTransform { CenterX = rotorRadius * 0.97, CenterY = rotorRadius * 0.97 };
        _mainBlades.RenderTransform = _mainRotate;
        EngineSceneKit.Circle(host, centerX, centerY, rotorRadius * 0.045, accent, 1.6, accent);

        // Tail rotor.
        var tailRadius = rotorRadius * 0.30;
        EngineSceneKit.Circle(host, tailX + tailRadius, centerY, tailRadius, accent, 1.2, null, 0.55, EngineSceneKit.Dashes(7, 6));
        _tailBlades = BuildBlades(host, tailX + tailRadius, centerY, tailRadius * 0.92, 4, accent, tailRadius * 0.09);
        _tailRotate = new RotateTransform { CenterX = tailRadius * 0.92, CenterY = tailRadius * 0.92 };
        _tailBlades.RenderTransform = _tailRotate;
        EngineSceneKit.Circle(host, tailX + tailRadius, centerY, tailRadius * 0.10, accent, 1.4, accent);

        // FWD reference.
        EngineSceneKit.Stroke(host, centerX - (rotorRadius * 1.24), centerY - (rotorRadius * 0.72), centerX - (rotorRadius * 1.24), centerY - (rotorRadius * 1.02), accent, 1.6);
        EngineSceneKit.Pointer(host, centerX - (rotorRadius * 1.24), centerY - (rotorRadius * 1.10), 7, accent, PointerDirection.Up);
        EngineSceneKit.CenteredText(host, "FWD", centerX - (rotorRadius * 1.24), centerY - (rotorRadius * 0.68), 12, accent, slotWidth: 60, letterSpacing: 0.1);
    }

    public void SetTargets(double? rotorRpmPct, double? tailPitchPct, bool tailMeasured)
    {
        _targetNr = rotorRpmPct is { } nr ? Math.Clamp(nr, 0, 130) : 0;
        _tailMeasured = tailMeasured;
        _tailPitch = tailPitchPct is { } pitch ? Math.Clamp(pitch, 0, 100) : 0;

        if (_tailNote is not null)
        {
            _tailNote.Text = tailMeasured ? "TAIL PITCH MEASURED" : "TAIL ROTOR ILLUSTRATIVE";
            _tailNote.Foreground = tailMeasured ? EngineSceneKit.InkMuted : EngineSceneKit.InkDim;
        }
    }

    public override void Advance(double dtSeconds)
    {
        _visualNr = EngineSceneKit.Approach(_visualNr, _targetNr, dtSeconds, 1.4);
        var normalized = Math.Clamp(_visualNr / 100.0, 0, 1.3);

        _mainAngle = (_mainAngle + (normalized * dtSeconds * 300)) % 360.0;
        _mainRotate.Angle = _mainAngle;

        // Tail rotor: measured pitch modulates the illustrated speed when available.
        var tailFactor = _tailMeasured ? 0.6 + (_tailPitch / 100.0) : 1.0;
        _tailAngle = (_tailAngle + (normalized * tailFactor * dtSeconds * 1450)) % 360.0;
        _tailRotate.Angle = _tailAngle;

        // Rotor disc firms up progressively with Nr.
        _discRing.Opacity = 0.28 + (normalized * 0.5);
        _mainBlades.Opacity = 1.0 - Math.Clamp((normalized - 0.55) * 0.5, 0, 0.25);
    }

    public override void ResetVisual()
    {
        _mainAngle = _tailAngle = 0;
        _visualNr = _targetNr = 0;
        _mainRotate.Angle = 0;
        _tailRotate.Angle = 0;
        _discRing.Opacity = 0.28;
    }

    private static Canvas BuildBlades(
        Canvas host,
        double centerX,
        double centerY,
        double radius,
        int blades,
        Brush accent,
        double halfWidth)
    {
        var group = new Canvas { Width = radius * 2, Height = radius * 2 };
        for (var i = 0; i < blades; i++)
        {
            var angle = i * (Math.PI * 2 / blades);
            var cos = Math.Cos(angle);
            var sin = Math.Sin(angle);
            var perpX = -sin * halfWidth;
            var perpY = cos * halfWidth;
            var rootR = radius * 0.10;

            var blade = new Polygon { Stroke = accent, StrokeThickness = 1.5 };
            blade.Points.Add(new Point(radius + (rootR * cos) + perpX, radius + (rootR * sin) + perpY));
            blade.Points.Add(new Point(radius + (radius * cos) + perpX, radius + (radius * sin) + perpY));
            blade.Points.Add(new Point(radius + (radius * cos) - perpX, radius + (radius * sin) - perpY));
            blade.Points.Add(new Point(radius + (rootR * cos) - perpX, radius + (rootR * sin) - perpY));
            group.Children.Add(blade);
        }

        Canvas.SetLeft(group, centerX - radius);
        Canvas.SetTop(group, centerY - radius);
        host.Children.Add(group);
        return group;
    }
}

/// <summary>
/// Piston nose view: cowl ring with quadrant frames, spinner and two-blade propeller,
/// matching the frozen piston wireframe.
/// </summary>
internal sealed class PistonNosePart : EngineScenePart
{
    private readonly PropellerDiscPart _propeller;

    public PistonNosePart(Canvas host, double centerX, double centerY, double radius, Brush accent, double referenceRpm)
    {
        ArgumentNullException.ThrowIfNull(host);

        // Cowl ring + quadrant frames.
        EngineSceneKit.Circle(host, centerX, centerY, radius * 0.52, accent, 1.8);
        EngineSceneKit.Circle(host, centerX, centerY, radius * 0.30, accent, 1.4);
        for (var i = 0; i < 4; i++)
        {
            var angle = (Math.PI / 4) + (i * Math.PI / 2);
            var inner = EngineSceneKit.OnCircle(centerX, centerY, radius * 0.30, angle * 180 / Math.PI);
            var outer = EngineSceneKit.OnCircle(centerX, centerY, radius * 0.52, angle * 180 / Math.PI);
            EngineSceneKit.Stroke(host, inner.X, inner.Y, outer.X, outer.Y, accent, 1.4, 0.9);
        }

        // Main gear / fairing hint below the cowl.
        EngineSceneKit.Poly(host, accent, null, 1.5,
            new Point(centerX - (radius * 0.20), centerY + (radius * 0.52)),
            new Point(centerX - (radius * 0.24), centerY + (radius * 0.70)),
            new Point(centerX + (radius * 0.24), centerY + (radius * 0.70)),
            new Point(centerX + (radius * 0.20), centerY + (radius * 0.52)));

        _propeller = new PropellerDiscPart(
            host,
            centerX,
            centerY,
            radius,
            blades: 2,
            accent,
            referenceRpm,
            showBlurRing: true,
            bladeWidth: 0.12);
    }

    public void SetTargets(double? rpm) => _propeller.SetTargets(rpm, feather: false);

    public override void Advance(double dtSeconds) => _propeller.Advance(dtSeconds);

    public override void ResetVisual() => _propeller.ResetVisual();
}
