using MFDConnect.Shared.Models.Mfd;
using MFDConnect.Shared.Presentation;
using Microsoft.UI.Text;
using Microsoft.UI.Xaml;
using Windows.UI.Text;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Shapes;
using Windows.Foundation;

namespace MFDConnect.UI.Controls.Avionics.Systems;

/// <summary>
/// Page title with the notched rule from the frozen jet wireframe.
/// The shell owns HOME / BACK and the OSB labels, so no button chrome is drawn here.
/// </summary>
internal sealed class TitleRulePart
{
    private readonly TextBlock _title;

    public TitleRulePart(
        Canvas host,
        double centerX,
        double baselineY,
        double halfWidth,
        string text,
        Brush accent,
        double fontSize = 22,
        bool drawRule = true)
    {
        ArgumentNullException.ThrowIfNull(host);

        _title = EngineSceneKit.CenteredText(
            host,
            text,
            centerX,
            baselineY - (fontSize * 0.72),
            fontSize,
            accent,
            slotWidth: halfWidth * 2,
            weight: FontWeights.SemiBold,
            letterSpacing: 0.14);

        if (!drawRule)
        {
            return;
        }

        // Notched rule: horizontal runs stepping up around the title block.
        var notchHalf = 128.0;
        var step = 10.0;
        EngineSceneKit.Stroke(host, centerX - halfWidth, baselineY - (fontSize * 0.72) - step, centerX - notchHalf - step, baselineY - (fontSize * 0.72) - step, accent, 1.6, 0.85);
        EngineSceneKit.Stroke(host, centerX - notchHalf - step, baselineY - (fontSize * 0.72) - step, centerX - notchHalf, baselineY - (fontSize * 0.72) - step - step, accent, 1.6, 0.85);
        EngineSceneKit.Stroke(host, centerX + notchHalf, baselineY - (fontSize * 0.72) - step - step, centerX + notchHalf + step, baselineY - (fontSize * 0.72) - step, accent, 1.6, 0.85);
        EngineSceneKit.Stroke(host, centerX + notchHalf + step, baselineY - (fontSize * 0.72) - step, centerX + halfWidth, baselineY - (fontSize * 0.72) - step, accent, 1.6, 0.85);
    }

    public void SetText(string text) => _title.Text = text;
}

/// <summary>
/// Bottom alert band. Renders only real projected warnings — the alert texts printed on the
/// frozen wireframes are never reproduced as literals (doctrine 016.7 §11).
/// </summary>
internal sealed class WarningBandPart
{
    private readonly Rectangle _frame;
    private readonly TextBlock _level;
    private readonly TextBlock _messages;
    private readonly Line _divider;

    public WarningBandPart(
        Canvas host,
        double left,
        double top,
        double width,
        double height)
    {
        ArgumentNullException.ThrowIfNull(host);
        _frame = EngineSceneKit.Box(host, left, top, width, height, EngineSceneKit.Caution, 1.6, null, 2);
        _level = EngineSceneKit.CenteredText(
            host,
            "WARN",
            left + 56,
            top + ((height - 18) / 2),
            14,
            EngineSceneKit.Caution,
            slotWidth: 96,
            letterSpacing: 0.1);
        _divider = EngineSceneKit.Stroke(host, left + 112, top + 4, left + 112, top + height - 4, EngineSceneKit.Caution, 1.4);
        _messages = EngineSceneKit.CenteredText(
            host,
            string.Empty,
            left + 112 + ((width - 112) / 2),
            top + ((height - 18) / 2),
            14,
            EngineSceneKit.Caution,
            slotWidth: width - 120,
            letterSpacing: 0.06);
        SetVisible(false);
    }

    public void Apply(IReadOnlyList<EngineWarningItem> warnings)
    {
        ArgumentNullException.ThrowIfNull(warnings);
        if (warnings.Count == 0)
        {
            SetVisible(false);
            return;
        }

        var anyWarning = false;
        for (var i = 0; i < warnings.Count; i++)
        {
            if (string.Equals(warnings[i].Level, "WARNING", StringComparison.OrdinalIgnoreCase))
            {
                anyWarning = true;
                break;
            }
        }

        var brush = anyWarning ? EngineSceneKit.Warning : EngineSceneKit.Caution;
        _frame.Stroke = brush;
        _level.Foreground = brush;
        _divider.Stroke = brush;
        _messages.Foreground = brush;
        _level.Text = anyWarning ? "WARN" : "CAUT";
        _messages.Text = string.Join("  |  ", warnings.Select(w => w.Message));
        SetVisible(true);
    }

