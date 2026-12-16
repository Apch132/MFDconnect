using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace MFDConnect.UI.Controls.Layout;

/// <summary>
/// Two-column band layout helper (GridBand / SplitPane presentation). Presentation only.
/// </summary>
public sealed partial class GridBandView : UserControl
{
    public static readonly DependencyProperty PrimaryProperty =
        DependencyProperty.Register(
            nameof(Primary),
            typeof(object),
            typeof(GridBandView),
            new PropertyMetadata(null));

    public static readonly DependencyProperty SecondaryProperty =
        DependencyProperty.Register(
            nameof(Secondary),
            typeof(object),
            typeof(GridBandView),
            new PropertyMetadata(null));

    public static readonly DependencyProperty SecondaryWidthProperty =
        DependencyProperty.Register(
            nameof(SecondaryWidth),
            typeof(GridLength),
            typeof(GridBandView),
            new PropertyMetadata(new GridLength(1, GridUnitType.Star), OnSecondaryWidthChanged));

    public GridBandView()
    {
        InitializeComponent();
    }

    public object? Primary
    {
        get => GetValue(PrimaryProperty);
        set => SetValue(PrimaryProperty, value);
    }

    public object? Secondary
    {
        get => GetValue(SecondaryProperty);
        set => SetValue(SecondaryProperty, value);
    }

    public GridLength SecondaryWidth
    {
        get => (GridLength)GetValue(SecondaryWidthProperty);
        set => SetValue(SecondaryWidthProperty, value);
    }

    private static void OnSecondaryWidthChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is GridBandView view && view.SecondaryColumn is not null && e.NewValue is GridLength length)
        {
            view.SecondaryColumn.Width = length;
        }
    }
}
