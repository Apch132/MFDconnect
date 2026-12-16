using System.Collections;
using MFDConnect.UI.Themes;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;

namespace MFDConnect.UI.Controls.Navigation;

/// <summary>
/// Breadcrumb path chrome. Presentation only.
/// </summary>
public sealed partial class BreadcrumbView : UserControl
{
    public static readonly DependencyProperty SegmentsProperty =
        DependencyProperty.Register(nameof(Segments), typeof(object), typeof(BreadcrumbView),
            new PropertyMetadata(null, OnPresentationChanged));

    public static readonly DependencyProperty SeparatorProperty =
        DependencyProperty.Register(nameof(Separator), typeof(string), typeof(BreadcrumbView),
            new PropertyMetadata(NavigationSemantics.DefaultSeparator, OnPresentationChanged));

    public static readonly DependencyProperty IsAvailableProperty =
        DependencyProperty.Register(nameof(IsAvailable), typeof(bool), typeof(BreadcrumbView),
            new PropertyMetadata(true, OnPresentationChanged));

    public BreadcrumbView()
    {
        InitializeComponent();
        Loaded += (_, _) => RefreshPresentation();
    }

    /// <summary>IList of strings (path segments).</summary>
    public object? Segments
    {
        get => GetValue(SegmentsProperty);
        set => SetValue(SegmentsProperty, value);
    }

    public string Separator
    {
        get => (string)GetValue(SeparatorProperty);
        set => SetValue(SeparatorProperty, value);
    }

    public bool IsAvailable
    {
        get => (bool)GetValue(IsAvailableProperty);
        set => SetValue(IsAvailableProperty, value);
    }

    private static void OnPresentationChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is BreadcrumbView view)
        {
            view.RefreshPresentation();
        }
    }

    private void RefreshPresentation()
    {
        if (PathText is null)
        {
            return;
        }

        PathText.Text = IsAvailable
            ? NavigationSemantics.FormatBreadcrumb(ResolveSegments(), Separator)
            : NavigationSemantics.UnavailableText;

        var brush = ThemeBrushResolver.TryGetBrush(this, NavigationSemantics.ToBrushKey(IsAvailable, isSelected: false));
        if (brush is not null)
        {
            PathText.Foreground = brush;
            if (RootBorder is not null && brush is SolidColorBrush solid && !IsAvailable)
            {
                RootBorder.BorderBrush = solid;
            }
        }
    }

    private IReadOnlyList<string> ResolveSegments()
    {
        if (Segments is null)
        {
            return Array.Empty<string>();
        }

        if (Segments is string single)
        {
            return string.IsNullOrWhiteSpace(single) ? Array.Empty<string>() : [single];
        }

        if (Segments is IList list)
        {
            var segments = new List<string>(list.Count);
            foreach (var entry in list)
            {
                if (entry is not null)
                {
                    segments.Add(entry.ToString() ?? string.Empty);
                }
            }

            return segments;
        }

        if (Segments is IEnumerable enumerable)
        {
            var segments = new List<string>();
            foreach (var entry in enumerable)
            {
                if (entry is not null)
                {
                    segments.Add(entry.ToString() ?? string.Empty);
                }
            }

            return segments;
        }

        return (string[])[Segments.ToString() ?? string.Empty];
    }
}
