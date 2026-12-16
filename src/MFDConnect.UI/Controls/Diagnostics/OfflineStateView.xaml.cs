using MFDConnect.UI.Themes;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;

namespace MFDConnect.UI.Controls.Diagnostics;

/// <summary>
/// Offline / disconnected state surface. Presentation only.
/// </summary>
public sealed partial class OfflineStateView : UserControl
{
    public static readonly DependencyProperty TitleProperty =
        DependencyProperty.Register(nameof(Title), typeof(string), typeof(OfflineStateView),
            new PropertyMetadata(string.Empty, OnPresentationChanged));

    public static readonly DependencyProperty MessageProperty =
        DependencyProperty.Register(nameof(Message), typeof(string), typeof(OfflineStateView),
            new PropertyMetadata(string.Empty, OnPresentationChanged));

    public static readonly DependencyProperty IsAvailableProperty =
        DependencyProperty.Register(nameof(IsAvailable), typeof(bool), typeof(OfflineStateView),
            new PropertyMetadata(true, OnPresentationChanged));

    public OfflineStateView()
    {
        InitializeComponent();
        Loaded += (_, _) => RefreshPresentation();
    }

    public string Title
    {
        get => (string)GetValue(TitleProperty);
        set => SetValue(TitleProperty, value);
    }

    public string Message
    {
        get => (string)GetValue(MessageProperty);
        set => SetValue(MessageProperty, value);
    }

    public bool IsAvailable
    {
        get => (bool)GetValue(IsAvailableProperty);
        set => SetValue(IsAvailableProperty, value);
    }

    private static void OnPresentationChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is OfflineStateView view)
        {
            view.RefreshPresentation();
        }
    }

    private void RefreshPresentation()
    {
        if (TitleText is null || MessageText is null || GlyphText is null)
        {
            return;
        }

        TitleText.Text = IsAvailable
            ? DiagnosticSemantics.ResolveOfflineTitle(Title)
            : DiagnosticSemantics.UnavailableText;
        MessageText.Text = IsAvailable
            ? DiagnosticSemantics.ResolveOfflineMessage(Message)
            : string.Empty;
        GlyphText.Text = DiagnosticSemantics.OfflineGlyph;

        var brush = ThemeBrushResolver.TryGetBrush(this, DiagnosticSemantics.ToOfflineBrushKey());
        if (brush is not null)
        {
            TitleText.Foreground = brush;
            MessageText.Foreground = brush;
            GlyphText.Foreground = brush;
            if (RootBorder is not null && brush is SolidColorBrush solid)
            {
                RootBorder.BorderBrush = solid;
            }
        }
    }
}
