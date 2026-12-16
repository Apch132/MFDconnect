using MFDConnect.UI.Controls.Values;
using MFDConnect.UI.Themes;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace MFDConnect.UI.Controls.Indicators;

/// <summary>
/// Vertical normalized progress bar. Presentation only — min/max/value injected.
/// </summary>
public sealed partial class ProgressBarVerticalView : UserControl
{
    public static readonly DependencyProperty ValueProperty =
        DependencyProperty.Register(
            nameof(Value),
            typeof(double),
            typeof(ProgressBarVerticalView),
            new PropertyMetadata(0d, OnPresentationChanged));

    public static readonly DependencyProperty MinimumProperty =
        DependencyProperty.Register(
            nameof(Minimum),
            typeof(double),
            typeof(ProgressBarVerticalView),
            new PropertyMetadata(0d, OnPresentationChanged));

    public static readonly DependencyProperty MaximumProperty =
        DependencyProperty.Register(
            nameof(Maximum),
            typeof(double),
            typeof(ProgressBarVerticalView),
            new PropertyMetadata(1d, OnPresentationChanged));

    public static readonly DependencyProperty IsAvailableProperty =
        DependencyProperty.Register(
            nameof(IsAvailable),
            typeof(bool),
            typeof(ProgressBarVerticalView),
            new PropertyMetadata(true, OnPresentationChanged));

    public ProgressBarVerticalView()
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

    public bool IsAvailable
    {
        get => (bool)GetValue(IsAvailableProperty);
        set => SetValue(IsAvailableProperty, value);
    }

    private static void OnPresentationChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is ProgressBarVerticalView view)
        {
            view.RefreshPresentation();
        }
    }

    private void OnTrackSizeChanged(object sender, SizeChangedEventArgs e) => RefreshPresentation();

    private void RefreshPresentation()
    {
        if (Fill is null || Track is null)
        {
            return;
        }

        var ratio = IsAvailable
            ? ValuePresentation.Normalize(Value, Minimum, Maximum)
            : 0d;
        Fill.Height = Math.Max(0, Track.ActualHeight * ratio);

        var brushKey = IsAvailable ? ThemeTokenKeys.PhosphorBrush : ThemeTokenKeys.DisabledBrush;
        var brush = ThemeBrushResolver.TryGetBrush(this, brushKey);
        if (brush is not null)
        {
            Fill.Background = brush;
        }
    }
}
