using System.Collections;
using MFDConnect.UI.Themes;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;

namespace MFDConnect.UI.Controls.Navigation;

/// <summary>
/// Horizontal tab strip chrome. Presentation only — LEFT/RIGHT physical API.
/// </summary>
public sealed partial class TabStripView : UserControl
{
    public static readonly DependencyProperty ItemsProperty =
        DependencyProperty.Register(nameof(Items), typeof(object), typeof(TabStripView),
            new PropertyMetadata(null, OnPresentationChanged));

    public static readonly DependencyProperty SelectedIndexProperty =
        DependencyProperty.Register(nameof(SelectedIndex), typeof(int), typeof(TabStripView),
            new PropertyMetadata(-1, OnPresentationChanged));

    public static readonly DependencyProperty IsAvailableProperty =
        DependencyProperty.Register(nameof(IsAvailable), typeof(bool), typeof(TabStripView),
            new PropertyMetadata(true, OnPresentationChanged));

    public TabStripView()
    {
        InitializeComponent();
        Loaded += (_, _) => RefreshPresentation();
    }

    /// <summary>IList of strings (tab labels).</summary>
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
        if (d is TabStripView view)
        {
            view.RefreshPresentation();
        }
    }

    private void RefreshPresentation()
    {
        if (ItemsHost is null)
        {
            return;
        }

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
            var label = new TextBlock
            {
                Text = labels[i].ToUpperInvariant(),
                Margin = new Thickness(8, 4, 8, 4),
                VerticalAlignment = VerticalAlignment.Center,
            };
            if (brush is not null)
            {
                label.Foreground = brush;
            }

            var border = new Border
            {
                Child = label,
                BorderThickness = new Thickness(0, 0, 0, isSelected ? 2 : 1),
                Padding = new Thickness(2, 0, 2, 0),
            };
            if (brush is SolidColorBrush solid)
            {
                border.BorderBrush = solid;
            }

            ItemsHost.Children.Add(border);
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
