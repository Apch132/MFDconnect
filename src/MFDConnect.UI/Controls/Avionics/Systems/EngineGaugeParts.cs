using System.Globalization;
using MFDConnect.Shared.Models.Mfd;
using MFDConnect.Shared.Presentation;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Shapes;
using Windows.Foundation;

namespace MFDConnect.UI.Controls.Avionics.Systems;

/// <summary>Placement of a scale annotation around an arc gauge.</summary>
internal sealed record ArcScaleLabel(double Fraction, string Text, double RadialOffset = 16, double Nudge = 0);

/// <summary>
/// Arc gauge measured from the frozen wireframes: track, ticks, filled sweep and needle.
/// Angles are degrees, 0° to the right, growing clockwise.
/// <para>
/// No caution / warning band is ever drawn: the display scales are presentation ranges, not
/// aircraft limits, so colouring zones from them would invent information (doctrine 016.7 §11).
/// A band is drawn only when the presentation reports aircraft-specific limits.
/// </para>
/// </summary>
internal sealed class ArcGaugePart : EngineScenePart
{
    private readonly MutableArc _fill;
    private readonly MutableArc _cautionBand;
    private readonly Line? _needle;
    private readonly RotateTransform? _needleRotate;
    private readonly double _startDegrees;
    private readonly double _sweepDegrees;
    private double _min;
    private double _max = 100;
    private double _display;
    private double _target;
    private bool _available;

    public ArcGaugePart(
        Canvas host,
        double centerX,
        double centerY,
        double radius,
        double startDegrees,
        double sweepDegrees,
        Brush accent,
        double trackThickness = 2,
        double fillThickness = 4,
        int tickIntervals = 20,
        int majorEvery = 5,
        double minorTickLength = 5,
        double majorTickLength = 10,
        bool ticksOutward = false,
        bool showNeedle = true,
        double needleLength = 0,
        IReadOnlyList<ArcScaleLabel>? scaleLabels = null,
        double scaleFontSize = 11)
    {
        ArgumentNullException.ThrowIfNull(host);
        _startDegrees = startDegrees;
        _sweepDegrees = sweepDegrees;

        EngineSceneKit.Arc(host, centerX, centerY, radius, startDegrees, sweepDegrees, EngineSceneKit.GreenDim, trackThickness, 0.55);
        EngineSceneKit.ArcTicks(
            host,
            centerX,
            centerY,
            radius,
            startDegrees,
            sweepDegrees,
            tickIntervals,
            majorEvery,
            EngineSceneKit.GreenDim,
            minorTickLength,
            majorTickLength,
            1,
            ticksOutward);

        // Caution band, drawn from the end of the sweep backwards. It stays collapsed unless the
        // presentation reports genuine aircraft limits — a display range must never become a
        // coloured zone (doctrine 016.7 §11), which is why the frozen wireframes' amber and red
        // arc segments are absent until an aircraft profile supplies real limits.
        _cautionBand = EngineSceneKit.MutableArc(
            host,
            centerX,
            centerY,
            radius,
            startDegrees + sweepDegrees,
            -sweepDegrees,
            EngineSceneKit.Caution,
            fillThickness + 2);
        _cautionBand.SetFraction(0);

        _fill = EngineSceneKit.MutableArc(host, centerX, centerY, radius, startDegrees, sweepDegrees, accent, fillThickness);

        if (scaleLabels is not null)
        {
            foreach (var label in scaleLabels)
            {
                var angle = startDegrees + (sweepDegrees * label.Fraction);
                var point = EngineSceneKit.OnCircle(centerX, centerY, radius + label.RadialOffset, angle);
                EngineSceneKit.CenteredText(
                    host,
                    label.Text,
                    point.X + label.Nudge,
                    point.Y - (scaleFontSize * 0.7),
                    scaleFontSize,
                    EngineSceneKit.InkMuted,
                    slotWidth: 64);
            }
        }

        if (!showNeedle)
        {
            return;
        }

        var length = needleLength > 0 ? needleLength : radius * 0.62;
        _needleRotate = new RotateTransform { CenterX = centerX, CenterY = centerY, Angle = startDegrees };
        _needle = new Line
        {
            X1 = centerX + (radius * 0.30),
            Y1 = centerY,
            X2 = centerX + (radius * 0.30) + length,
            Y2 = centerY,
            Stroke = accent,
            StrokeThickness = 4,
            StrokeStartLineCap = PenLineCap.Round,
            StrokeEndLineCap = PenLineCap.Round,
            RenderTransform = _needleRotate,
        };
        host.Children.Add(_needle);
    }

