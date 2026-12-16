using MFDConnect.UI.Themes;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace MFDConnect.UI.Controls.Diagnostics;

/// <summary>
/// Empty list / no-data state. Presentation only.
/// </summary>
public sealed partial class EmptyStateView : UserControl
{
    public static readonly DependencyProperty TitleProperty =
        DependencyProperty.Register(nameof(Title), typeof(string), typeof(EmptyStateView),
            new PropertyMetadata(string.Empty, OnPresentationChanged));

    public static readonly DependencyProperty MessageProperty =
        DependencyProperty.Register(nameof(Message), typeof(string), typeof(EmptyStateView),
            new PropertyMetadata(string.Empty, OnPresentationChanged));

    public static readonly DependencyProperty GlyphProperty =
        DependencyProperty.Register(nameof(Glyph), typeof(string), typeof(EmptyStateView),
            new PropertyMetadata(string.Empty, OnPresentationChanged));

    public static readonly DependencyProperty IsAvailableProperty =
        DependencyProperty.Register(nameof(IsAvailable), typeof(bool), typeof(EmptyStateView),
            new PropertyMetadata(true, OnPresentationChanged));

    public EmptyStateView()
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

    public string Glyph
    {
        get => (string)GetValue(GlyphProperty);
        set => SetValue(GlyphProperty, value);
    }

    public bool IsAvailable
    {
        get => (bool)GetValue(IsAvailableProperty);
        set => SetValue(IsAvailableProperty, value);
    }

    private static void OnPresentationChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is EmptyStateView view)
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
            ? DiagnosticSemantics.ResolveEmptyTitle(Title)
            : DiagnosticSemantics.UnavailableText;
        MessageText.Text = IsAvailable
            ? DiagnosticSemantics.ResolveEmptyMessage(Message)
            : string.Empty;
        GlyphText.Text = string.IsNullOrWhiteSpace(Glyph)
            ? DiagnosticSemantics.EmptyGlyph
            : Glyph.Trim();

        var brush = ThemeBrushResolver.TryGetBrush(this, DiagnosticSemantics.ToEmptyBrushKey());
        if (brush is not null)
        {
            TitleText.Foreground = brush;
            MessageText.Foreground = brush;
            GlyphText.Foreground = brush;
        }
    }
}
