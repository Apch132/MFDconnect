using System.Collections;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace MFDConnect.UI.Controls.Common;

/// <summary>
/// Shared selection list (UP/DOWN, page, empty state, position). Presentation only.
/// </summary>
public sealed partial class SelectableListView : UserControl
{
    public static readonly DependencyProperty TitleProperty =
        DependencyProperty.Register(nameof(Title), typeof(string), typeof(SelectableListView),
            new PropertyMetadata(string.Empty, OnPresentationChanged));

    public static readonly DependencyProperty ItemsProperty =
        DependencyProperty.Register(nameof(Items), typeof(object), typeof(SelectableListView),
            new PropertyMetadata(null, OnPresentationChanged));

    public static readonly DependencyProperty SelectedIndexProperty =
        DependencyProperty.Register(nameof(SelectedIndex), typeof(int), typeof(SelectableListView),
            new PropertyMetadata(-1, OnPresentationChanged));

    public static readonly DependencyProperty EmptyTextProperty =
        DependencyProperty.Register(nameof(EmptyText), typeof(string), typeof(SelectableListView),
            new PropertyMetadata(ListSemantics.DefaultEmptyText, OnPresentationChanged));

    public static readonly DependencyProperty PageSizeProperty =
        DependencyProperty.Register(nameof(PageSize), typeof(int), typeof(SelectableListView),
            new PropertyMetadata(5, OnPresentationChanged));

    public static readonly DependencyProperty ShowPositionProperty =
        DependencyProperty.Register(nameof(ShowPosition), typeof(bool), typeof(SelectableListView),
            new PropertyMetadata(true, OnPresentationChanged));

    public static readonly DependencyProperty ShowChevronsProperty =
        DependencyProperty.Register(nameof(ShowChevrons), typeof(bool), typeof(SelectableListView),
            new PropertyMetadata(false, OnPresentationChanged));

    public static readonly DependencyProperty IsAvailableProperty =
        DependencyProperty.Register(nameof(IsAvailable), typeof(bool), typeof(SelectableListView),
            new PropertyMetadata(true, OnPresentationChanged));

    public SelectableListView()
    {
        InitializeComponent();
        Loaded += (_, _) => RefreshPresentation();
    }

    public string Title
    {
        get => (string)GetValue(TitleProperty);
        set => SetValue(TitleProperty, value);
    }

    /// <summary>IList of <see cref="string"/> or <see cref="ListItemPresentation"/>.</summary>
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

    public string EmptyText
    {
        get => (string)GetValue(EmptyTextProperty);
        set => SetValue(EmptyTextProperty, value);
    }

    public int PageSize
    {
        get => (int)GetValue(PageSizeProperty);
        set => SetValue(PageSizeProperty, value);
    }

    public bool ShowPosition
    {
        get => (bool)GetValue(ShowPositionProperty);
        set => SetValue(ShowPositionProperty, value);
    }

    public bool ShowChevrons
    {
        get => (bool)GetValue(ShowChevronsProperty);
        set => SetValue(ShowChevronsProperty, value);
    }

    public bool IsAvailable
    {
        get => (bool)GetValue(IsAvailableProperty);
        set => SetValue(IsAvailableProperty, value);
    }

    public void MoveUp() => Move(-1);

    public void MoveDown() => Move(+1);

    public void PageUp() => Page(-1);

    public void PageDown() => Page(+1);

    public ListItemPresentation? GetSelectedItem()
    {
        var rows = ResolveRows();
        var index = ListSemantics.ClampIndex(SelectedIndex, rows.Count);
        return index < 0 ? null : rows[index];
    }

    private void Move(int direction)
    {
        if (!IsAvailable)
        {
            return;
        }

        SelectedIndex = ListSemantics.MoveSelection(SelectedIndex, ResolveRows().Count, direction);
    }

    private void Page(int direction)
    {
        if (!IsAvailable)
        {
            return;
        }

        SelectedIndex = ListSemantics.PageSelection(SelectedIndex, ResolveRows().Count, PageSize, direction);
    }

    private static void OnPresentationChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is SelectableListView view)
        {
            view.RefreshPresentation();
        }
    }

    private void RefreshPresentation()
    {
        if (ItemsHost is null || EmptyTextBlock is null || TitleText is null || PositionText is null || FooterText is null)
        {
            return;
        }

        TitleText.Text = Title ?? string.Empty;
        TitleText.Visibility = string.IsNullOrWhiteSpace(Title) ? Visibility.Collapsed : Visibility.Visible;

        var rows = ResolveRows();
        var count = rows.Count;
        var selected = ListSemantics.ClampIndex(SelectedIndex, count);
        if (selected != SelectedIndex && count > 0)
        {
            SelectedIndex = selected;
            return;
        }

        ItemsHost.Children.Clear();
        var isEmpty = ListSemantics.IsEmpty(count);
        EmptyTextBlock.Text = ListSemantics.ResolveEmpty(count, EmptyText);
        EmptyTextBlock.Visibility = isEmpty ? Visibility.Visible : Visibility.Collapsed;
        ItemsHost.Visibility = isEmpty ? Visibility.Collapsed : Visibility.Visible;

        for (var i = 0; i < count; i++)
        {
            var row = rows[i];
            ItemsHost.Children.Add(new ListItemView
            {
                PrimaryText = row.PrimaryText,
                SecondaryText = row.SecondaryText ?? string.Empty,
                StateText = row.StateText ?? string.Empty,
                IsSelected = i == selected,
                IsItemEnabled = row.IsEnabled,
                IsAvailable = IsAvailable,
                ShowChevron = ShowChevrons,
            });
        }

        PositionText.Text = ShowPosition ? ListSemantics.FormatPosition(selected, count) : string.Empty;
        PositionText.Visibility = ShowPosition ? Visibility.Visible : Visibility.Collapsed;
        FooterText.Text = isEmpty ? string.Empty : $"SEL {ListSemantics.FormatPosition(selected, count)}";
    }

    private IReadOnlyList<ListItemPresentation> ResolveRows()
    {
        if (Items is null)
        {
            return Array.Empty<ListItemPresentation>();
        }

        if (Items is IList list)
        {
            var rows = new List<ListItemPresentation>(list.Count);
            foreach (var entry in list)
            {
                rows.Add(ToPresentation(entry));
            }

            return rows;
        }

        if (Items is IEnumerable enumerable)
        {
            var rows = new List<ListItemPresentation>();
            foreach (var entry in enumerable)
            {
                rows.Add(ToPresentation(entry));
            }

            return rows;
        }

        return (ListItemPresentation[])[ToPresentation(Items)];
    }

    private static ListItemPresentation ToPresentation(object? entry) => entry switch
    {
        ListItemPresentation item => item,
        string text => new ListItemPresentation { PrimaryText = text },
        null => new ListItemPresentation { PrimaryText = string.Empty, IsEnabled = false },
        _ => new ListItemPresentation { PrimaryText = entry.ToString() ?? string.Empty },
    };
}
