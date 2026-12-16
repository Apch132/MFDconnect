using Microsoft.UI;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Media;

namespace MFDConnect.UI.Themes;

/// <summary>
/// Resolves theme brushes by key from control / application resources.
/// </summary>
public static class ThemeBrushResolver
{
    public static Brush? TryGetBrush(FrameworkElement? element, string resourceKey)
    {
        if (string.IsNullOrWhiteSpace(resourceKey))
        {
            return null;
        }

        if (element is not null
            && element.Resources.TryGetValue(resourceKey, out var local)
            && local is Brush localBrush)
        {
            return localBrush;
        }

        if (Application.Current?.Resources.TryGetValue(resourceKey, out var app) == true
            && app is Brush appBrush)
        {
            return appBrush;
        }

        return null;
    }

    /// <summary>
    /// Resolves the first available theme brush from <paramref name="resourceKeys"/>.
    /// Last resort is transparent — never invents phosphor / status colors outside the theme.
    /// </summary>
    public static Brush GetBrush(FrameworkElement? element, params string[] resourceKeys)
    {
        foreach (var key in resourceKeys)
        {
            var brush = TryGetBrush(element, key);
            if (brush is not null)
            {
                return brush;
            }
        }

        return new SolidColorBrush(Colors.Transparent);
    }
}