    /// <summary>Binds the gauge to a projected cell. Absent values park the gauge at its floor.</summary>
    public void Apply(EngineGaugePresentation? gauge)
    {
        if (gauge is null)
        {
            _available = false;
            _target = _min;
            _cautionBand.SetFraction(0);
            return;
        }

        _min = gauge.DisplayMinimum ?? 0;
        _max = gauge.DisplayMaximum ?? Math.Max(_min + 1, gauge.Value ?? (_min + 100));
        _available = gauge.IsAvailable;
        _target = gauge is { IsAvailable: true, Value: { } value } ? value : _min;

        // A band is authorised only by aircraft-specific limits, never by a display range.
        var bandAuthorised = gauge is
        {
            ShowCautionWarningZones: true,
            LimitKind: EngineGaugeLimitKind.AircraftSpecific,
        };
        _cautionBand.SetFraction(bandAuthorised ? 0.15 : 0);
    }

    public override void Advance(double dtSeconds)
    {
        _display = EngineSceneKit.Approach(_display, _available ? _target : _min, dtSeconds, 6);
        var span = Math.Max(1e-6, _max - _min);
        var fraction = Math.Clamp((_display - _min) / span, 0, 1);
        _fill.SetFraction(fraction);

        if (_needle is not null && _needleRotate is not null)
        {
            _needle.Visibility = _available ? Visibility.Visible : Visibility.Collapsed;
            _needleRotate.Angle = _startDegrees + (_sweepDegrees * fraction);
        }
    }

    public override void ResetVisual()
    {
        _display = _min;
        _target = _min;
        _fill.SetFraction(0);
        if (_needleRotate is not null)
        {
            _needleRotate.Angle = _startDegrees;
        }
    }
}

/// <summary>
/// Full round dial with numeric scale ring — the piston RPM and MAP instruments.
/// Needle pivots on the dial centre; numbers are static.
/// </summary>
internal sealed class RoundDialPart : EngineScenePart
{
    private readonly RotateTransform _needleRotate;
    private readonly Line _needle;
    private readonly double _startDegrees;
    private readonly double _sweepDegrees;
    private double _min;
    private double _max = 100;
    private double _display;
    private double _target;
    private bool _available;

    public RoundDialPart(
        Canvas host,
        double centerX,
        double centerY,
        double radius,
        double startDegrees,
        double sweepDegrees,
        Brush accent,
        int tickIntervals,
        int majorEvery,
        IReadOnlyList<ArcScaleLabel> scaleLabels,
        double scaleFontSize = 12)
    {
        ArgumentNullException.ThrowIfNull(host);
        ArgumentNullException.ThrowIfNull(scaleLabels);
        _startDegrees = startDegrees;
        _sweepDegrees = sweepDegrees;

        EngineSceneKit.Arc(host, centerX, centerY, radius, startDegrees, sweepDegrees, accent, 2, 0.9);
        EngineSceneKit.ArcTicks(
            host,
            centerX,
            centerY,
            radius,
            startDegrees,
            sweepDegrees,
            tickIntervals,
            majorEvery,
            accent,
            6,
            13,
            1.4,
            outward: false);

        foreach (var label in scaleLabels)
        {
            var angle = startDegrees + (sweepDegrees * label.Fraction);
            var point = EngineSceneKit.OnCircle(centerX, centerY, radius - label.RadialOffset, angle);
            EngineSceneKit.CenteredText(
                host,
                label.Text,
                point.X,
                point.Y - (scaleFontSize * 0.7),
                scaleFontSize,
                EngineSceneKit.InkMuted,
                slotWidth: 56);
        }

        _needleRotate = new RotateTransform { CenterX = centerX, CenterY = centerY, Angle = startDegrees };
        _needle = new Line
        {
            X1 = centerX,
            Y1 = centerY,
            X2 = centerX + (radius * 0.86),
            Y2 = centerY,
            Stroke = accent,
            StrokeThickness = 3,
            StrokeStartLineCap = PenLineCap.Round,
            StrokeEndLineCap = PenLineCap.Round,
            RenderTransform = _needleRotate,
        };
        host.Children.Add(_needle);
        EngineSceneKit.Circle(host, centerX, centerY, 5, accent, 2, EngineSceneKit.NavWash);
    }

