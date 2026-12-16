using System.Runtime.InteropServices.WindowsRuntime;
using MFDConnect.Core.Radar;
using Microsoft.UI;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Imaging;
using Microsoft.UI.Xaml.Shapes;

namespace MFDConnect.UI.Views.Mfd.Pages;

public sealed partial class RadarPage
{
    // Maximize the common forward sector inside the 768x768 content area.
    private const double OriginX = 384, OriginY = 574, Radius = 420;
    private readonly Canvas _scope = new() { Width = 768, Height = 768, Visibility = Visibility.Collapsed };
    private readonly WriteableBitmap _bitmap = new(Terrain.Width, RadarSweep.Rows);
    private readonly RadarSweep _sweep = new();
    private readonly DispatcherTimer _animation = new() { Interval = TimeSpan.FromMilliseconds(33) };
    private readonly Line _beam = new();
    private readonly Image _echoImage = new();
    private readonly TextBlock _half = Caption(), _outer = Caption(), _footer = Caption(17, 728);
    private readonly StackPanel _legend = new() { Orientation = Orientation.Horizontal, Spacing = 9 };
    private RadarMode _mode;
    private int _range;
    private bool _hidden;

    private static TextBlock Caption(int size = 19, double width = 64) => new()
    {
        Width = width, TextAlignment = TextAlignment.Center, FontSize = size,
        Foreground = new SolidColorBrush(Colors.Cyan)
    };

    private void CreateScope()
    {
        _canvas.Children.Add(_scope);
        void Place(FrameworkElement item, double x, double y)
        {
            Canvas.SetLeft(item, x);
            Canvas.SetTop(item, y);
            _scope.Children.Add(item);
        }

        double pitch = Radius / (Terrain.Width / 2);
        _echoImage.Width = Terrain.Width*pitch;
        _echoImage.Height = RadarSweep.Rows*pitch;
        _echoImage.Source = _bitmap;
        _echoImage.Stretch = Stretch.Fill;
        Place(_echoImage, OriginX-Radius-pitch/2, OriginY-Radius-pitch/2);
        var ink = new SolidColorBrush(Colors.SpringGreen);
        foreach (double radius in new[] {Radius/2, Radius})
        {
            var arc = new Polyline { Stroke = ink, StrokeThickness = 1.5, Opacity = 0.8 };
            for (int angle = -RadarSweep.HalfAngle; angle <= RadarSweep.HalfAngle; angle++)
            {
                var (x,y) = RadarSweep.Project(angle,radius);
                arc.Points.Add(new Windows.Foundation.Point(OriginX+x, OriginY-y));
            }
            Place(arc,0,0);
        }
        for (int angle = -RadarSweep.HalfAngle; angle <= RadarSweep.HalfAngle; angle += 15)
        {
            var (x,y) = RadarSweep.Project(angle,Radius);
            var (u,v) = RadarSweep.Project(angle, Math.Abs(angle) == RadarSweep.HalfAngle
                ? 0 : Radius - (angle % 30 == 0 ? 16 : 8));
            Place(new Line { X1 = OriginX+u, Y1 = OriginY-v, X2 = OriginX+x, Y2 = OriginY-y,
                Stroke = ink, StrokeThickness = 2, Opacity = 0.8 },0,0);
        }
        _beam.X1 = OriginX;
        _beam.Y1 = OriginY;
        _beam.Stroke = ink;
        _beam.StrokeThickness = 2.5;
        Place(_beam,0,0);
        Place(_outer, OriginX-32, OriginY-Radius-30);
        Place(_half, OriginX-32, OriginY-Radius/2-30);
        Place(new TextBlock { Text = "▲", FontSize = 25, Foreground = ink }, OriginX-12, OriginY-17);
        foreach (var (height,label) in new[] { (0f,"0"), (160f,"500"), (620f,"2K"), (1600f,"5K+"), (float.NaN,"UNK") })
        {
            uint rgb = Terrain.Color(height);
            _legend.Children.Add(new Rectangle { Width = 30, Height = 20,
                Fill = new SolidColorBrush(Windows.UI.Color.FromArgb(255,(byte)(rgb>>16),(byte)(rgb>>8),(byte)rgb)),
                Stroke = new SolidColorBrush(Colors.Gray) });
            _legend.Children.Add(new TextBlock { Text = label, FontSize = 19, Foreground = new SolidColorBrush(Colors.White) });
        }
        Place(_legend,174,649);
        Place(_footer,20,685);
        _animation.Tick += (_, _) => Animate();
    }

    private void StartScope(RadarMode mode, int range)
    {
        if (_mode == mode && _range == range) return;
        StopScope();
        _sweep.Reset(Environment.TickCount64);
        _mode = mode;
        _range = range;
        _outer.Text = range.ToString();
        _half.Text = (range/2.0).ToString("0.#");
        bool terrain = mode == RadarMode.Terrain;
        _legend.Visibility = terrain ? Visibility.Visible : Visibility.Collapsed;
        if (terrain) UpdateTerrainGain();
        else
        {
            _echoImage.Opacity = 1;
            _footer.Text = "MSFS   /   GAIN N/A   /   TILT N/A";
        }
        _scope.Visibility = Visibility.Visible;
        Animate();
        _animation.Start();
    }

    private void UpdateTerrainGain()
    {
        double opacity = _controls.TerrainVisualGain / 100.0;
        _echoImage.Opacity = opacity;
        // Match legend swatches to the echoes; keep labels and radar chrome readable.
        foreach (var child in _legend.Children)
            if (child is Rectangle swatch) swatch.Opacity = opacity;
        _footer.Text = $"DEM FT / REL N/A / MAPZEN · AWS / NOT TAWS / VIS GAIN {_controls.TerrainVisualGain}%";
    }

    private void StopScope()
    {
        if (_mode == RadarMode.Menu) return;
        _animation.Stop();
        _mode = RadarMode.Menu;
        _scope.Visibility = Visibility.Collapsed;
        ClearTerrain();
    }

    private void Animate()
    {
        if (_hidden || !IsLoaded || _mode == RadarMode.Menu) return;
        _sweep.Advance(Environment.TickCount64);
        var (x,y) = RadarSweep.Project(_sweep.Angle,Radius);
        _beam.X2 = OriginX+x;
        _beam.Y2 = OriginY-y;
        using var buffer = _bitmap.PixelBuffer.AsStream();
        if (_sweep.Flush(buffer)) _bitmap.Invalidate();
    }
}
