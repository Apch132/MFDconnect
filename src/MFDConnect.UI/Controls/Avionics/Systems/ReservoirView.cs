using MFDConnect.Shared.Contracts;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Imaging;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Runtime.InteropServices.WindowsRuntime;

namespace MFDConnect.UI.Controls.Avionics.Systems;

// Native CIV-only presenter. One in-flight frame per visible instrument, no queue
// of telemetry events or backlogged frames. Only presentation touches WinUI.
internal sealed class ReservoirView
{
    private readonly Canvas _canvas;
    private readonly IAircraftStateService _aircraft;
    private readonly WriteableBitmap _surface = new(768, 768);
    private readonly Image _view;
    private readonly List<TextBlock> _labels = [];
    private readonly Dictionary<int, SolidColorBrush> _brushes = [];
    private readonly FontFamily _font = new("Arial");
    private FluidPanel? _panel;
    private readonly List<FluidCaption> _previous = [];
    private int _epoch;
    private bool _working;

    internal ReservoirView(Canvas canvas, IAircraftStateService aircraft)
    {
        _canvas = canvas;
        _aircraft = aircraft;
        _view = new Image { Source = _surface, Width = 768, Height = 768, Visibility = Visibility.Collapsed };
        canvas.Children.Add(_view);
        canvas.Unloaded += (_, _) => Hide();
    }

    internal void Hide()
    {
        if (_panel == null) return;
        ++_epoch;
        _panel = null;
        _previous.Clear();
        _view.Visibility = Visibility.Collapsed;
        foreach (var label in _labels) label.Visibility = Visibility.Collapsed;
    }

    internal async void Paint(InstrumentSurface.Frame frame)
    {
        if (_working) return;
        var panel = _panel ??= new FluidPanel(frame.Code == "HYD");
        int epoch = _epoch;
        var page = new FluidPage(frame.Section, frame.Link, frame.Status, frame.Rows.ToArray(),
            FluidSample.Read(_aircraft.Current, DateTimeOffset.UtcNow),
            (double)Stopwatch.GetTimestamp() / Stopwatch.Frequency);
        _working = true;
        try
        {
            await Task.Run(() => panel.Render(page));
            if (epoch != _epoch) return;
            Present(panel);
        }
        finally
        {
            _working = false;
        }
    }

    private void Present(FluidPanel panel)
    {
        using (var buffer = _surface.PixelBuffer.AsStream())
            buffer.Write(MemoryMarshal.AsBytes(panel.Pixels.AsSpan()));
        _surface.Invalidate();
        _view.Visibility = Visibility.Visible;
        int i = 0;
        foreach (var item in panel.Labels)
        {
            if (i == _labels.Count)
            {
                var block = new TextBlock
                {
                    FontFamily = _font, FontWeight = Microsoft.UI.Text.FontWeights.Bold,
                    TextTrimming = TextTrimming.CharacterEllipsis, TextWrapping = TextWrapping.NoWrap
                };
                _labels.Add(block);
                _canvas.Children.Add(block);
            }
            if (i < _previous.Count && _previous[i] == item)
            {
                i++;
                continue;
            }
            if (_previous.Count == i) _previous.Add(item);
            else _previous[i] = item;
            var label = _labels[i++];
            label.Visibility = Visibility.Visible;
            Canvas.SetLeft(label, item.X - (item.Align + 1) * item.Width * .5);
            Canvas.SetTop(label, item.Y - item.Size * .615);
            label.Width = item.Width;
            label.TextAlignment = item.Align switch { -1 => TextAlignment.Left, 1 => TextAlignment.Right, _ => TextAlignment.Center };
            label.FontSize = item.Size;
            if (!_brushes.TryGetValue(item.Color, out var brush))
            {
                brush = new SolidColorBrush(Windows.UI.Color.FromArgb(255,
                    (byte)(item.Color >> 16), (byte)(item.Color >> 8), (byte)item.Color));
                _brushes[item.Color] = brush;
            }
            label.Foreground = brush;
            if (label.Text != item.Text) label.Text = item.Text;
        }
        if (_previous.Count > i)
        {
            _previous.RemoveRange(i, _previous.Count - i);
            while (i < _labels.Count) _labels[i++].Visibility = Visibility.Collapsed;
        }
    }
}
