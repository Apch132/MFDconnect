using MFDConnect.UI.Controls.Status;
using MFDConnect.UI.Themes;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;

namespace MFDConnect.UI.Controls.Diagnostics;

/// <summary>
/// Diagnostic card (title / detail / level). Presentation only — binds injected strings/enums, never Core types.
/// </summary>
public sealed partial class DiagnosticCardView : UserControl
{
    public static readonly DependencyProperty TitleProperty =
        DependencyProperty.Register(nameof(Title), typeof(string), typeof(DiagnosticCardView),
            new PropertyMetadata(string.Empty, OnPresentationChanged));

    public static readonly DependencyProperty DetailProperty =
        DependencyProperty.Register(nameof(Detail), typeof(string), typeof(DiagnosticCardView),
            new PropertyMetadata(string.Empty, OnPresentationChanged));

    public static readonly DependencyProperty LevelProperty =
        DependencyProperty.Register(nameof(Level), typeof(StatusLevel), typeof(DiagnosticCardView),
            new PropertyMetadata(StatusLevel.Normal, OnPresentationChanged));

    public static readonly DependencyProperty IsAvailableProperty =
        DependencyProperty.Register(nameof(IsAvailable), typeof(bool), typeof(DiagnosticCardView),
            new PropertyMetadata(true, OnPresentationChanged));

    public static readonly DependencyProperty ShowGlyphProperty =
        DependencyProperty.Register(nameof(ShowGlyph), typeof(bool), typeof(DiagnosticCardView),
            new PropertyMetadata(true, OnPresentationChanged));

    public DiagnosticCardView()
    {
        InitializeComponent();
        Loaded += (_, _) => RefreshPresentation();
    }

    public string Title
    {
        get => (string)GetValue(TitleProperty);
        set => SetValue(TitleProperty, value);
    }

    public string Detail
    {
        get => (string)GetValue(DetailProperty);
        set => SetValue(DetailProperty, value);
    }

    public StatusLevel Level
    {
        get => (StatusLevel)GetValue(LevelProperty);
        set => SetValue(LevelProperty, value);
    }

    public bool IsAvailable
    {
        get => (bool)GetValue(IsAvailableProperty);
        set => SetValue(IsAvailableProperty, value);
    }

    public bool ShowGlyph
    {
        get => (bool)GetValue(ShowGlyphProperty);
        set => SetValue(ShowGlyphProperty, value);
    }

    private static void OnPresentationChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is DiagnosticCardView view)
        {
            view.RefreshPresentation();
        }
    }

    private void RefreshPresentation()
    {
        if (TitleText is null || DetailText is null || LevelText is null || GlyphText is null)
        {
            return;
        }

        TitleText.Text = DiagnosticSemantics.ResolveCardTitle(Title, IsAvailable);
        DetailText.Text = IsAvailable ? (Detail ?? string.Empty) : string.Empty;
        DetailText.Visibility = string.IsNullOrWhiteSpace(DetailText.Text) ? Visibility.Collapsed : Visibility.Visible;
        LevelText.Text = IsAvailable ? StatusSemantics.ToDisplayLabel(Level) : DiagnosticSemantics.UnavailableText;
        GlyphText.Text = DiagnosticSemantics.ToGlyph(IsAvailable ? Level : StatusLevel.Unavailable);
        GlyphText.Visibility = ShowGlyph ? Visibility.Visible : Visibility.Collapsed;

        var brushKey = IsAvailable
            ? DiagnosticSemantics.ToBrushKey(Level)
            : ThemeTokenKeys.DisabledBrush;
        var brush = ThemeBrushResolver.TryGetBrush(this, brushKey);
        if (brush is not null)
        {
            TitleText.Foreground = brush;
            GlyphText.Foreground = brush;
            LevelText.Foreground = brush;
            if (RootBorder is not null && brush is SolidColorBrush solid)
            {
                RootBorder.BorderBrush = solid;
            }
        }
    }
}