    public void Apply(EngineGaugePresentation? gauge)
    {
        if (gauge is null)
        {
            _available = false;
            _target = _min;
            return;
        }

        _min = gauge.DisplayMinimum ?? 0;
        _max = gauge.DisplayMaximum ?? Math.Max(_min + 1, gauge.Value ?? (_min + 100));
        _available = gauge.IsAvailable;
        _target = gauge is { IsAvailable: true, Value: { } value } ? value : _min;
    }

    public override void Advance(double dtSeconds)
    {
        _display = EngineSceneKit.Approach(_display, _available ? _target : _min, dtSeconds, 6);
        var span = Math.Max(1e-6, _max - _min);
        var fraction = Math.Clamp((_display - _min) / span, 0, 1);
        _needle.Visibility = _available ? Visibility.Visible : Visibility.Collapsed;
        _needleRotate.Angle = _startDegrees + (_sweepDegrees * fraction);
    }

    public override void ResetVisual()
    {
        _display = _min;
        _target = _min;
        _needleRotate.Angle = _startDegrees;
    }
}

/// <summary>Vertical bargraph (jet THR, piston mixture) with a framed track and scale ticks.</summary>
internal sealed class VerticalBarPart : EngineScenePart
{
    private readonly Rectangle _bar;
    private readonly Polygon? _marker;
    private readonly double _left;
    private readonly double _bottom;
    private readonly double _height;
    private readonly double _markerX;
    private double _min;
    private double _max = 100;
    private double _display;
    private double _target;
    private bool _available;

    public VerticalBarPart(
        Canvas host,
        double left,
        double top,
        double width,
        double height,
        Brush accent,
        IReadOnlyList<ArcScaleLabel>? scaleLabels = null,
        double scaleFontSize = 11,
        bool labelsOnLeft = true,
        bool showMarker = false,
        double tickIntervals = 4)
    {
        ArgumentNullException.ThrowIfNull(host);
        _left = left;
        _bottom = top + height;
        _height = height;

        EngineSceneKit.Box(host, left, top, width, height, EngineSceneKit.GreenDim, 1.5);
        _bar = EngineSceneKit.Box(host, left + 1.5, _bottom - 1.5, width - 3, 0, null, 0, accent);

        for (var i = 0; i <= tickIntervals; i++)
        {
            var y = _bottom - (height * (i / tickIntervals));
            var tickX = labelsOnLeft ? left : left + width;
            var dir = labelsOnLeft ? -5 : 5;
            EngineSceneKit.Stroke(host, tickX, y, tickX + dir, y, EngineSceneKit.GreenDim, 1, 0.8);
        }

        if (scaleLabels is not null)
        {
            foreach (var label in scaleLabels)
            {
                var y = _bottom - (height * label.Fraction) - (scaleFontSize * 0.75);
                if (labelsOnLeft)
                {
                    EngineSceneKit.RightText(host, label.Text, left - 8, y, scaleFontSize, EngineSceneKit.InkMuted, 48);
                }
                else
                {
                    EngineSceneKit.Text(host, label.Text, left + width + 8, y, scaleFontSize, EngineSceneKit.InkMuted);
                }
            }
        }

        if (!showMarker)
        {
            return;
        }

        _markerX = left + width + 12;
        _marker = EngineSceneKit.Pointer(host, left + width + 3, _bottom, 8, accent, PointerDirection.Left);
    }