    private void SetVisible(bool visible)
    {
        var visibility = visible ? Visibility.Visible : Visibility.Collapsed;
        _frame.Visibility = visibility;
        _level.Visibility = visibility;
        _divider.Visibility = visibility;
        _messages.Visibility = visibility;
    }
}

/// <summary>
/// Hazard-striped caution box from the turboprop and helicopter wireframes.
/// Shown only when real projected warnings exist.
/// </summary>
internal sealed class HazardBandPart
{
    private readonly Rectangle _frame;
    private readonly List<UIElement> _stripes = [];
    private readonly TextBlock _line1;
    private readonly TextBlock _line2;

    public HazardBandPart(
        Canvas host,
        double left,
        double top,
        double width,
        double height,
        Brush accent)
    {
        ArgumentNullException.ThrowIfNull(host);
        _frame = EngineSceneKit.Box(host, left, top, width, height, accent, 1.8);

        const double stripeBlock = 40;
        AddStripes(host, left + 1.5, top + 1.5, stripeBlock, height - 3, accent);
        AddStripes(host, left + width - stripeBlock - 1.5, top + 1.5, stripeBlock, height - 3, accent);

        var textCenter = left + (width / 2);
        _line1 = EngineSceneKit.CenteredText(host, string.Empty, textCenter, top + (height * 0.18), 15, accent, width - 100, letterSpacing: 0.08);
        _line2 = EngineSceneKit.CenteredText(host, string.Empty, textCenter, top + (height * 0.55), 15, accent, width - 100, letterSpacing: 0.08);
        SetVisible(false);
    }

    public void Apply(IReadOnlyList<EngineWarningItem> warnings)
    {
        ArgumentNullException.ThrowIfNull(warnings);
        if (warnings.Count == 0)
        {
            SetVisible(false);
            return;
        }

        _line1.Text = warnings[0].Message;
        _line2.Text = warnings.Count > 1
            ? string.Join("  ·  ", warnings.Skip(1).Select(w => w.Message))
            : string.Empty;
        SetVisible(true);
    }

    private void AddStripes(Canvas host, double left, double top, double width, double height, Brush accent)
    {
        const double pitch = 11;
        for (var x = -height; x < width; x += pitch)
        {
            var line = new Line
            {
                X1 = left + x,
                Y1 = top + height,
                X2 = left + x + height,
                Y2 = top,
                Stroke = accent,
                StrokeThickness = 4,
                Opacity = 0.85,
            };
            var clip = new RectangleGeometry
            {
                Rect = new Rect(left, top, width, height),
            };
            line.Clip = clip;
            host.Children.Add(line);
            _stripes.Add(line);
        }
    }

    private void SetVisible(bool visible)
    {
        var visibility = visible ? Visibility.Visible : Visibility.Collapsed;
        _frame.Visibility = visibility;
        _line1.Visibility = visibility;
        _line2.Visibility = visibility;
        foreach (var stripe in _stripes)
        {
            stripe.Visibility = visibility;
        }
    }
}

/// <summary>
/// Engine selector strip — the ENGINE / ENG1 / ENG2 box on the jet wireframe.
/// Cell count follows the real propulsive engine count; APU is never a cell.
/// Anomalies on unselected engines stay visible.
/// </summary>
internal sealed class EngineSelectorPart
{
    private const int MaxCells = 4;

    private readonly Rectangle _frame;
    private readonly TextBlock _caption;
    private readonly Rectangle[] _cellFrames = new Rectangle[MaxCells];
    private readonly TextBlock[] _cellLabels = new TextBlock[MaxCells];
    private readonly TextBlock[] _cellValues = new TextBlock[MaxCells];
    private readonly Line[] _dividers = new Line[MaxCells];
    private readonly double _left;
    private readonly double _top;
    private readonly double _width;
    private readonly double _height;
    private Action<int>? _onSelect;

