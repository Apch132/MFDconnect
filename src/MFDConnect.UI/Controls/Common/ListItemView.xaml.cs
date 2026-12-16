using MFDConnect.UI.Themes;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;

namespace MFDConnect.UI.Controls.Common;

/// <summary>
/// Stable-height list / menu row. Presentation only — selection never color-only.
/// </summary>
public sealed partial class ListItemView : UserControl
{
    public static readonly DependencyProperty PrimaryTextProperty =
        DependencyProperty.Register(nameof(PrimaryText), typeof(string), typeof(ListItemView),
            new PropertyMetadata(string.Empty, OnPresentationChanged));

    public static readonly DependencyProperty SecondaryTextProperty =
        DependencyProperty.Register(nameof(SecondaryText), typeof(string), typeof(ListItemView),
            new PropertyMetadata(string.Empty, OnPresentationChanged));

    public static readonly DependencyProperty StateTextProperty =
        DependencyProperty.Register(nameof(StateText), typeof(string), typeof(ListItemView),
            new PropertyMetadata(string.Empty, OnPresentationChanged));

    public static readonly DependencyProperty IsSelectedProperty =
        DependencyProperty.Register(nameof(IsSelected), typeof(bool), typeof(ListItemView),
            new PropertyMetadata(false, OnPresentationChanged));

    public static readonly DependencyProperty IsItemEnabledProperty =
        DependencyProperty.Register(nameof(IsItemEnabled), typeof(bool), typeof(ListItemView),
            new PropertyMetadata(true, OnPresentationChanged));

    public static readonly DependencyProperty IsAvailableProperty =
        DependencyProperty.Register(nameof(IsAvailable), typeof(bool), typeof(ListItemView),
            new PropertyMetadata(true, OnPresentationChanged));

    public static readonly DependencyProperty ShowChevronProperty =
        DependencyProperty.Register(nameof(ShowChevron), typeof(bool), typeof(ListItemView),
            new PropertyMetadata(false, OnPresentationChanged));

    public ListItemView()
    {
        InitializeComponent();
        Loaded += (_, _) => RefreshPresentation();
    }

    public string PrimaryText
    {
        get => (string)GetValue(PrimaryTextProperty);
        set => SetValue(PrimaryTextProperty, value);
    }

    public string SecondaryText
    {
        get => (string)GetValue(SecondaryTextProperty);
        set => SetValue(SecondaryTextProperty, value);
    }

    public string StateText
    {
        get => (string)GetValue(StateTextProperty);
        set => SetValue(StateTextProperty, value);
    }

    public bool IsSelected
    {
        get => (bool)GetValue(IsSelectedProperty);
        set => SetValue(IsSelectedProperty, value);
    }

    /// <summary>Row enabled flag (avoids clashing with <see cref="Control.IsEnabled"/>).</summary>
    public bool IsItemEnabled
    {
        get => (bool)GetValue(IsItemEnabledProperty);
        set => SetValue(IsItemEnabledProperty, value);
    }

    public bool IsAvailable
    {
        get => (bool)GetValue(IsAvailableProperty);
        set => SetValue(IsAvailableProperty, value);
    }

    public bool ShowChevron
    {
        get => (bool)GetValue(ShowChevronProperty);
        set => SetValue(ShowChevronProperty, value);
    }

    private static void OnPresentationChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is ListItemView view)
        {
            view.RefreshPresentation();
        }
    }

    private void RefreshPresentation()
    {
        if (PrimaryTextBlock is null || SecondaryTextBlock is null || StateTextBlock is null || SelectionGlyphText is null)
        {
            return;
        }

        PrimaryTextBlock.Text = PrimaryText ?? string.Empty;
        SecondaryTextBlock.Text = SecondaryText ?? string.Empty;
        SecondaryTextBlock.Visibility = string.IsNullOrWhiteSpace(SecondaryText)
            ? Visibility.Collapsed
            : Visibility.Visible;

        var state = StateText ?? string.Empty;
        if (ShowChevron && string.IsNullOrWhiteSpace(state))
        {
            state = "›";
        }

        StateTextBlock.Text = state;
        StateTextBlock.Visibility = string.IsNullOrWhiteSpace(state) ? Visibility.Collapsed : Visibility.Visible;

        SelectionGlyphText.Text = ListSemantics.ToSelectionGlyph(IsSelected);

        var brush = ThemeBrushResolver.TryGetBrush(
            this,
            ListSemantics.ToBrushKey(IsAvailable, IsSelected, IsItemEnabled));
        if (brush is not null)
        {
            PrimaryTextBlock.Foreground = brush;
            SelectionGlyphText.Foreground = brush;
            if (RootBorder is not null && brush is SolidColorBrush solid)
            {
                RootBorder.BorderBrush = solid;
            }
        }
    }
}