    public void Apply(EngineGaugePresentation? gauge)
    {
        if (gauge is null)
        {
            _available = false;
            _target = _min;
            return;
        }

        _min = gauge.DisplayMinimum ?? 0;
        _max = gauge.DisplayMaximum ?? Math.Max(_min + 1, gauge.Value ?? (_min + 100));
        _available = gauge.IsAvailable;
        _target = gauge is { IsAvailable: true, Value: { } value } ? value : _min;
    }

    /// <summary>Drives the bar from a normalised 0–1 value (lever positions).</summary>
    public void ApplyNormalized(bool available, double normalized)
    {
        _min = 0;
        _max = 1;
        _available = available;
        _target = Math.Clamp(normalized, 0, 1);
    }

    public override void Advance(double dtSeconds)
    {
        _display = EngineSceneKit.Approach(_display, _available ? _target : _min, dtSeconds, 6);
        var span = Math.Max(1e-6, _max - _min);
        var fraction = Math.Clamp((_display - _min) / span, 0, 1);
        var filled = (_height - 3) * fraction;
        _bar.Height = filled;
        Canvas.SetTop(_bar, _bottom - 1.5 - filled);
        _bar.Visibility = _available ? Visibility.Visible : Visibility.Collapsed;

        if (_marker is not null)
        {
            Canvas.SetTop(_marker, -(_height * fraction));
            _marker.Visibility = _available ? Visibility.Visible : Visibility.Collapsed;
            _ = _markerX;
            _ = _left;
        }
    }

    public override void ResetVisual()
    {
        _display = _min;
        _target = _min;
        _bar.Height = 0;
        Canvas.SetTop(_bar, _bottom - 1.5);
    }
}

/// <summary>Horizontal bargraph with an optional limit tick — the piston oil pressure / temperature rows.</summary>
internal sealed class HorizontalBarPart : EngineScenePart
{
    private readonly Rectangle _bar;
    private readonly double _width;
    private double _min;
    private double _max = 100;
    private double _display;
    private double _target;
    private bool _available;

    public HorizontalBarPart(
        Canvas host,
        double left,
        double top,
        double width,
        double height,
        Brush accent,
        double? limitFraction = null)
    {
        ArgumentNullException.ThrowIfNull(host);
        _width = width;
        EngineSceneKit.Box(host, left, top, width, height, EngineSceneKit.NavDim, 1.5);
        _bar = EngineSceneKit.Box(host, left + 1.5, top + 1.5, 0, height - 3, null, 0, accent);
        if (limitFraction is { } limit)
        {
            var x = left + (width * Math.Clamp(limit, 0, 1));
            EngineSceneKit.Stroke(host, x, top - 2, x, top + height + 2, EngineSceneKit.Caution, 2);
        }
    }

    public void Apply(EngineGaugePresentation? gauge)
    {
        if (gauge is null)
        {
            _available = false;
            _target = _min;
            return;
        }

        _min = gauge.DisplayMinimum ?? 0;
        _max = gauge.DisplayMaximum ?? Math.Max(_min + 1, gauge.Value ?? (_min + 100));
        _available = gauge.IsAvailable;
        _target = gauge is { IsAvailable: true, Value: { } value } ? value : _min;
    }

    public override void Advance(double dtSeconds)
    {
        _display = EngineSceneKit.Approach(_display, _available ? _target : _min, dtSeconds, 6);
        var span = Math.Max(1e-6, _max - _min);
        var fraction = Math.Clamp((_display - _min) / span, 0, 1);
        _bar.Width = (_width - 3) * fraction;
        _bar.Visibility = _available ? Visibility.Visible : Visibility.Collapsed;
    }

    public override void ResetVisual()
    {
        _display = _min;
        _target = _min;
        _bar.Width = 0;
    }
}

/// <summary>
/// Row of small vertical bars sharing one scale — the piston CHT and EGT groups.
/// <para>
/// SimConnect publishes CHT and EGT per engine, never per cylinder, so the bars are labelled by
/// engine channel. Channels without a value stay empty rather than showing an invented level
/// (doctrine 016.7 §11).
/// </para>
/// </summary>
internal sealed class BarArrayPart : EngineScenePart
{
    private readonly Rectangle[] _bars;
    private readonly Rectangle[] _frames;
    private readonly TextBlock?[] _columnLabels;
    private readonly double[] _display;
    private readonly double[] _target;
    private readonly bool[] _available;
    private readonly double _bottom;
    private readonly double _height;
    private double _min;
    private double _max = 100;