    public EngineSelectorPart(
        Canvas host,
        double left,
        double top,
        double width,
        double height,
        double captionWidth = 0)
    {
        ArgumentNullException.ThrowIfNull(host);
        _left = left;
        _top = top;
        _width = width;
        _height = height;

        _caption = EngineSceneKit.CenteredText(
            host,
            "ENGINE",
            left + (width / 2),
            top - 24,
            14,
            EngineSceneKit.Nav,
            slotWidth: 160,
            letterSpacing: 0.12);
        _ = captionWidth;

        _frame = EngineSceneKit.Box(host, left, top, width, height, EngineSceneKit.Nav, 1.5);

        for (var i = 0; i < MaxCells; i++)
        {
            _cellFrames[i] = EngineSceneKit.Box(host, left, top, 0, height, EngineSceneKit.Green, 1.8, EngineSceneKit.GreenWash);
            _dividers[i] = EngineSceneKit.Stroke(host, left, top, left, top + height, EngineSceneKit.Nav, 1.2);
            _cellLabels[i] = EngineSceneKit.CenteredText(host, string.Empty, left, top + 6, 15, EngineSceneKit.Nav, slotWidth: 120, letterSpacing: 0.08);
            _cellValues[i] = EngineSceneKit.CenteredText(host, string.Empty, left, top + height - 20, 12, EngineSceneKit.InkMuted, slotWidth: 120);
            _cellValues[i].FontFamily = EngineSceneKit.ValueFont;
        }

        var hit = EngineSceneKit.Box(host, left, top, width, height, null, 0, new SolidColorBrush(Microsoft.UI.Colors.Transparent));
        hit.PointerPressed += OnPointerPressed;
        _visibleCells = 0;
    }

    private int _visibleCells;

    /// <summary>Wires the OSB / pointer selection callback owned by the page.</summary>
    public void SetSelectHandler(Action<int> onSelect) => _onSelect = onSelect;

    public void Apply(IReadOnlyList<EngineSynthesisRow> rows, bool visible)
    {
        ArgumentNullException.ThrowIfNull(rows);
        var count = Math.Min(rows.Count, MaxCells);
        _visibleCells = visible ? count : 0;
        var show = visible && count > 0;

        _frame.Visibility = show ? Visibility.Visible : Visibility.Collapsed;
        _caption.Visibility = show ? Visibility.Visible : Visibility.Collapsed;

        var cellWidth = count > 0 ? _width / count : _width;
        for (var i = 0; i < MaxCells; i++)
        {
            var active = show && i < count;
            var cellVisibility = active ? Visibility.Visible : Visibility.Collapsed;
            _cellLabels[i].Visibility = cellVisibility;
            _cellValues[i].Visibility = cellVisibility;
            _dividers[i].Visibility = active && i > 0 ? Visibility.Visible : Visibility.Collapsed;
            if (!active)
            {
                _cellFrames[i].Visibility = Visibility.Collapsed;
                continue;
            }

            var row = rows[i];
            var cellLeft = _left + (i * cellWidth);
            _cellFrames[i].Visibility = row.IsSelected ? Visibility.Visible : Visibility.Collapsed;
            _cellFrames[i].Width = cellWidth;
            Canvas.SetLeft(_cellFrames[i], cellLeft);

            // Line endpoints are already scene coordinates — moving Canvas.Left too would
            // offset the divider twice.
            _dividers[i].X1 = cellLeft;
            _dividers[i].X2 = cellLeft;

            var accent = row.HasAnomaly
                ? EngineSceneKit.Caution
                : row.IsSelected
                    ? EngineSceneKit.Green
                    : EngineSceneKit.Nav;

            _cellLabels[i].Text = row.Label;
            _cellLabels[i].Foreground = accent;
            Canvas.SetLeft(_cellLabels[i], cellLeft + (cellWidth / 2) - 60);

            _cellValues[i].Text = row.HasAnomaly
                ? $"{row.PowerText}  {row.AnomalyHint}"
                : row.PowerText;
            _cellValues[i].Foreground = row.HasAnomaly ? EngineSceneKit.Caution : EngineSceneKit.InkMuted;
            Canvas.SetLeft(_cellValues[i], cellLeft + (cellWidth / 2) - 60);
        }
    }

    private void OnPointerPressed(object sender, Microsoft.UI.Xaml.Input.PointerRoutedEventArgs e)
    {
        if (_onSelect is null || _visibleCells <= 0)
        {
            return;
        }

        var position = e.GetCurrentPoint((UIElement)sender).Position;
        var cellWidth = _width / _visibleCells;
        var index = (int)Math.Floor(position.X / cellWidth);
        if (index >= 0 && index < _visibleCells)
        {
            _onSelect(index);
        }

        _ = _top;
        _ = _height;
    }
}

