using MFDConnect.UI.Themes;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Shapes;

namespace MFDConnect.UI.Controls.Avionics;

/// <summary>Linear tick graduation. Presentation only.</summary>
public sealed partial class AvionicsTickMarkView : UserControl
{
    public static readonly DependencyProperty TickCountProperty =
        DependencyProperty.Register(
            nameof(TickCount),
            typeof(int),
            typeof(AvionicsTickMarkView),
            new PropertyMetadata(5, OnChanged));

    public static readonly DependencyProperty ProgressProperty =
        DependencyProperty.Register(
            nameof(Progress),
            typeof(double),
            typeof(AvionicsTickMarkView),
            new PropertyMetadata(double.NaN, OnChanged));

    public AvionicsTickMarkView()
    {
        InitializeComponent();
        Loaded += (_, _) => Refresh();
    }

    public int TickCount
    {
        get => (int)GetValue(TickCountProperty);
        set => SetValue(TickCountProperty, value);
    }

    public double Progress
    {
        get => (double)GetValue(ProgressProperty);
        set => SetValue(ProgressProperty, value);
    }

    private static void OnChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is AvionicsTickMarkView view)
        {
            view.Refresh();
        }
    }

    private void OnSizeChanged(object sender, SizeChangedEventArgs e) => Refresh();

    private void Refresh()
    {
        if (TickCanvas is null || TickCanvas.ActualWidth <= 0)
        {
            return;
        }

        TickCanvas.Children.Clear();
        var count = Math.Max(2, TickCount);
        var brush = ThemeBrushResolver.TryGetBrush(this, AvionicsTokenKeys.InkMutedBrush)
            ?? ThemeBrushResolver.TryGetBrush(this, ThemeTokenKeys.InkMutedBrush);
        var accent = ThemeBrushResolver.TryGetBrush(this, AvionicsTokenKeys.NormalBrush);

        for (var i = 0; i < count; i++)
        {
            var t = i / (double)(count - 1);
            var x = t * TickCanvas.ActualWidth;
            var major = i == 0 || i == count - 1 || i == count / 2;
            var line = new Line
            {
                X1 = x,
                X2 = x,
                Y1 = major ? 0 : 2,
                Y2 = TickCanvas.ActualHeight,
                Stroke = brush,
                StrokeThickness = 1,
            };
            TickCanvas.Children.Add(line);
        }

        if (!double.IsNaN(Progress) && accent is not null)
        {
            var px = Math.Clamp(Progress, 0d, 1d) * TickCanvas.ActualWidth;
            TickCanvas.Children.Add(new Line
            {
                X1 = px,
                X2 = px,
                Y1 = 0,
                Y2 = TickCanvas.ActualHeight,
                Stroke = accent,
                StrokeThickness = 2,
            });
        }
    }
}
