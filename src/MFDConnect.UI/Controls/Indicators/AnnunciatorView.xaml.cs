using MFDConnect.UI.Controls.Status;
using MFDConnect.UI.Themes;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;

namespace MFDConnect.UI.Controls.Indicators;

/// <summary>
/// Lit annunciator caption with severity. Presentation only — never color-only.
/// </summary>
public sealed partial class AnnunciatorView : UserControl
{
    public static readonly DependencyProperty TextProperty =
        DependencyProperty.Register(
            nameof(Text),
            typeof(string),
            typeof(AnnunciatorView),
            new PropertyMetadata(string.Empty, OnPresentationChanged));

    public static readonly DependencyProperty SeverityProperty =
        DependencyProperty.Register(
            nameof(Severity),
            typeof(SeverityLevel),
            typeof(AnnunciatorView),
            new PropertyMetadata(SeverityLevel.Caution, OnPresentationChanged));

    public static readonly DependencyProperty IsLitProperty =
        DependencyProperty.Register(
            nameof(IsLit),
            typeof(bool),
            typeof(AnnunciatorView),
            new PropertyMetadata(false, OnPresentationChanged));

    public static readonly DependencyProperty IsAvailableProperty =
        DependencyProperty.Register(
            nameof(IsAvailable),
            typeof(bool),
            typeof(AnnunciatorView),
            new PropertyMetadata(true, OnPresentationChanged));

    public AnnunciatorView()
    {
        InitializeComponent();
        Loaded += (_, _) => RefreshPresentation();
    }

    public string Text
    {
        get => (string)GetValue(TextProperty);
        set => SetValue(TextProperty, value);
    }

    public SeverityLevel Severity
    {
        get => (SeverityLevel)GetValue(SeverityProperty);
        set => SetValue(SeverityProperty, value);
    }

    public bool IsLit
    {
        get => (bool)GetValue(IsLitProperty);
        set => SetValue(IsLitProperty, value);
    }

    public bool IsAvailable
    {
        get => (bool)GetValue(IsAvailableProperty);
        set => SetValue(IsAvailableProperty, value);
    }

    private static void OnPresentationChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is AnnunciatorView view)
        {
            view.RefreshPresentation();
        }
    }

    private void RefreshPresentation()
    {
        if (CaptionText is null || GlyphText is null)
        {
            return;
        }

        CaptionText.Text = IsAvailable
            ? (string.IsNullOrWhiteSpace(Text) ? "ANNUNCIATOR" : Text)
            : "UNAVAILABLE";
        GlyphText.Text = FlagSemantics.ToAnnunciatorGlyph(Severity, IsLit && IsAvailable);

        var brushKey = FlagSemantics.ToAnnunciatorBrushKey(Severity, IsLit, IsAvailable);
        var brush = ThemeBrushResolver.TryGetBrush(this, brushKey) ?? CaptionText.Foreground;
        CaptionText.Foreground = brush;
        GlyphText.Foreground = brush;
        if (RootBorder is not null && brush is SolidColorBrush solid)
        {
            RootBorder.BorderBrush = solid;
        }
    }
}
