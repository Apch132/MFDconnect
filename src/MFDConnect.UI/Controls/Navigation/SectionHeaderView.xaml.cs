using MFDConnect.UI.Themes;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace MFDConnect.UI.Controls.Navigation;

/// <summary>
/// Standalone section header chrome (title / subtitle / trailing). Presentation only.
/// Distinct from <c>SectionContainerView</c> which hosts a body.
/// </summary>
public sealed partial class SectionHeaderView : UserControl
{
    public static readonly DependencyProperty TitleProperty =
        DependencyProperty.Register(nameof(Title), typeof(string), typeof(SectionHeaderView),
            new PropertyMetadata(string.Empty, OnPresentationChanged));

    public static readonly DependencyProperty SubtitleProperty =
        DependencyProperty.Register(nameof(Subtitle), typeof(string), typeof(SectionHeaderView),
            new PropertyMetadata(string.Empty, OnPresentationChanged));

    public static readonly DependencyProperty TrailingTextProperty =
        DependencyProperty.Register(nameof(TrailingText), typeof(string), typeof(SectionHeaderView),
            new PropertyMetadata(string.Empty, OnPresentationChanged));

    public static readonly DependencyProperty IsAvailableProperty =
        DependencyProperty.Register(nameof(IsAvailable), typeof(bool), typeof(SectionHeaderView),
            new PropertyMetadata(true, OnPresentationChanged));

    public SectionHeaderView()
    {
        InitializeComponent();
        Loaded += (_, _) => RefreshPresentation();
    }

    public string Title
    {
        get => (string)GetValue(TitleProperty);
        set => SetValue(TitleProperty, value);
    }

    public string Subtitle
    {
        get => (string)GetValue(SubtitleProperty);
        set => SetValue(SubtitleProperty, value);
    }

    public string TrailingText
    {
        get => (string)GetValue(TrailingTextProperty);
        set => SetValue(TrailingTextProperty, value);
    }

    public bool IsAvailable
    {
        get => (bool)GetValue(IsAvailableProperty);
        set => SetValue(IsAvailableProperty, value);
    }

    private static void OnPresentationChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is SectionHeaderView view)
        {
            view.RefreshPresentation();
        }
    }

    private void RefreshPresentation()
    {
        if (TitleText is null || SubtitleText is null || TrailingTextBlock is null)
        {
            return;
        }

        TitleText.Text = NavigationSemantics.ResolveTitle(Title, IsAvailable);
        SubtitleText.Text = IsAvailable ? (Subtitle ?? string.Empty) : string.Empty;
        SubtitleText.Visibility = string.IsNullOrWhiteSpace(SubtitleText.Text) ? Visibility.Collapsed : Visibility.Visible;

        TrailingTextBlock.Text = IsAvailable ? (TrailingText ?? string.Empty) : string.Empty;
        TrailingTextBlock.Visibility = string.IsNullOrWhiteSpace(TrailingTextBlock.Text)
            ? Visibility.Collapsed
            : Visibility.Visible;

        var brush = ThemeBrushResolver.TryGetBrush(this, NavigationSemantics.ToBrushKey(IsAvailable, isSelected: false));
        if (brush is not null)
        {
            TitleText.Foreground = brush;
            TrailingTextBlock.Foreground = brush;
        }
    }
}
