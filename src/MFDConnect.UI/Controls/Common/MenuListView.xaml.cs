using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace MFDConnect.UI.Controls.Common;

/// <summary>
/// Menu-oriented selection list with header and chevrons. Presentation only — delegates to <see cref="SelectableListView"/>.
/// </summary>
public sealed partial class MenuListView : UserControl
{
    public static readonly DependencyProperty HeaderProperty =
        DependencyProperty.Register(nameof(Header), typeof(string), typeof(MenuListView),
            new PropertyMetadata(string.Empty, OnPresentationChanged));

    public static readonly DependencyProperty ItemsProperty =
        DependencyProperty.Register(nameof(Items), typeof(object), typeof(MenuListView),
            new PropertyMetadata(null, OnPresentationChanged));

    public static readonly DependencyProperty SelectedIndexProperty =
        DependencyProperty.Register(nameof(SelectedIndex), typeof(int), typeof(MenuListView),
            new PropertyMetadata(-1, OnPresentationChanged));

    public static readonly DependencyProperty EmptyTextProperty =
        DependencyProperty.Register(nameof(EmptyText), typeof(string), typeof(MenuListView),
            new PropertyMetadata(ListSemantics.DefaultEmptyText, OnPresentationChanged));

    public static readonly DependencyProperty PageSizeProperty =
        DependencyProperty.Register(nameof(PageSize), typeof(int), typeof(MenuListView),
            new PropertyMetadata(5, OnPresentationChanged));

    public static readonly DependencyProperty IsAvailableProperty =
        DependencyProperty.Register(nameof(IsAvailable), typeof(bool), typeof(MenuListView),
            new PropertyMetadata(true, OnPresentationChanged));

    public MenuListView()
    {
        InitializeComponent();
        Loaded += (_, _) => RefreshPresentation();
    }

    public string Header
    {
        get => (string)GetValue(HeaderProperty);
        set => SetValue(HeaderProperty, value);
    }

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

    public bool IsAvailable
    {
        get => (bool)GetValue(IsAvailableProperty);
        set => SetValue(IsAvailableProperty, value);
    }

    public void MoveUp()
    {
        SyncToInner();
        InnerList.MoveUp();
        SelectedIndex = InnerList.SelectedIndex;
    }

    public void MoveDown()
    {
        SyncToInner();
        InnerList.MoveDown();
        SelectedIndex = InnerList.SelectedIndex;
    }

    public void PageUp()
    {
        SyncToInner();
        InnerList.PageUp();
        SelectedIndex = InnerList.SelectedIndex;
    }

    public void PageDown()
    {
        SyncToInner();
        InnerList.PageDown();
        SelectedIndex = InnerList.SelectedIndex;
    }

    public ListItemPresentation? GetSelectedItem()
    {
        SyncToInner();
        return InnerList.GetSelectedItem();
    }

    private static void OnPresentationChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is MenuListView view)
        {
            view.RefreshPresentation();
        }
    }

    private void RefreshPresentation()
    {
        if (HeaderText is null || InnerList is null)
        {
            return;
        }

        HeaderText.Text = Header ?? string.Empty;
        HeaderText.Visibility = string.IsNullOrWhiteSpace(Header) ? Visibility.Collapsed : Visibility.Visible;
        SyncToInner();
    }

    private void SyncToInner()
    {
        if (InnerList is null)
        {
            return;
        }

        InnerList.Title = string.Empty;
        InnerList.Items = Items;
        InnerList.SelectedIndex = SelectedIndex;
        InnerList.EmptyText = EmptyText;
        InnerList.PageSize = PageSize;
        InnerList.IsAvailable = IsAvailable;
        InnerList.ShowChevrons = true;
        InnerList.ShowPosition = true;
    }
}