    public BarArrayPart(
        Canvas host,
        double left,
        double top,
        double slotWidth,
        double barWidth,
        double height,
        int count,
        Brush accent,
        IReadOnlyList<string> columnLabels,
        IReadOnlyList<ArcScaleLabel> scaleLabels,
        double scaleFontSize = 11)
    {
        ArgumentNullException.ThrowIfNull(host);
        ArgumentNullException.ThrowIfNull(columnLabels);
        ArgumentNullException.ThrowIfNull(scaleLabels);
        _bars = new Rectangle[count];
        _frames = new Rectangle[count];
        _columnLabels = new TextBlock?[count];
        _display = new double[count];
        _target = new double[count];
        _available = new bool[count];
        _bottom = top + height;
        _height = height;

        for (var i = 0; i < count; i++)
        {
            var x = left + (i * slotWidth);
            _frames[i] = EngineSceneKit.Box(host, x, top, barWidth, height, accent, 1.2);
            _bars[i] = EngineSceneKit.Box(host, x + 1.2, _bottom - 1.2, barWidth - 2.4, 0, null, 0, accent);
            _columnLabels[i] = i < columnLabels.Count
                ? EngineSceneKit.CenteredText(
                    host,
                    columnLabels[i],
                    x + (barWidth / 2),
                    top - scaleFontSize - 5,
                    scaleFontSize,
                    EngineSceneKit.InkMuted,
                    slotWidth: 40)
                : null;
        }

        var scaleX = left + ((count - 1) * slotWidth) + barWidth + 10;
        foreach (var label in scaleLabels)
        {
            var y = _bottom - (height * label.Fraction) - (scaleFontSize * 0.75);
            EngineSceneKit.Stroke(host, scaleX, y + (scaleFontSize * 0.75), scaleX + 6, y + (scaleFontSize * 0.75), EngineSceneKit.InkDim, 1);
            EngineSceneKit.Text(host, label.Text, scaleX + 10, y, scaleFontSize, EngineSceneKit.InkMuted);
        }
    }

    public int Count => _bars.Length;

    /// <summary>Sets the shared display scale for the group.</summary>
    public void SetScale(double min, double max)
    {
        _min = min;
        _max = Math.Max(min + 1e-6, max);
    }

    /// <summary>Sets one channel value. <paramref name="value"/> null hides the bar fill.</summary>
    public void SetChannel(int index, double? value)
    {
        if (index < 0 || index >= _bars.Length)
        {
            return;
        }

        _available[index] = value.HasValue;
        _target[index] = value ?? _min;
    }

    /// <summary>
    /// Reveals or hides a whole column, so the array can follow the real engine count instead of
    /// keeping empty slots that would suggest channels the aircraft does not have.
    /// </summary>
    public void SetColumnVisible(int index, bool visible)
    {
        if (index < 0 || index >= _bars.Length)
        {
            return;
        }

        var visibility = visible ? Visibility.Visible : Visibility.Collapsed;
        _frames[index].Visibility = visibility;
        if (_columnLabels[index] is { } label)
        {
            label.Visibility = visibility;
        }

        if (!visible)
        {
            _bars[index].Visibility = Visibility.Collapsed;
            _available[index] = false;
        }
    }

    /// <summary>Relabels a column — the piston arrays are labelled by engine, not by cylinder.</summary>
    public void SetColumnLabel(int index, string text)
    {
        if (index < 0 || index >= _columnLabels.Length)
        {
            return;
        }

        if (_columnLabels[index] is { } label)
        {
            label.Text = text;
        }
    }

    public override void Advance(double dtSeconds)
    {
        var span = Math.Max(1e-6, _max - _min);
        for (var i = 0; i < _bars.Length; i++)
        {
            _display[i] = EngineSceneKit.Approach(_display[i], _available[i] ? _target[i] : _min, dtSeconds, 5);
            var fraction = Math.Clamp((_display[i] - _min) / span, 0, 1);
            var filled = (_height - 2.4) * fraction;
            _bars[i].Height = filled;
            Canvas.SetTop(_bars[i], _bottom - 1.2 - filled);
            _bars[i].Visibility = _available[i] ? Visibility.Visible : Visibility.Collapsed;
        }
    }

