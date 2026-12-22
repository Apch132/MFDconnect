using System.Globalization;
using MFDConnect.UI.ViewModels.Mfd;
using MFDConnect.Shared.Presentation.Hud;
using Microsoft.UI;
using Microsoft.UI.Text;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Shapes;
using Windows.Foundation;
using Windows.UI;
using Windows.UI.Text;

namespace MFDConnect.UI.Controls.Hud;

/// <summary>
/// Full-bleed HUD symbology (016.3B). The visual tree is built ONCE per size; every frame only
/// mutates transforms, tick pools and text — the Canvas is never rebuilt. This decouples rendering
/// from SimConnect cadence and keeps perceived motion near 60 FPS.
/// Attitude uses <see cref="HudAttitudeConventions"/> (raw MSFS signs → pilot view).
/// </summary>
public sealed partial class HudSymbologyView : UserControl
{
    public static readonly DependencyProperty ModelProperty =
        DependencyProperty.Register(
            nameof(Model),
            typeof(HudSymbologyModel),
            typeof(HudSymbologyView),
            new PropertyMetadata(HudSymbologyModel.Empty, OnModelChanged));

    private readonly SolidColorBrush Phosphor = new(Color.FromArgb(255, 0x3E, 0xC4, 0x78));
    private readonly SolidColorBrush PhosphorDim = new(Color.FromArgb(255, 0x2A, 0x8F, 0x56));
    private readonly SolidColorBrush Nav = new(Color.FromArgb(255, 0x3D, 0xB8, 0xC9));
    private static readonly SolidColorBrush Caution = new(Color.FromArgb(255, 0xC9, 0xA2, 0x27));
    private static readonly SolidColorBrush Black = new(Colors.Black);

    private const double Px = HudSymbologyMetrics.PitchPixelsPerDegree;

    private bool _built;
    private double _w;
    private double _h;
    private double _cx;
    private double _cy;

    // Attitude (horizon + pitch ladder, rotated/translated as one).
    private Canvas _attClip = null!;
    private Canvas _attLayer = null!;
    private TranslateTransform _attTranslate = null!;
    private RotateTransform _attRotate = null!;

    // Flight path marker.
    private Canvas _fpmLayer = null!;
    private TranslateTransform _fpmTranslate = null!;

    // Heading tape.
    private Canvas _hdgGroup = null!;
    private readonly List<Line> _hdgTicks = [];
    private readonly List<TextBlock> _hdgLabels = [];
    private TextBlock _hdgReadout = null!;
    private double _hdgLeft;
    private double _hdgTapeWidth;
    private double _hdgTop;
    private double _hdgHeight;

    // IAS tape.
    private Canvas _iasGroup = null!;
    private readonly List<Line> _iasTicks = [];
    private readonly List<TextBlock> _iasLabels = [];
    private TextBlock _iasReadout = null!;
    private TextBlock _machReadout = null!;
    private TextBlock _gsReadout = null!;
    private double _iasLeft;
    private double _iasTapeWidth;
    private double _iasTop;
    private double _iasHeight;

    // ALT tape.
    private Canvas _altGroup = null!;
    private readonly List<Line> _altTicks = [];
    private readonly List<TextBlock> _altLabels = [];
    private TextBlock _altReadout = null!;
    private TextBlock _aglReadout = null!;
    private TextBlock _baroReadout = null!;
    private double _altLeft;
    private double _altTapeWidth;
    private double _altTop;
    private double _altHeight;

    // VS scale.
    private Canvas _vsGroup = null!;
    private Polygon _vsPointer = null!;
    private TranslateTransform _vsPointerTranslate = null!;
    private TextBlock _vsReadout = null!;

    // Secondary readouts.
    private TextBlock _aoaReadout = null!;
    private TextBlock _gReadout = null!;
    private TextBlock _rollReadout = null!;
    private TextBlock _windReadout = null!;
    private Canvas _windArrow = null!;
    private RotateTransform _windArrowRotate = null!;
    private TextBlock _qnhReadout = null!;
    private TextBlock _oatReadout = null!;
    private TextBlock _zuluReadout = null!;
    private TextBlock _simTimeReadout = null!;
    private TextBlock _sysTimeReadout = null!;
    private TextBlock _latReadout = null!;
    private TextBlock _lonReadout = null!;

    // Mode flags.
    private TextBlock _apFlag = null!;
    private TextBlock _atFlag = null!;

    public HudSymbologyView()
    {
        InitializeComponent();
        Loaded += (_, _) => Rebuild();
    }

    public HudSymbologyModel Model
    {
        get => (HudSymbologyModel)GetValue(ModelProperty);
        set => SetValue(ModelProperty, value);
    }

