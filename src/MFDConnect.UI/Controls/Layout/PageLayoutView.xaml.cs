using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Markup;

namespace MFDConnect.UI.Controls.Layout;

/// <summary>
/// Page structure: optional header strip + body. Presentation only.
/// </summary>
[ContentProperty(Name = nameof(Body))]
public sealed partial class PageLayoutView : UserControl
{
    public static readonly DependencyProperty HeaderProperty =
        DependencyProperty.Register(
            nameof(Header),
            typeof(object),
            typeof(PageLayoutView),
            new PropertyMetadata(null, OnHeaderOrTitleChanged));

    public static readonly DependencyProperty BodyProperty =
        DependencyProperty.Register(
            nameof(Body),
            typeof(object),
            typeof(PageLayoutView),
            new PropertyMetadata(null));

    public static readonly DependencyProperty TitleProperty =
        DependencyProperty.Register(
            nameof(Title),
            typeof(string),
            typeof(PageLayoutView),
            new PropertyMetadata(string.Empty, OnHeaderOrTitleChanged));

    public PageLayoutView()
    {
        InitializeComponent();
        UpdateHeaderChrome();
    }

    public object? Header
    {
        get => GetValue(HeaderProperty);
        set => SetValue(HeaderProperty, value);
    }

    public object? Body
    {
        get => GetValue(BodyProperty);
        set => SetValue(BodyProperty, value);
    }

    public string Title
    {
        get => (string)GetValue(TitleProperty);
        set => SetValue(TitleProperty, value);
    }

    private static void OnHeaderOrTitleChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is PageLayoutView view)
        {
            view.UpdateHeaderChrome();
        }
    }

    private void UpdateHeaderChrome()
    {
        if (HeaderHost is null || TitleBlock is null || HeaderPresenter is null)
        {
            return;
        }

        var hasTitle = !string.IsNullOrWhiteSpace(Title);
        var hasHeader = Header is not null;

        TitleBlock.Visibility = hasTitle && !hasHeader ? Visibility.Visible : Visibility.Collapsed;
        HeaderPresenter.Visibility = hasHeader ? Visibility.Visible : Visibility.Collapsed;
        HeaderHost.Visibility = hasTitle || hasHeader ? Visibility.Visible : Visibility.Collapsed;
    }
}
