using MFDConnect.UI.Themes;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;

namespace MFDConnect.UI.Controls.Overlays;

/// <summary>
/// Compact busy cue (glyph + label). Presentation only — never color-only.
/// </summary>
public sealed partial class BusyIndicatorView : UserControl
{
    public static readonly DependencyProperty IsBusyProperty =
        DependencyProperty.Register(nameof(IsBusy), typeof(bool), typeof(BusyIndicatorView),
            new PropertyMetadata(false, OnPresentationChanged));

    public static readonly DependencyProperty LabelProperty =
        DependencyProperty.Register(nameof(Label), typeof(string), typeof(BusyIndicatorView),
            new PropertyMetadata(string.Empty, OnPresentationChanged));

    public static readonly DependencyProperty IsAvailableProperty =
        DependencyProperty.Register(nameof(IsAvailable), typeof(bool), typeof(BusyIndicatorView),
            new PropertyMetadata(true, OnPresentationChanged));

    public BusyIndicatorView()
    {
        InitializeComponent();
        Loaded += (_, _) => RefreshPresentation();
    }

    public bool IsBusy
    {
        get => (bool)GetValue(IsBusyProperty);
        set => SetValue(IsBusyProperty, value);
    }

    public string Label
    {
        get => (string)GetValue(LabelProperty);
        set => SetValue(LabelProperty, value);
    }

    public bool IsAvailable
    {
        get => (bool)GetValue(IsAvailableProperty);
        set => SetValue(IsAvailableProperty, value);
    }

    private static void OnPresentationChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is BusyIndicatorView view)
        {
            view.RefreshPresentation();
        }
    }

    private void RefreshPresentation()
    {
        if (LabelText is null || GlyphText is null)
        {
            return;
        }

        var show = IsBusy && IsAvailable;
        Visibility = show ? Visibility.Visible : Visibility.Collapsed;
        LabelText.Text = OverlaySemantics.ResolveBusyLabel(Label, IsBusy);
        GlyphText.Text = OverlaySemantics.BusyGlyph;

        var brush = ThemeBrushResolver.TryGetBrush(this, OverlaySemantics.ToBusyBrushKey(IsBusy, IsAvailable));
        if (brush is not null)
        {
            LabelText.Foreground = brush;
            GlyphText.Foreground = brush;
            if (RootBorder is not null && brush is SolidColorBrush solid)
            {
                RootBorder.BorderBrush = solid;
            }
        }
    }
}