    public override void ResetVisual()
    {
        for (var i = 0; i < _bars.Length; i++)
        {
            _display[i] = _min;
            _target[i] = _min;
            _bars[i].Height = 0;
            Canvas.SetTop(_bars[i], _bottom - 1.2);
        }
    }
}

/// <summary>
/// Numeric readout: caption, value and unit at measured positions.
/// Absent values render the honest placeholder instead of a zero.
/// </summary>
internal sealed class ReadoutPart
{
    private readonly TextBlock _value;
    private readonly TextBlock? _unit;
    private readonly TextBlock? _caption;
    private readonly Brush _accent;

    public ReadoutPart(
        Canvas host,
        double centerX,
        double captionTop,
        string caption,
        double valueTop,
        double valueFontSize,
        Brush accent,
        string? unit = null,
        double? unitTop = null,
        double captionFontSize = 15,
        double unitFontSize = 11,
        double slotWidth = 200,
        Brush? captionBrush = null)
    {
        ArgumentNullException.ThrowIfNull(host);
        _accent = accent;

        if (!string.IsNullOrEmpty(caption))
        {
            _caption = EngineSceneKit.CenteredText(
                host,
                caption,
                centerX,
                captionTop,
                captionFontSize,
                captionBrush ?? accent,
                slotWidth,
                letterSpacing: 0.08);
        }

        _value = EngineSceneKit.CenteredText(
            host,
            TelemetryDisplay.Placeholder,
            centerX,
            valueTop,
            valueFontSize,
            accent,
            slotWidth);
        _value.FontFamily = EngineSceneKit.ValueFont;

        if (unit is not null)
        {
            _unit = EngineSceneKit.CenteredText(
                host,
                unit,
                centerX,
                unitTop ?? (valueTop + valueFontSize + 2),
                unitFontSize,
                EngineSceneKit.InkMuted,
                slotWidth);
        }
    }

    /// <summary>Applies a projected cell: value text always, unit only when the gauge carries one.</summary>
    public void Apply(EngineGaugePresentation? gauge)
    {
        _value.Text = gauge?.ValueText ?? TelemetryDisplay.Placeholder;
        _value.Foreground = gauge?.IsAvailable == true ? _accent : EngineSceneKit.InkDim;
        if (_unit is not null && gauge is not null && !string.IsNullOrEmpty(gauge.Unit))
        {
            _unit.Text = gauge.Unit;
        }
    }

    public void SetText(string text, bool available = true)
    {
        _value.Text = text;
        _value.Foreground = available ? _accent : EngineSceneKit.InkDim;
    }

    public void SetCaption(string caption)
    {
        if (_caption is not null)
        {
            _caption.Text = caption;
        }
    }

    public void SetVisible(bool visible)
    {
        var visibility = visible ? Visibility.Visible : Visibility.Collapsed;
        _value.Visibility = visibility;
        if (_unit is not null)
        {
            _unit.Visibility = visibility;
        }

        if (_caption is not null)
        {
            _caption.Visibility = visibility;
        }
    }
}

/// <summary>Boxed numeric readout — the turboprop TRQ / ITT value frames.</summary>
internal sealed class BoxedReadoutPart
{
    private readonly TextBlock _value;
    private readonly Rectangle _frame;
    private readonly Brush _accent;

    public BoxedReadoutPart(
        Canvas host,
        double left,
        double top,
        double width,
        double height,
        Brush accent,
        double fontSize = 26)
    {
        ArgumentNullException.ThrowIfNull(host);
        _accent = accent;
        _frame = EngineSceneKit.Box(host, left, top, width, height, accent, 1.5);
        _value = EngineSceneKit.CenteredText(
            host,
            TelemetryDisplay.Placeholder,
            left + (width / 2),
            top + ((height - fontSize * 1.32) / 2),
            fontSize,
            accent,
            slotWidth: width);
        _value.FontFamily = EngineSceneKit.ValueFont;
    }

