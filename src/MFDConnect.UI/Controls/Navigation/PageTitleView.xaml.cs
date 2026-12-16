using MFDConnect.UI.Themes;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;

namespace MFDConnect.UI.Controls.Navigation;

/// <summary>
/// Page identity + mode cue chrome. Presentation only (not module 009 routing).
/// </summary>
public sealed partial class PageTitleView : UserControl
{
    public static readonly DependencyProperty TitleProperty =
        DependencyProperty.Register(nameof(Title), typeof(string), typeof(PageTitleView),
            new PropertyMetadata(string.Empty, OnPresentationChanged));

    public static readonly DependencyProperty SubtitleProperty =
        DependencyProperty.Register(nameof(Subtitle), typeof(string), typeof(PageTitleView),
            new PropertyMetadata(string.Empty, OnPresentationChanged));

    public static readonly DependencyProperty ModeCueProperty =
        DependencyProperty.Register(nameof(ModeCue), typeof(string), typeof(PageTitleView),
            new PropertyMetadata(string.Empty, OnPresentationChanged));

    public static readonly DependencyProperty IsAvailableProperty =
        DependencyProperty.Register(nameof(IsAvailable), typeof(bool), typeof(PageTitleView),
            new PropertyMetadata(true, OnPresentationChanged));

    public PageTitleView()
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

    public string ModeCue
    {
        get => (string)GetValue(ModeCueProperty);
        set => SetValue(ModeCueProperty, value);
    }

    public bool IsAvailable
    {
        get => (bool)GetValue(IsAvailableProperty);
        set => SetValue(IsAvailableProperty, value);
    }

    private static void OnPresentationChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is PageTitleView view)
        {
            view.RefreshPresentation();
        }
    }

    private void RefreshPresentation()
    {
        if (TitleText is null || SubtitleText is null || ModeCueText is null || ModeCueHost is null)
        {
            return;
        }

        TitleText.Text = NavigationSemantics.ResolveTitle(Title, IsAvailable);
        SubtitleText.Text = IsAvailable ? (Subtitle ?? string.Empty) : string.Empty;
        SubtitleText.Visibility = string.IsNullOrWhiteSpace(SubtitleText.Text) ? Visibility.Collapsed : Visibility.Visible;

        var mode = NavigationSemantics.ResolveModeCue(ModeCue, IsAvailable);
        ModeCueText.Text = mode;
        ModeCueHost.Visibility = string.IsNullOrWhiteSpace(mode) ? Visibility.Collapsed : Visibility.Visible;

        var brush = ThemeBrushResolver.TryGetBrush(this, NavigationSemantics.ToBrushKey(IsAvailable, isSelected: true));
        if (brush is not null)
        {
            TitleText.Foreground = brush;
            if (brush is SolidColorBrush solid && ModeCueHost is not null)
            {
                ModeCueHost.BorderBrush = solid;
                ModeCueText.Foreground = solid;
            }
        }
    }
}
