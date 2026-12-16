using MFDConnect.UI.Themes;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;

namespace MFDConnect.UI.Controls.Diagnostics;

/// <summary>
/// Error state surface. Presentation only.
/// </summary>
public sealed partial class ErrorStateView : UserControl
{
    public static readonly DependencyProperty TitleProperty =
        DependencyProperty.Register(nameof(Title), typeof(string), typeof(ErrorStateView),
            new PropertyMetadata(string.Empty, OnPresentationChanged));

    public static readonly DependencyProperty MessageProperty =
        DependencyProperty.Register(nameof(Message), typeof(string), typeof(ErrorStateView),
            new PropertyMetadata(string.Empty, OnPresentationChanged));

    public static readonly DependencyProperty DetailProperty =
        DependencyProperty.Register(nameof(Detail), typeof(string), typeof(ErrorStateView),
            new PropertyMetadata(string.Empty, OnPresentationChanged));

    public static readonly DependencyProperty IsAvailableProperty =
        DependencyProperty.Register(nameof(IsAvailable), typeof(bool), typeof(ErrorStateView),
            new PropertyMetadata(true, OnPresentationChanged));

    public ErrorStateView()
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

    public string Detail
    {
        get => (string)GetValue(DetailProperty);
        set => SetValue(DetailProperty, value);
    }

    public bool IsAvailable
    {
        get => (bool)GetValue(IsAvailableProperty);
        set => SetValue(IsAvailableProperty, value);
    }

    private static void OnPresentationChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is ErrorStateView view)
        {
            view.RefreshPresentation();
        }
    }

    private void RefreshPresentation()
    {
        if (TitleText is null || MessageText is null || DetailText is null || GlyphText is null)
        {
            return;
        }

        TitleText.Text = IsAvailable
            ? DiagnosticSemantics.ResolveErrorTitle(Title)
            : DiagnosticSemantics.UnavailableText;
        MessageText.Text = IsAvailable
            ? DiagnosticSemantics.ResolveErrorMessage(Message)
            : string.Empty;
        DetailText.Text = IsAvailable ? (Detail ?? string.Empty) : string.Empty;
        DetailText.Visibility = string.IsNullOrWhiteSpace(DetailText.Text) ? Visibility.Collapsed : Visibility.Visible;
        GlyphText.Text = DiagnosticSemantics.ErrorGlyph;

        var brush = ThemeBrushResolver.TryGetBrush(this, DiagnosticSemantics.ToErrorBrushKey());
        if (brush is not null)
        {
            TitleText.Foreground = brush;
            GlyphText.Foreground = brush;
            if (RootBorder is not null && brush is SolidColorBrush solid)
            {
                RootBorder.BorderBrush = solid;
            }
        }
    }
}