    private static void OnModelChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is HudSymbologyView view && view._built)
        {
            view.ApplyModel(view.Model ?? HudSymbologyModel.Empty);
        }
    }

    private void OnCanvasSizeChanged(object sender, SizeChangedEventArgs e) => Rebuild();

    /// <summary>Rebuilds the static tree for the current size, then applies the current model.</summary>
    private void Rebuild()
    {
        if (RootCanvas is null)
        {
            return;
        }

        var width = RootCanvas.ActualWidth;
        var height = RootCanvas.ActualHeight;
        if (width < 32 || height < 32)
        {
            return;
        }

        _w = width;
        _h = height;
        _cx = width / 2;
        _cy = height / 2;

        RootCanvas.Children.Clear();
        RootCanvas.Background = _mode == HudFlirMode.Off ? Black : null;
        _hdgTicks.Clear();
        _hdgLabels.Clear();
        _iasTicks.Clear();
        _iasLabels.Clear();
        _altTicks.Clear();
        _altLabels.Clear();

        BuildAttitude();
        BuildAircraftReference();
        BuildFlightPathMarker();
        BuildHeadingTape();
        BuildIasTape();
        BuildAltTape();
        BuildVsScale();
        BuildSecondaryReadouts();
        BuildModeFlags();

        _built = true;
        ApplyModel(Model ?? HudSymbologyModel.Empty);
    }

    // ---------------------------------------------------------------- build

    private void BuildAttitude()
    {
        _attClip = new Canvas
        {
            Width = _w,
            Height = _h,
            Clip = new RectangleGeometry { Rect = new Rect(_w * 0.15, _h * 0.10, _w * 0.70, _h * 0.68) },
            Visibility = Visibility.Collapsed,
        };

        _attTranslate = new TranslateTransform();
        _attRotate = new RotateTransform { CenterX = _cx, CenterY = _cy };
        _attLayer = new Canvas
        {
            Width = _w,
            Height = _h,
            RenderTransform = new TransformGroup { Children = { _attTranslate, _attRotate } },
        };
        _attClip.Children.Add(_attLayer);
        RootCanvas.Children.Add(_attClip);

        // Horizon line with a boresight gap.
        _attLayer.Children.Add(new Line
        {
            X1 = _cx - _w * 0.26,
            Y1 = _cy,
            X2 = _cx - 22,
            Y2 = _cy,
            Stroke = Phosphor,
            StrokeThickness = 2,
        });
        _attLayer.Children.Add(new Line
        {
            X1 = _cx + 22,
            Y1 = _cy,
            X2 = _cx + _w * 0.26,
            Y2 = _cy,
            Stroke = Phosphor,
            StrokeThickness = 2,
        });

        // Pitch ladder, expressed in pilot degrees (up positive), solidary with the horizon.
        for (var deg = -90; deg <= 90; deg += (int)HudSymbologyMetrics.PitchTickIntervalDegrees)
        {
            if (deg == 0)
            {
                continue;
            }

            var y = _cy + HudAttitudeConventions.PitchLadderMarkOffsetY(deg, Px);
            var major = deg % 10 == 0;
            var halfW = major ? 42d : 26d;
            var line = new Line
            {
                X1 = _cx - halfW,
                Y1 = y,
                X2 = _cx + halfW,
                Y2 = y,
                Stroke = PhosphorDim,
                StrokeThickness = major ? 1.8 : 1.2,
            };
            if (deg < 0)
            {
                line.StrokeDashArray = [4, 3];
            }

            _attLayer.Children.Add(line);

            if (major)
            {
                var label = FormatSigned(deg);
                _attLayer.Children.Add(MakeText(label, _cx - halfW - 26, y - 8, 11, PhosphorDim));
                _attLayer.Children.Add(MakeText(label, _cx + halfW + 4, y - 8, 11, PhosphorDim));
            }
        }
    }

    private void BuildAircraftReference()
    {
        // Fixed waterline boresight (never moves — it is the aircraft symbol).
        var geo = new PathGeometry();
        var fig = new PathFigure { StartPoint = new Point(_cx - 42, _cy), IsClosed = false };
        fig.Segments.Add(new LineSegment { Point = new Point(_cx - 14, _cy) });
        fig.Segments.Add(new LineSegment { Point = new Point(_cx - 7, _cy + 8) });
        fig.Segments.Add(new LineSegment { Point = new Point(_cx, _cy) });
        fig.Segments.Add(new LineSegment { Point = new Point(_cx + 7, _cy + 8) });
        fig.Segments.Add(new LineSegment { Point = new Point(_cx + 14, _cy) });
        fig.Segments.Add(new LineSegment { Point = new Point(_cx + 42, _cy) });
        geo.Figures.Add(fig);
        RootCanvas.Children.Add(new Microsoft.UI.Xaml.Shapes.Path
        {
            Data = geo,
            Stroke = Phosphor,
            StrokeThickness = 2.4,
            StrokeLineJoin = PenLineJoin.Miter,
        });
    }

    private void BuildFlightPathMarker()
    {
        _fpmTranslate = new TranslateTransform();
        _fpmLayer = new Canvas
        {
            Width = _w,
            Height = _h,
            Visibility = Visibility.Collapsed,
            RenderTransform = _fpmTranslate,
        };

        var ring = new Ellipse
        {
            Width = 16,
            Height = 16,
            Stroke = Phosphor,
            StrokeThickness = 2,
            Fill = Black,
        };
        Canvas.SetLeft(ring, _cx - 8);
        Canvas.SetTop(ring, _cy - 8);
        _fpmLayer.Children.Add(ring);
        _fpmLayer.Children.Add(new Line { X1 = _cx - 22, Y1 = _cy, X2 = _cx - 8, Y2 = _cy, Stroke = Phosphor, StrokeThickness = 2 });
        _fpmLayer.Children.Add(new Line { X1 = _cx + 8, Y1 = _cy, X2 = _cx + 22, Y2 = _cy, Stroke = Phosphor, StrokeThickness = 2 });
        _fpmLayer.Children.Add(new Line { X1 = _cx, Y1 = _cy - 18, X2 = _cx, Y2 = _cy - 8, Stroke = Phosphor, StrokeThickness = 2 });
        RootCanvas.Children.Add(_fpmLayer);
    }

    private void BuildHeadingTape()
    {
        _hdgTapeWidth = Math.Min(_w * 0.62, 470);
        _hdgLeft = _cx - _hdgTapeWidth / 2;
        _hdgTop = _h * 0.03;
        _hdgHeight = 34;

        _hdgGroup = new Canvas { Width = _w, Height = _h, Visibility = Visibility.Collapsed };
        RootCanvas.Children.Add(_hdgGroup);

        var box = new Rectangle
        {
            Width = _hdgTapeWidth,
            Height = _hdgHeight,
            Stroke = PhosphorDim,
            StrokeThickness = 1,
            Fill = Black,
        };
        Canvas.SetLeft(box, _hdgLeft);
        Canvas.SetTop(box, _hdgTop);
        _hdgGroup.Children.Add(box);

        var clip = new Canvas
        {
            Width = _w,
            Height = _h,
            Clip = new RectangleGeometry { Rect = new Rect(_hdgLeft, _hdgTop, _hdgTapeWidth, _hdgHeight) },
        };
        _hdgGroup.Children.Add(clip);
        for (var i = 0; i < 16; i++)
        {
            _hdgTicks.Add(NewTick(clip, Phosphor));
        }

        for (var i = 0; i < 10; i++)
        {
            _hdgLabels.Add(NewLabel(clip, 11, Phosphor, FontWeights.Normal));
        }

        _hdgGroup.Children.Add(new Polygon
        {
            Points =
            [
                new Point(_cx, _hdgTop + _hdgHeight + 1),
                new Point(_cx - 6, _hdgTop + _hdgHeight + 10),
                new Point(_cx + 6, _hdgTop + _hdgHeight + 10),
            ],
            Fill = Phosphor,
        });

        var readoutBox = new Rectangle
        {
            Width = 52,
            Height = 26,
            Stroke = Phosphor,
            StrokeThickness = 2,
            Fill = Black,
        };
        Canvas.SetLeft(readoutBox, _cx - 26);
        Canvas.SetTop(readoutBox, _hdgTop + _hdgHeight + 10);
        _hdgGroup.Children.Add(readoutBox);

        _hdgReadout = MakeText("---", _cx - 18, _hdgTop + _hdgHeight + 13, 15, Phosphor, FontWeights.SemiBold);
        _hdgGroup.Children.Add(_hdgReadout);
    }

    private void BuildIasTape()
    {
        _iasTapeWidth = 70;
        _iasHeight = Math.Min(_h * 0.54, 400);
        _iasLeft = _w * 0.11;
        _iasTop = _cy - _iasHeight / 2;

        _iasGroup = new Canvas { Width = _w, Height = _h, Visibility = Visibility.Collapsed };
        RootCanvas.Children.Add(_iasGroup);

        _iasGroup.Children.Add(MakeText("IAS", _iasLeft + 18, _iasTop - 16, 11, PhosphorDim));
        var box = new Rectangle
        {
            Width = _iasTapeWidth,
            Height = _iasHeight,
            Stroke = PhosphorDim,
            StrokeThickness = 1,
            Fill = Black,
        };
        Canvas.SetLeft(box, _iasLeft);
        Canvas.SetTop(box, _iasTop);
        _iasGroup.Children.Add(box);

        var clip = new Canvas
        {
            Width = _w,
            Height = _h,
            Clip = new RectangleGeometry { Rect = new Rect(_iasLeft, _iasTop, _iasTapeWidth, _iasHeight) },
        };
        _iasGroup.Children.Add(clip);
        for (var i = 0; i < 22; i++)
        {
            _iasTicks.Add(NewTick(clip, Phosphor));
        }

        for (var i = 0; i < 14; i++)
        {
            _iasLabels.Add(NewLabel(clip, 12, Phosphor, FontWeights.Normal));
        }

        BuildChevronBox(_iasGroup, _iasLeft - 2, _cy - 14, _iasTapeWidth + 6, 28, pointingRight: true);
        _iasReadout = MakeText("---", _iasLeft + 12, _cy - 8, 18, Phosphor, FontWeights.SemiBold);
        _iasGroup.Children.Add(_iasReadout);

        _iasGroup.Children.Add(MakeText("KT", _iasLeft + 22, _iasTop + _iasHeight + 4, 10, PhosphorDim));

        _machReadout = MakeText(string.Empty, _iasLeft - 4, _iasTop - 34, 13, Phosphor);
        _iasGroup.Children.Add(_machReadout);
        _gsReadout = MakeText(string.Empty, _iasLeft - 4, _iasTop - 52, 12, PhosphorDim);
        _iasGroup.Children.Add(_gsReadout);
    }

    private void BuildAltTape()
    {
        _altTapeWidth = 80;
        _altHeight = Math.Min(_h * 0.54, 400);
        _altLeft = _w * 0.775;
        _altTop = _cy - _altHeight / 2;

        _altGroup = new Canvas { Width = _w, Height = _h, Visibility = Visibility.Collapsed };
        RootCanvas.Children.Add(_altGroup);

        _altGroup.Children.Add(MakeText("ALT", _altLeft + 24, _altTop - 16, 11, PhosphorDim));
        var box = new Rectangle
        {
            Width = _altTapeWidth,
            Height = _altHeight,
            Stroke = PhosphorDim,
            StrokeThickness = 1,
            Fill = Black,
        };
        Canvas.SetLeft(box, _altLeft);
        Canvas.SetTop(box, _altTop);
        _altGroup.Children.Add(box);

        var clip = new Canvas
        {
            Width = _w,
            Height = _h,
            Clip = new RectangleGeometry { Rect = new Rect(_altLeft, _altTop, _altTapeWidth, _altHeight) },
        };
        _altGroup.Children.Add(clip);
        for (var i = 0; i < 34; i++)
        {
            _altTicks.Add(NewTick(clip, Phosphor));
        }

        for (var i = 0; i < 12; i++)
        {
            _altLabels.Add(NewLabel(clip, 12, Phosphor, FontWeights.Normal));
        }

        BuildChevronBox(_altGroup, _altLeft - 4, _cy - 14, _altTapeWidth + 8, 28, pointingRight: false);
        _altReadout = MakeText("---", _altLeft + 10, _cy - 8, 16, Phosphor, FontWeights.SemiBold);
        _altGroup.Children.Add(_altReadout);

        _altGroup.Children.Add(MakeText("FT", _altLeft + 28, _altTop + _altHeight + 4, 10, PhosphorDim));

        _aglReadout = MakeText(string.Empty, _altLeft, _altTop - 34, 12, Caution);
        _altGroup.Children.Add(_aglReadout);
        _baroReadout = MakeText(string.Empty, _altLeft, _altTop - 52, 12, PhosphorDim);
        _altGroup.Children.Add(_baroReadout);
    }

    private void BuildVsScale()
    {
        var scaleHeight = Math.Min(_h * 0.46, 300);
        var left = _w * 0.90;
        var top = _cy - scaleHeight / 2;
        const double scaleWidth = 26;

        _vsGroup = new Canvas { Width = _w, Height = _h, Visibility = Visibility.Collapsed };
        RootCanvas.Children.Add(_vsGroup);

        _vsGroup.Children.Add(MakeText("VS", left + 4, top - 16, 11, PhosphorDim));
        var box = new Rectangle
        {
            Width = scaleWidth,
            Height = scaleHeight,
            Stroke = PhosphorDim,
            StrokeThickness = 1,
            Fill = Black,
        };
        Canvas.SetLeft(box, left);
        Canvas.SetTop(box, top);
        _vsGroup.Children.Add(box);

        foreach (var mark in new[] { -2000d, -1000, 0, 1000, 2000 })
        {
            var y = _cy - (mark / 100d) * HudSymbologyMetrics.VsPixelsPerHundredFpm;
            if (y < top || y > top + scaleHeight)
            {
                continue;
            }

            _vsGroup.Children.Add(new Line
            {
                X1 = left,
                Y1 = y,
                X2 = left + 9,
                Y2 = y,
                Stroke = PhosphorDim,
                StrokeThickness = 1,
            });
        }

        _vsPointerTranslate = new TranslateTransform();
        _vsPointer = new Polygon
        {
            Points =
            [
                new Point(left + 10, _cy),
                new Point(left + 24, _cy - 6),
                new Point(left + 24, _cy + 6),
            ],
            Fill = Phosphor,
            RenderTransform = _vsPointerTranslate,
        };
        _vsGroup.Children.Add(_vsPointer);

        _vsReadout = MakeText("0", left - 2, top + scaleHeight + 4, 11, Phosphor);
        _vsGroup.Children.Add(_vsReadout);
    }

    private void BuildSecondaryReadouts()
    {
        // Bottom-left column: AoA, G, roll, wind (+ direction arrow). Anchored to the lower-left
        // corner so the useful area is filled instead of leaving the sides empty (016.3D).
        var xLeft = _w * 0.035;
        var yLeft = _h * 0.80;
        _aoaReadout = MakeText(string.Empty, xLeft, yLeft, 14, Phosphor);
        _gReadout = MakeText(string.Empty, xLeft, yLeft + 20, 14, Phosphor);
        _rollReadout = MakeText(string.Empty, xLeft, yLeft + 40, 12, PhosphorDim);
        _windReadout = MakeText(string.Empty, xLeft, yLeft + 62, 12, Nav);
        RootCanvas.Children.Add(_aoaReadout);
        RootCanvas.Children.Add(_gReadout);
        RootCanvas.Children.Add(_rollReadout);
        RootCanvas.Children.Add(_windReadout);

        // Wind direction arrow (rotates to show where the wind blows, relative to heading).
        var ax = xLeft + 118;
        var ay = yLeft + 68;
        _windArrowRotate = new RotateTransform { CenterX = ax, CenterY = ay };
        _windArrow = new Canvas
        {
            Width = _w,
            Height = _h,
            Visibility = Visibility.Collapsed,
            RenderTransform = _windArrowRotate,
        };
        _windArrow.Children.Add(new Line { X1 = ax, Y1 = ay + 9, X2 = ax, Y2 = ay - 9, Stroke = Nav, StrokeThickness = 2 });
        _windArrow.Children.Add(new Line { X1 = ax, Y1 = ay - 9, X2 = ax - 4, Y2 = ay - 3, Stroke = Nav, StrokeThickness = 2 });
        _windArrow.Children.Add(new Line { X1 = ax, Y1 = ay - 9, X2 = ax + 4, Y2 = ay - 3, Stroke = Nav, StrokeThickness = 2 });
        RootCanvas.Children.Add(_windArrow);

        // Top-left: geographic coordinates.
        _latReadout = MakeText(string.Empty, xLeft, _h * 0.11, 12, PhosphorDim);
        _lonReadout = MakeText(string.Empty, xLeft, _h * 0.11 + 18, 12, PhosphorDim);
        RootCanvas.Children.Add(_latReadout);
        RootCanvas.Children.Add(_lonReadout);

        // Bottom-right column: OAT (°C/°F), QNH, Zulu / sim-local / system clocks.
        var xRight = _w * 0.70;
        var yRight = _h * 0.80;
        _oatReadout = MakeText(string.Empty, xRight, yRight, 12, PhosphorDim);
        _qnhReadout = MakeText(string.Empty, xRight, yRight + 18, 12, Phosphor);
        _zuluReadout = MakeText(string.Empty, xRight, yRight + 40, 12, Phosphor);
        _simTimeReadout = MakeText(string.Empty, xRight, yRight + 58, 12, PhosphorDim);
        _sysTimeReadout = MakeText(string.Empty, xRight, yRight + 76, 12, PhosphorDim);
        RootCanvas.Children.Add(_oatReadout);
        RootCanvas.Children.Add(_qnhReadout);
        RootCanvas.Children.Add(_zuluReadout);
        RootCanvas.Children.Add(_simTimeReadout);
        RootCanvas.Children.Add(_sysTimeReadout);
    }

    private void BuildModeFlags()
    {
        _apFlag = MakeText("AP", _cx - 36, _h - 110, 14, Phosphor, FontWeights.SemiBold);
        _atFlag = MakeText("AT", _cx, _h - 110, 14, Caution, FontWeights.SemiBold);
        _apFlag.Visibility = Visibility.Collapsed;
        _atFlag.Visibility = Visibility.Collapsed;
        RootCanvas.Children.Add(_apFlag);
        RootCanvas.Children.Add(_atFlag);
    }

    // ---------------------------------------------------------------- update

    /// <summary>Per-frame update: mutates transforms/pools/text only — no allocation of the tree.</summary>
    private void ApplyModel(HudSymbologyModel model)
    {
        if (!_built)
        {
            return;
        }

        UpdateAttitude(model);
        UpdateFlightPathMarker(model);
        UpdateHeading(model);
        UpdateIas(model);
        UpdateAlt(model);
        UpdateVs(model);
        UpdateSecondary(model);
        UpdateModes(model);
    }

    private void UpdateAttitude(HudSymbologyModel model)
    {
        _attClip.Visibility = model.HasAttitude ? Visibility.Visible : Visibility.Collapsed;
        if (!model.HasAttitude)
        {
            return;
        }

        _attTranslate.Y = HudAttitudeConventions.HorizonOffsetY(model.PitchDegrees, Px);
        _attRotate.Angle = HudAttitudeConventions.AttitudeRotateDegrees(model.BankDegrees);
    }

    private void UpdateFlightPathMarker(HudSymbologyModel model)
    {
        _fpmLayer.Visibility = model.HasFlightPathMarker ? Visibility.Visible : Visibility.Collapsed;
        if (!model.HasFlightPathMarker)
        {
            return;
        }

        _fpmTranslate.Y = HudAttitudeConventions.FlightPathOffsetY(model.AngleOfAttackDegrees, Px);
    }

    private void UpdateHeading(HudSymbologyModel model)
    {
        _hdgGroup.Visibility = model.HasHeading ? Visibility.Visible : Visibility.Collapsed;
        if (!model.HasHeading)
        {
            return;
        }

        var hdg = model.HeadingMagneticDegrees;
        var px = HudSymbologyMetrics.HeadingPixelsPerDegree;
        var start = hdg - (_hdgTapeWidth / 2) / px;
        var end = hdg + (_hdgTapeWidth / 2) / px;

        var ti = 0;
        var li = 0;
        for (var tick = Math.Floor(start / 10) * 10; tick <= end; tick += 10)
        {
            var x = _cx + (tick - hdg) * px;
            if (x < _hdgLeft + 4 || x > _hdgLeft + _hdgTapeWidth - 4)
            {
                continue;
            }

            var normalized = NormalizeHeading(tick);
            var major = normalized % 30 < 0.01 || normalized % 30 > 29.99;
            if (ti < _hdgTicks.Count)
            {
                var line = _hdgTicks[ti++];
                line.X1 = x;
                line.X2 = x;
                line.Y1 = _hdgTop + _hdgHeight - (major ? 14 : 8);
                line.Y2 = _hdgTop + _hdgHeight;
                line.StrokeThickness = major ? 2 : 1;
                line.Visibility = Visibility.Visible;
            }

            if (major && li < _hdgLabels.Count)
            {
                var label = _hdgLabels[li++];
                label.Text = FormatHeading(normalized);
                Canvas.SetLeft(label, x - 12);
                Canvas.SetTop(label, _hdgTop + 2);
                label.Visibility = Visibility.Visible;
            }
        }

        HideFrom(_hdgTicks, ti);
        HideFrom(_hdgLabels, li);
        _hdgReadout.Text = FormatHeading(hdg);
    }

    private void UpdateIas(HudSymbologyModel model)
    {
        _iasGroup.Visibility = model.HasIas ? Visibility.Visible : Visibility.Collapsed;
        if (!model.HasIas)
        {
            return;
        }

        var ias = model.IndicatedAirspeedKnots;
        var pxPerKt = HudSymbologyMetrics.IasPixelsPerKnot;
        var halfRange = (_iasHeight / 2) / pxPerKt;

        var ti = 0;
        var li = 0;
        for (var tick = Math.Floor((ias - halfRange) / 10) * 10; tick <= ias + halfRange; tick += 10)
        {
            if (tick < 0)
            {
                continue;
            }

            var y = _cy - (tick - ias) * pxPerKt;
            if (y < _iasTop + 4 || y > _iasTop + _iasHeight - 4)
            {
                continue;
            }

            var major = Math.Abs(tick % 20) < 0.01;
            if (ti < _iasTicks.Count)
            {
                var line = _iasTicks[ti++];
                line.X1 = _iasLeft + _iasTapeWidth - (major ? 16 : 9);
                line.X2 = _iasLeft + _iasTapeWidth;
                line.Y1 = y;
                line.Y2 = y;
                line.StrokeThickness = 1.4;
                line.Visibility = Visibility.Visible;
            }

            if (major && li < _iasLabels.Count)
            {
                var label = _iasLabels[li++];
                label.Text = ((int)tick).ToString(CultureInfo.InvariantCulture);
                Canvas.SetLeft(label, _iasLeft + 4);
                Canvas.SetTop(label, y - 7);
                label.Visibility = Visibility.Visible;
            }
        }

        HideFrom(_iasTicks, ti);
        HideFrom(_iasLabels, li);
        _iasReadout.Text = ((int)Math.Round(ias)).ToString(CultureInfo.InvariantCulture);

        SetOptional(_machReadout, model.HasMach, () => "M " + model.Mach.ToString("0.00", CultureInfo.InvariantCulture));
        SetOptional(_gsReadout, model.HasGroundSpeed, () => "GS " + ((int)Math.Round(model.GroundSpeedKnots)).ToString(CultureInfo.InvariantCulture));
    }

    private void UpdateAlt(HudSymbologyModel model)
    {
        _altGroup.Visibility = model.HasAltitude ? Visibility.Visible : Visibility.Collapsed;
        if (!model.HasAltitude)
        {
            return;
        }

        var alt = model.IndicatedAltitudeFeet;
        var pxPerFt = HudSymbologyMetrics.AltPixelsPerFoot;
        var halfRange = (_altHeight / 2) / pxPerFt;

        var ti = 0;
        var li = 0;
        for (var tick = Math.Floor((alt - halfRange) / 100) * 100; tick <= alt + halfRange; tick += 100)
        {
            var y = _cy - (tick - alt) * pxPerFt;
            if (y < _altTop + 4 || y > _altTop + _altHeight - 4)
            {
                continue;
            }

            var major = Math.Abs(tick % 500) < 0.01;
            if (ti < _altTicks.Count)
            {
                var line = _altTicks[ti++];
                line.X1 = _altLeft;
                line.X2 = _altLeft + (major ? 16 : 9);
                line.Y1 = y;
                line.Y2 = y;
                line.StrokeThickness = 1.4;
                line.Visibility = Visibility.Visible;
            }

            if (major && li < _altLabels.Count)
            {
                var label = _altLabels[li++];
                label.Text = ((int)tick).ToString(CultureInfo.InvariantCulture);
                Canvas.SetLeft(label, _altLeft + 20);
                Canvas.SetTop(label, y - 7);
                label.Visibility = Visibility.Visible;
            }
        }

        HideFrom(_altTicks, ti);
        HideFrom(_altLabels, li);
        _altReadout.Text = ((int)Math.Round(alt)).ToString(CultureInfo.InvariantCulture);

        SetOptional(_aglReadout, model.HasAgl, () => "AGL " + ((int)Math.Round(model.RadioAltitudeFeet)).ToString(CultureInfo.InvariantCulture));
        SetOptional(_baroReadout, model.HasQnh, () => "BARO " + model.QnhMillibars.ToString("0", CultureInfo.InvariantCulture));
    }

    private void UpdateVs(HudSymbologyModel model)
    {
        _vsGroup.Visibility = model.HasVerticalSpeed ? Visibility.Visible : Visibility.Collapsed;
        if (!model.HasVerticalSpeed)
        {
            return;
        }

        var vs = Math.Clamp(model.VerticalSpeedFeetPerMinute, -HudSymbologyMetrics.VsHalfRangeFpm, HudSymbologyMetrics.VsHalfRangeFpm);
        var pointerY = _cy - (vs / 100d) * HudSymbologyMetrics.VsPixelsPerHundredFpm;
        _vsPointerTranslate.Y = pointerY - _cy;
        _vsReadout.Text = ((int)Math.Round(model.VerticalSpeedFeetPerMinute)).ToString(CultureInfo.InvariantCulture);
    }

    private void UpdateSecondary(HudSymbologyModel model)
    {
        SetOptional(_aoaReadout, model.HasAoa, () => "α " + model.AngleOfAttackDegrees.ToString("0.0", CultureInfo.InvariantCulture));
        SetOptional(_gReadout, model.HasGLoad, () => "G " + model.GLoad.ToString("0.0", CultureInfo.InvariantCulture));
        SetOptional(_rollReadout, model.HasAttitude, () => "R " + ((int)Math.Round(model.BankDegrees)).ToString(CultureInfo.InvariantCulture) + "°");

        SetOptional(
            _windReadout,
            model.HasWind,
            () => "WIND " + FormatHeading(model.WindDirectionDegreesTrue) + "/"
                + ((int)Math.Round(model.WindVelocityKnots)).ToString(CultureInfo.InvariantCulture));

        // Arrow points where the wind blows toward, relative to the aircraft nose when heading is known.
        _windArrow.Visibility = model.HasWind ? Visibility.Visible : Visibility.Collapsed;
        if (model.HasWind)
        {
            var reference = model.HasHeading ? model.HeadingMagneticDegrees : 0d;
            _windArrowRotate.Angle = model.WindDirectionDegreesTrue - reference + 180d;
        }

        SetOptional(_qnhReadout, model.HasQnh, () => "QNH " + model.QnhMillibars.ToString("0", CultureInfo.InvariantCulture));
        SetOptional(
            _oatReadout,
            model.HasOat,
            () =>
            {
                var c = model.OatCelsius;
                var f = (c * 9d / 5d) + 32d;
                return "OAT " + ((int)Math.Round(c)).ToString(CultureInfo.InvariantCulture) + "°C  "
                    + ((int)Math.Round(f)).ToString(CultureInfo.InvariantCulture) + "°F";
            });

        SetOptional(_zuluReadout, model.HasZuluTime, () => "Z   " + model.ZuluTime.ToString("HH:mm:ss", CultureInfo.InvariantCulture));
        SetOptional(_simTimeReadout, model.HasLocalTime, () => "LT  " + model.LocalTime.ToString("HH:mm:ss", CultureInfo.InvariantCulture));

        // System clock is always available (not SimConnect-gated).
        _sysTimeReadout.Text = "SYS " + DateTimeOffset.Now.ToString("HH:mm:ss", CultureInfo.InvariantCulture);
        _sysTimeReadout.Visibility = Visibility.Visible;

        SetOptional(_latReadout, model.HasPosition, () => "LAT " + FormatLatitude(model.LatitudeDegrees));
        SetOptional(_lonReadout, model.HasPosition, () => "LON " + FormatLongitude(model.LongitudeDegrees));
    }

    private static string FormatLatitude(double degrees)
    {
        var hemi = degrees >= 0 ? 'N' : 'S';
        var abs = Math.Abs(degrees);
        var deg = (int)abs;
        var min = (abs - deg) * 60d;
        return string.Create(CultureInfo.InvariantCulture, $"{hemi}{deg:00}°{min:00.0}'");
    }

    private static string FormatLongitude(double degrees)
    {
        var hemi = degrees >= 0 ? 'E' : 'W';
        var abs = Math.Abs(degrees);
        var deg = (int)abs;
        var min = (abs - deg) * 60d;
        return string.Create(CultureInfo.InvariantCulture, $"{hemi}{deg:000}°{min:00.0}'");
    }

    private void UpdateModes(HudSymbologyModel model)
    {
        _apFlag.Visibility = model.HasAutopilot && model.AutopilotEngaged ? Visibility.Visible : Visibility.Collapsed;
        _atFlag.Visibility = model.HasAutothrottle && model.AutothrottleArmed ? Visibility.Visible : Visibility.Collapsed;
    }

    // ---------------------------------------------------------------- helpers

    private static void SetOptional(TextBlock block, bool visible, Func<string> text)
    {
        if (visible)
        {
            block.Text = text();
            block.Visibility = Visibility.Visible;
        }
        else
        {
            block.Visibility = Visibility.Collapsed;
        }
    }

    private static void HideFrom<T>(List<T> pool, int index)
        where T : UIElement
    {
        for (var i = index; i < pool.Count; i++)
        {
            pool[i].Visibility = Visibility.Collapsed;
        }
    }

    private static Line NewTick(Canvas parent, Brush stroke)
    {
        var line = new Line { Stroke = stroke, StrokeThickness = 1, Visibility = Visibility.Collapsed };
        parent.Children.Add(line);
        return line;
    }

    private static TextBlock NewLabel(Canvas parent, double size, Brush brush, FontWeight weight)
    {
        var block = new TextBlock
        {
            FontSize = size,
            Foreground = brush,
            FontFamily = new FontFamily("Segoe UI Variable"),
            FontWeight = weight,
            Visibility = Visibility.Collapsed,
        };
        parent.Children.Add(block);
        return block;
    }

    private void BuildChevronBox(Canvas parent, double x, double y, double w, double h, bool pointingRight)
    {
        var tip = pointingRight ? x + w : x;
        var back = pointingRight ? x : x + w;
        var mid = y + h / 2;
        parent.Children.Add(new Polygon
        {
            Points =
            [
                new Point(back, y),
                new Point(tip - (pointingRight ? 10 : -10), y),
                new Point(tip, mid),
                new Point(tip - (pointingRight ? 10 : -10), y + h),
                new Point(back, y + h),
            ],
            Stroke = Phosphor,
            StrokeThickness = 2,
            Fill = Black,
        });
    }

    private static TextBlock MakeText(string text, double x, double y, double size, Brush brush, FontWeight weight)
    {
        var block = new TextBlock
        {
            Text = text,
            FontSize = size,
            Foreground = brush,
            FontFamily = new FontFamily("Segoe UI Variable"),
            FontWeight = weight,
        };
        Canvas.SetLeft(block, x);
        Canvas.SetTop(block, y);
        return block;
    }

    private static TextBlock MakeText(string text, double x, double y, double size, Brush brush) =>
        MakeText(text, x, y, size, brush, FontWeights.Normal);

    private static string FormatHeading(double degrees)
    {
        var h = (int)Math.Round(NormalizeHeading(degrees)) % 360;
        if (h == 0)
        {
            h = 360;
        }

        return h.ToString("000", CultureInfo.InvariantCulture);
    }

    private static string FormatSigned(int value) =>
        value > 0 ? "+" + value.ToString(CultureInfo.InvariantCulture)
            : value.ToString(CultureInfo.InvariantCulture);

    private static double NormalizeHeading(double degrees)
    {
        var h = degrees % 360d;
        return h < 0 ? h + 360d : h;
    }
}
