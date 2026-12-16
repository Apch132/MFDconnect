using MFDConnect.UI.Themes;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;

namespace MFDConnect.UI.Controls.Status;

/// <summary>
/// Severity indicator (glyph + label). Presentation only — text accompanies color.
/// </summary>
public sealed partial class SeverityIndicatorView : UserControl
{
    public static readonly DependencyProperty SeverityProperty =
        DependencyProperty.Register(
            nameof(Severity),
            typeof(SeverityLevel),
            typeof(SeverityIndicatorView),
            new PropertyMetadata(SeverityLevel.None, OnPresentationChanged));

    public static readonly DependencyProperty TextProperty =
        DependencyProperty.Register(
            nameof(Text),
            typeof(string),
            typeof(SeverityIndicatorView),
            new PropertyMetadata(string.Empty, OnPresentationChanged));

    public SeverityIndicatorView()
    {
        InitializeComponent();
        Loaded += (_, _) => RefreshPresentation();
    }

    public SeverityLevel Severity
    {
        get => (SeverityLevel)GetValue(SeverityProperty);
        set => SetValue(SeverityProperty, value);
    }

    public string Text
    {
        get => (string)GetValue(TextProperty);
        set => SetValue(TextProperty, value);
    }

    private static void OnPresentationChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is SeverityIndicatorView view)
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

        var status = StatusSemantics.ToStatusLevel(Severity);
        LabelText.Text = string.IsNullOrWhiteSpace(Text)
            ? StatusSemantics.ToDisplayLabel(Severity)
            : Text;
        GlyphText.Text = StatusSemantics.ToGlyph(status);

        var brush = ThemeBrushResolver.TryGetBrush(this, StatusSemantics.ToBrushKey(status))
            ?? LabelText.Foreground;
        LabelText.Foreground = brush;
        GlyphText.Foreground = brush;
        if (RootBorder is not null && brush is SolidColorBrush solid)
        {
            RootBorder.BorderBrush = solid;
        }
    }
}