/// <summary>
/// Bottom function strip. Labels are declarative page context — the shell owns real OSB
/// dispatch, so these are drawn as the wireframe's context row, never as clickable buttons.
/// </summary>
internal sealed class FunctionStripPart
{
    public FunctionStripPart(
        Canvas host,
        double left,
        double top,
        double width,
        double height,
        IReadOnlyList<string> labels,
        int activeIndex,
        Brush activeBrush,
        Brush inactiveBrush,
        bool boxed,
        double fontSize = 14)
    {
        ArgumentNullException.ThrowIfNull(host);
        ArgumentNullException.ThrowIfNull(labels);
        if (labels.Count == 0)
        {
            return;
        }

        var cellWidth = width / labels.Count;
        for (var i = 0; i < labels.Count; i++)
        {
            var cellLeft = left + (i * cellWidth);
            var brush = i == activeIndex ? activeBrush : inactiveBrush;
            if (boxed)
            {
                EngineSceneKit.Box(host, cellLeft + 3, top, cellWidth - 6, height, brush, 1.4);
            }
            else if (i > 0)
            {
                EngineSceneKit.Stroke(host, cellLeft, top + 4, cellLeft, top + height - 4, inactiveBrush, 1.2, 0.8);
            }

            EngineSceneKit.CenteredText(
                host,
                labels[i],
                cellLeft + (cellWidth / 2),
                top + ((height - (fontSize * 1.35)) / 2),
                fontSize,
                brush,
                slotWidth: cellWidth,
                letterSpacing: 0.08);
        }
    }
}

/// <summary>Footer row of labelled system values (piston wireframe bottom strip).</summary>
internal sealed class FooterStripPart
{
    private readonly TextBlock[] _values;

    public FooterStripPart(
        Canvas host,
        double left,
        double top,
        double width,
        IReadOnlyList<string> captions,
        Brush accent)
    {
        ArgumentNullException.ThrowIfNull(host);
        ArgumentNullException.ThrowIfNull(captions);
        _values = new TextBlock[captions.Count];

        EngineSceneKit.Stroke(host, left, top, left + width, top, EngineSceneKit.InkDim, 1, 0.7);

        var cellWidth = captions.Count > 0 ? width / captions.Count : width;
        for (var i = 0; i < captions.Count; i++)
        {
            var center = left + (i * cellWidth) + (cellWidth / 2);
            if (i > 0)
            {
                EngineSceneKit.Stroke(host, left + (i * cellWidth), top + 6, left + (i * cellWidth), top + 40, EngineSceneKit.InkDim, 1, 0.6);
            }

            EngineSceneKit.CenteredText(host, captions[i], center, top + 8, 12, accent, slotWidth: cellWidth, letterSpacing: 0.08);
            _values[i] = EngineSceneKit.CenteredText(host, TelemetryDisplay.Placeholder, center, top + 24, 14, accent, slotWidth: cellWidth);
            _values[i].FontFamily = EngineSceneKit.ValueFont;
        }
    }

    public void SetValue(int index, string text, bool available)
    {
        if (index < 0 || index >= _values.Length)
        {
            return;
        }

        _values[index].Text = text;
        _values[index].Foreground = available ? EngineSceneKit.Green : EngineSceneKit.InkDim;
    }
}

/// <summary>Corner-notched outer frame from the turboprop and helicopter wireframes.</summary>
internal static class ScreenFramePart
{
    public static void DrawNotched(Canvas host, double left, double top, double right, double bottom, Brush brush, double notch = 22)
    {
        ArgumentNullException.ThrowIfNull(host);
        EngineSceneKit.Poly(host, brush, null, 1.4,
            new Point(left + notch, top),
            new Point(right - notch, top),
            new Point(right, top + notch),
            new Point(right, bottom - notch),
            new Point(right - notch, bottom),
            new Point(left + notch, bottom),
            new Point(left, bottom - notch),
            new Point(left, top + notch),
            new Point(left + notch, top));
    }

    public static void DrawRounded(Canvas host, double left, double top, double width, double height, Brush brush, double radius = 14)
    {
        ArgumentNullException.ThrowIfNull(host);
        EngineSceneKit.Box(host, left, top, width, height, brush, 1.6, null, radius);
    }

    /// <summary>Small tag frame (ENG · PREP · 1/2 markers).</summary>
    public static void Tag(Canvas host, double left, double top, double width, double height, string text, Brush brush, double fontSize = 13)
    {
        ArgumentNullException.ThrowIfNull(host);
        EngineSceneKit.Box(host, left, top, width, height, brush, 1.4);
        EngineSceneKit.CenteredText(host, text, left + (width / 2), top + ((height - (fontSize * 1.35)) / 2), fontSize, brush, slotWidth: width, letterSpacing: 0.08);
    }
}
