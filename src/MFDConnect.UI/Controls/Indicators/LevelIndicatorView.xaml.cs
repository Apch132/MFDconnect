using MFDConnect.UI.Controls.Values;
using MFDConnect.UI.Themes;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Shapes;

namespace MFDConnect.UI.Controls.Indicators;

/// <summary>
/// Discrete segmented level indicator. Presentation only.
/// </summary>
public sealed partial class LevelIndicatorView : UserControl
{
    public static readonly DependencyProperty ValueProperty =
        DependencyProperty.Register(
            nameof(Value),
            typeof(double),
            typeof(LevelIndicatorView),
            new PropertyMetadata(0d, OnPresentationChanged));

    public static readonly DependencyProperty MinimumProperty =
        DependencyProperty.Register(
            nameof(Minimum),
            typeof(double),
            typeof(LevelIndicatorView),
            new PropertyMetadata(0d, OnPresentationChanged));

    public static readonly DependencyProperty MaximumProperty =
        DependencyProperty.Register(
            nameof(Maximum),
            typeof(double),
            typeof(LevelIndicatorView),
            new PropertyMetadata(1d, OnPresentationChanged));

    public static readonly DependencyProperty SegmentCountProperty =
        DependencyProperty.Register(
            nameof(SegmentCount),
            typeof(int),
            typeof(LevelIndicatorView),
            new PropertyMetadata(5, OnPresentationChanged));

    public static readonly DependencyProperty IsAvailableProperty =
        DependencyProperty.Register(
            nameof(IsAvailable),
            typeof(bool),
            typeof(LevelIndicatorView),
            new PropertyMetadata(true, OnPresentationChanged));

    public LevelIndicatorView()
    {
        InitializeComponent();
        Loaded += (_, _) => RefreshPresentation();
    }

    public double Value
    {
        get => (double)GetValue(ValueProperty);
        set => SetValue(ValueProperty, value);
    }

    public double Minimum
    {
        get => (double)GetValue(MinimumProperty);
        set => SetValue(MinimumProperty, value);
    }

    public double Maximum
    {
        get => (double)GetValue(MaximumProperty);
        set => SetValue(MaximumProperty, value);
    }

    public int SegmentCount
    {
        get => (int)GetValue(SegmentCountProperty);
        set => SetValue(SegmentCountProperty, value);
    }

    public bool IsAvailable
    {
        get => (bool)GetValue(IsAvailableProperty);
        set => SetValue(IsAvailableProperty, value);
    }

    private static void OnPresentationChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is LevelIndicatorView view)
        {
            view.RefreshPresentation();
        }
    }

    private void RefreshPresentation()
    {
        if (SegmentsHost is null)
        {
            return;
        }

        var count = Math.Max(0, SegmentCount);
        EnsureSegmentCount(count);

        var active = IsAvailable
            ? ValuePresentation.ActiveSegmentCount(Value, Minimum, Maximum, count)
            : 0;
        var activeBrush = ThemeBrushResolver.GetBrush(this, ThemeTokenKeys.PhosphorBrush, ThemeTokenKeys.OkBrush);
        var idleBrush = ThemeBrushResolver.GetBrush(this, ThemeTokenKeys.DisabledBrush, ThemeTokenKeys.PhosphorDimBrush);

        for (var i = 0; i < SegmentsHost.Children.Count; i++)
        {
            if (SegmentsHost.Children[i] is Rectangle rect)
            {
                rect.Fill = i < active && IsAvailable ? activeBrush : idleBrush;
            }
        }
    }

    private void EnsureSegmentCount(int count)
    {
        while (SegmentsHost.Children.Count < count)
        {
            SegmentsHost.Children.Add(new Rectangle
            {
                Width = 10,
                Height = 14,
                RadiusX = 1,
                RadiusY = 1,
            });
        }

        while (SegmentsHost.Children.Count > count)
        {
            SegmentsHost.Children.RemoveAt(SegmentsHost.Children.Count - 1);
        }
    }
}