    public void Apply(EngineGaugePresentation? gauge)
    {
        _value.Text = gauge?.ValueText ?? TelemetryDisplay.Placeholder;
        var available = gauge?.IsAvailable == true;
        _value.Foreground = available ? _accent : EngineSceneKit.InkDim;
        _frame.Stroke = available ? _accent : EngineSceneKit.InkDim;
    }
}

/// <summary>
/// Horizontal lever track with a sliding handle — the turboprop condition lever.
/// The handle only moves when a real lever signal exists.
/// </summary>
internal sealed class LeverTrackPart : EngineScenePart
{
    private readonly Rectangle _handle;
    private readonly double _left;
    private readonly double _width;
    private readonly double _handleWidth;
    private double _display = 0.5;
    private double _target = 0.5;
    private bool _available;

    public LeverTrackPart(
        Canvas host,
        double left,
        double centerY,
        double width,
        Brush accent,
        IReadOnlyList<ArcScaleLabel> detents,
        double detentFontSize = 11)
    {
        ArgumentNullException.ThrowIfNull(host);
        ArgumentNullException.ThrowIfNull(detents);
        _left = left;
        _width = width;
        _handleWidth = 14;

        EngineSceneKit.Stroke(host, left, centerY, left + width, centerY, EngineSceneKit.Ink, 1.4, 0.9);
        EngineSceneKit.Stroke(host, left, centerY - 7, left, centerY + 7, EngineSceneKit.Ink, 1.4, 0.9);
        EngineSceneKit.Stroke(host, left + width, centerY - 7, left + width, centerY + 7, EngineSceneKit.Ink, 1.4, 0.9);

        foreach (var detent in detents)
        {
            var x = left + (width * detent.Fraction);
            EngineSceneKit.Stroke(host, x, centerY - 6, x, centerY + 6, EngineSceneKit.Ink, 1.2, 0.85);
            EngineSceneKit.CenteredText(
                host,
                detent.Text,
                x,
                centerY + 10,
                detentFontSize,
                EngineSceneKit.InkMuted,
                slotWidth: 60);
        }

        _handle = EngineSceneKit.Box(host, left - (_handleWidth / 2), centerY - 11, _handleWidth, 22, accent, 1.6, EngineSceneKit.GreenWash, 2);
        EngineSceneKit.Stroke(host, left, centerY - 8, left, centerY + 8, accent, 1.6);
    }

    /// <summary>Feather is the lever fully back — reported by the projector, never guessed here.</summary>
    public void Apply(bool available, double normalized)
    {
        _available = available;
        _target = Math.Clamp(normalized, 0, 1);
    }

    public override void Advance(double dtSeconds)
    {
        _display = EngineSceneKit.Approach(_display, _target, dtSeconds, 5);
        Canvas.SetLeft(_handle, _left + (_width * _display) - (_handleWidth / 2));
        _handle.Visibility = _available ? Visibility.Visible : Visibility.Collapsed;
    }

    public override void ResetVisual()
    {
        _display = _target;
        Canvas.SetLeft(_handle, _left + (_width * _display) - (_handleWidth / 2));
    }
}

/// <summary>Static helpers shared by the four layouts for formatting readout captions.</summary>
internal static class EngineGaugeLookup
{
    /// <summary>Finds a projected gauge by label, or null when the family does not publish it.</summary>
    public static EngineGaugePresentation? Find(IReadOnlyList<EngineGaugePresentation>? gauges, string label)
    {
        if (gauges is null)
        {
            return null;
        }

        for (var i = 0; i < gauges.Count; i++)
        {
            if (string.Equals(gauges[i].Label, label, StringComparison.OrdinalIgnoreCase))
            {
                return gauges[i];
            }
        }

        return null;
    }

    public static string Format(double? value, string format) =>
        value is { } v
            ? v.ToString(format, CultureInfo.InvariantCulture)
            : TelemetryDisplay.Placeholder;

    /// <summary>Rankine to Fahrenheit — piston temperature groups are read in °F.</summary>
    public static double? RankineToFahrenheit(double? rankine) => rankine is { } r ? r - 459.67 : null;

    public static Point Center(double x, double y) => new(x, y);
}
