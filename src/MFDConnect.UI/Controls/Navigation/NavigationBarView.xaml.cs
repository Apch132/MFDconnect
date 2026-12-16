using System.Collections;
using MFDConnect.UI.Themes;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;

namespace MFDConnect.UI.Controls.Navigation;

/// <summary>
/// Horizontal navigation chrome strip (softkey / page cues). Presentation only — LEFT/RIGHT physical API.
/// </summary>
public sealed partial class NavigationBarView : UserControl
{
    public static readonly DependencyProperty TitleProperty =
        DependencyProperty.Register(nameof(Title), typeof(string), typeof(NavigationBarView),
            new PropertyMetadata(string.Empty, OnPresentationChanged));

    public static readonly DependencyProperty ItemsProperty =
        DependencyProperty.Register(nameof(Items), typeof(object), typeof(NavigationBarView),
            new PropertyMetadata(null, OnPresentationChanged));

    public static readonly DependencyProperty SelectedIndexProperty =
        DependencyProperty.Register(nameof(SelectedIndex), typeof(int), typeof(NavigationBarView),
            new PropertyMetadata(-1, OnPresentationChanged));

    public static readonly DependencyProperty ShowPositionProperty =
        DependencyProperty.Register(nameof(ShowPosition), typeof(bool), typeof(NavigationBarView),
            new PropertyMetadata(true, OnPresentationChanged));

    public static readonly DependencyProperty IsAvailableProperty =
        DependencyProperty.Register(nameof(IsAvailable), typeof(bool), typeof(NavigationBarView),
            new PropertyMetadata(true, OnPresentationChanged));

    public NavigationBarView()
    {
        InitializeComponent();
        Loaded += (_, _) => RefreshPresentation();
    }

    public string Title
    {
        get => (string)GetValue(TitleProperty);
        set => SetValue(TitleProperty, value);
    }

    /// <summary>IList of strings (labels).</summary>
    public object? Items
    {
        get => GetValue(ItemsProperty);
        set => SetValue(ItemsProperty, value);
    }

    public int SelectedIndex
    {
        get => (int)GetValue(SelectedIndexProperty);
        set => SetValue(SelectedIndexProperty, value);
    }

    public bool ShowPosition
    {
        get => (bool)GetValue(ShowPositionProperty);
        set => SetValue(ShowPositionProperty, value);
    }

    public bool IsAvailable
    {
        get => (bool)GetValue(IsAvailableProperty);
        set => SetValue(IsAvailableProperty, value);
    }

    public void MoveLeft() => Move(-1);

    public void MoveRight() => Move(+1);

    public string? GetSelectedItem()
    {
        var labels = ResolveLabels();
        var index = NavigationSemantics.ClampIndex(SelectedIndex, labels.Count);
        return index < 0 ? null : labels[index];
    }

    private void Move(int direction)
    {
        if (!IsAvailable)
        {
            return;
        }

        SelectedIndex = NavigationSemantics.MoveSelection(SelectedIndex, ResolveLabels().Count, direction);
    }

    private static void OnPresentationChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is NavigationBarView view)
        {
            view.RefreshPresentation();
        }
    }

    private void RefreshPresentation()
    {
        if (ItemsHost is null || TitleText is null || PositionText is null)
        {
            return;
        }

        TitleText.Text = NavigationSemantics.ResolveTitle(Title, IsAvailable);
        TitleText.Visibility = string.IsNullOrWhiteSpace(TitleText.Text) ? Visibility.Collapsed : Visibility.Visible;

        var labels = ResolveLabels();
        var count = labels.Count;
        var selected = NavigationSemantics.ClampIndex(SelectedIndex, count);
        if (selected != SelectedIndex && count > 0)
        {
            SelectedIndex = selected;
            return;
        }

        ItemsHost.Children.Clear();
        for (var i = 0; i < count; i++)
        {
            var isSelected = i == selected;
            var brush = ThemeBrushResolver.TryGetBrush(this, NavigationSemantics.ToBrushKey(IsAvailable, isSelected));
            var panel = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 4 };
            var glyph = new TextBlock { Text = NavigationSemantics.ToSelectionGlyph(isSelected), VerticalAlignment = VerticalAlignment.Center };
            var label = new TextBlock { Text = labels[i], VerticalAlignment = VerticalAlignment.Center };
            if (brush is not null)
            {
                glyph.Foreground = brush;
                label.Foreground = brush;
            }

            panel.Children.Add(glyph);
            panel.Children.Add(label);
            ItemsHost.Children.Add(panel);
        }

        PositionText.Text = ShowPosition ? NavigationSemantics.FormatPosition(selected, count) : string.Empty;
        PositionText.Visibility = ShowPosition ? Visibility.Visible : Visibility.Collapsed;

        if (RootBorder is not null)
        {
            var borderBrush = ThemeBrushResolver.TryGetBrush(this, NavigationSemantics.ToBrushKey(IsAvailable, selected >= 0));
            if (borderBrush is SolidColorBrush solid)
            {
                RootBorder.BorderBrush = solid;
            }
        }
    }

    private IReadOnlyList<string> ResolveLabels()
    {
        if (Items is null)
        {
            return Array.Empty<string>();
        }

        if (Items is IList list)
        {
            var labels = new List<string>(list.Count);
            foreach (var entry in list)
            {
                labels.Add(entry?.ToString()?.Trim() ?? string.Empty);
            }

            return labels;
        }

        if (Items is IEnumerable enumerable)
        {
            var labels = new List<string>();
            foreach (var entry in enumerable)
            {
                labels.Add(entry?.ToString()?.Trim() ?? string.Empty);
            }

            return labels;
        }

        return (string[])[Items.ToString()?.Trim() ?? string.Empty];
    }
}
