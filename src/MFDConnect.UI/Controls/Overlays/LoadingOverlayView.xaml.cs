using MFDConnect.UI.Themes;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace MFDConnect.UI.Controls.Overlays;

/// <summary>
/// Full-surface loading overlay. Presentation only.
/// </summary>
public sealed partial class LoadingOverlayView : UserControl
{
    public static readonly DependencyProperty MessageProperty =
        DependencyProperty.Register(nameof(Message), typeof(string), typeof(LoadingOverlayView),
            new PropertyMetadata(string.Empty, OnPresentationChanged));

    public static readonly DependencyProperty IsOpenProperty =
        DependencyProperty.Register(nameof(IsOpen), typeof(bool), typeof(LoadingOverlayView),
            new PropertyMetadata(true, OnPresentationChanged));

    public static readonly DependencyProperty IsBusyProperty =
        DependencyProperty.Register(nameof(IsBusy), typeof(bool), typeof(LoadingOverlayView),
            new PropertyMetadata(true, OnPresentationChanged));

    public LoadingOverlayView()
    {
        InitializeComponent();
        Loaded += (_, _) => RefreshPresentation();
    }

    public string Message
    {
        get => (string)GetValue(MessageProperty);
        set => SetValue(MessageProperty, value);
    }

    public bool IsOpen
    {
        get => (bool)GetValue(IsOpenProperty);
        set => SetValue(IsOpenProperty, value);
    }

    public bool IsBusy
    {
        get => (bool)GetValue(IsBusyProperty);
        set => SetValue(IsBusyProperty, value);
    }

    private static void OnPresentationChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is LoadingOverlayView view)
        {
            view.RefreshPresentation();
        }
    }

    private void RefreshPresentation()
    {
        if (MessageText is null || GlyphText is null)
        {
            return;
        }

        Visibility = IsOpen ? Visibility.Visible : Visibility.Collapsed;
        MessageText.Text = OverlaySemantics.ResolveLoadingMessage(Message);
        GlyphText.Text = OverlaySemantics.LoadingGlyph;

        var brush = ThemeBrushResolver.TryGetBrush(this, OverlaySemantics.ToBusyBrushKey(IsBusy, isAvailable: true));
        if (brush is not null)
        {
            MessageText.Foreground = brush;
            GlyphText.Foreground = brush;
        }
    }
}
