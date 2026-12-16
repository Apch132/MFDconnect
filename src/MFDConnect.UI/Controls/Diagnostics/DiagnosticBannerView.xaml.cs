using MFDConnect.UI.Controls.Status;
using MFDConnect.UI.Themes;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;

namespace MFDConnect.UI.Controls.Diagnostics;

/// <summary>
/// Full-width diagnostic banner (level + text + glyph). Presentation only — never color-only.
/// </summary>
public sealed partial class DiagnosticBannerView : UserControl
{
    public static readonly DependencyProperty TextProperty =
        DependencyProperty.Register(nameof(Text), typeof(string), typeof(DiagnosticBannerView),
            new PropertyMetadata(string.Empty, OnPresentationChanged));

    public static readonly DependencyProperty LevelProperty =
        DependencyProperty.Register(nameof(Level), typeof(StatusLevel), typeof(DiagnosticBannerView),
            new PropertyMetadata(StatusLevel.Information, OnPresentationChanged));

    public static readonly DependencyProperty IsOpenProperty =
        DependencyProperty.Register(nameof(IsOpen), typeof(bool), typeof(DiagnosticBannerView),
            new PropertyMetadata(true, OnPresentationChanged));

    public static readonly DependencyProperty ShowGlyphProperty =
        DependencyProperty.Register(nameof(ShowGlyph), typeof(bool), typeof(DiagnosticBannerView),
            new PropertyMetadata(true, OnPresentationChanged));

    public DiagnosticBannerView()
    {
        InitializeComponent();
        Loaded += (_, _) => RefreshPresentation();
    }

    public string Text
    {
        get => (string)GetValue(TextProperty);
        set => SetValue(TextProperty, value);
    }

    public StatusLevel Level
    {
        get => (StatusLevel)GetValue(LevelProperty);
        set => SetValue(LevelProperty, value);
    }

    public bool IsOpen
    {
        get => (bool)GetValue(IsOpenProperty);
        set => SetValue(IsOpenProperty, value);
    }

    public bool ShowGlyph
    {
        get => (bool)GetValue(ShowGlyphProperty);
        set => SetValue(ShowGlyphProperty, value);
    }

    private static void OnPresentationChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is DiagnosticBannerView view)
        {
            view.RefreshPresentation();
        }
    }

    private void RefreshPresentation()
    {
        if (BannerText is null || GlyphText is null)
        {
            return;
        }

        Visibility = IsOpen ? Visibility.Visible : Visibility.Collapsed;
        BannerText.Text = DiagnosticSemantics.ResolveBannerText(Text, Level);
        GlyphText.Text = DiagnosticSemantics.ToGlyph(Level);
        GlyphText.Visibility = ShowGlyph ? Visibility.Visible : Visibility.Collapsed;

        var brush = ThemeBrushResolver.TryGetBrush(this, DiagnosticSemantics.ToBrushKey(Level));
        if (brush is not null)
        {
            BannerText.Foreground = brush;
            GlyphText.Foreground = brush;
            if (RootBorder is not null && brush is SolidColorBrush solid)
            {
                RootBorder.BorderBrush = solid;
            }
        }
    }
}
