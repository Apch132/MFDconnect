using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Shapes;
using MFDConnect.UI.ViewModels.Launcher;
using Windows.Foundation;

namespace MFDConnect.UI.Views.Launcher;

internal static class Equipment
{
    internal static SolidColorBrush Ink(uint color) => new(Windows.UI.Color.FromArgb(
        255, (byte)(color >> 16), (byte)(color >> 8), (byte)color));

    private static readonly Dictionary<string, Microsoft.UI.Xaml.Media.Imaging.BitmapImage> Parts = new();
    internal static Microsoft.UI.Xaml.Media.Imaging.BitmapImage Part(string name)
    {
        if (Parts.TryGetValue(name, out var cached)) return cached;
        using var stream = typeof(Equipment).Assembly.GetManifestResourceStream("MFDConnect.Launcher." + name)
            ?? throw new InvalidOperationException("Missing Launcher artwork " + name);
        using var input = stream.AsRandomAccessStream();
        var bitmap = new Microsoft.UI.Xaml.Media.Imaging.BitmapImage();
        bitmap.SetSource(input);
        return Parts[name] = bitmap;
    }

    internal static void Mount(Image image, bool tablet)
    {
        image.Source = Part(tablet ? "mount.jpg" : "bezel.jpg");
        image.NineGrid = tablet ? new Thickness(146,105,146,105) : new Thickness(74,145,74,145);
    }

    internal static TextBlock Inscription(string label) => new()
    {
        Text = label, FontFamily = new FontFamily("Consolas"), CharacterSpacing = 125,
        FontSize = 11, Foreground = Ink(0xB4B5AF), VerticalAlignment = VerticalAlignment.Center
    };

    internal static Button Key(string label, ControlTemplate template, LauncherNavItem? item = null,
        bool tablet = false, bool compact = false, int index = 0, bool classic = false)
    {
        var face = new Grid { Height = tablet ? 50 : 43, CornerRadius = new(4) };
        var legend = new TextBlock { Text = label, FontFamily = new FontFamily(tablet ? "Segoe UI Variable" : "Consolas"),
            FontSize = tablet ? 13 : 12, FontWeight = Microsoft.UI.Text.FontWeights.SemiBold,
            HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
        if (tablet && item != null)
        {
            face.Children.Add(new FontIcon { Glyph = item.Glyph, FontSize = 16, Margin = new(12,0,0,0),
                HorizontalAlignment = compact ? HorizontalAlignment.Center : HorizontalAlignment.Left,
                VerticalAlignment = VerticalAlignment.Center });
            if (compact) ((FontIcon)face.Children[0]).Margin = new(0);
            legend.HorizontalAlignment = HorizontalAlignment.Left;
            legend.Margin = new(38,0,0,0);
            legend.Visibility = compact ? Visibility.Collapsed : Visibility.Visible;
            if (!compact && !classic)
            {
                var number = Inscription($"{index+1:00}");
                number.HorizontalAlignment = HorizontalAlignment.Right;
                number.Margin = new(0,0,8,0);
                face.Children.Add(number);
            }
        }
        else
        {
            face.Children.Add(new Image { Source = Part("osb.png"), Stretch = Stretch.Fill,
                NineGrid = new Thickness(14) });
            legend.Margin = new(0,0,0,3);
        }
        face.Children.Add(legend);
        var button = new Button { Content = face, Template = template, Tag = item, Padding = new(0),
            HorizontalAlignment = HorizontalAlignment.Stretch, VerticalAlignment = VerticalAlignment.Center,
            BorderThickness = new(0) };
        AutomationProperties.SetName(button, item?.Label ?? label);
        ToolTipService.SetToolTip(button, item?.Label ?? label);
        var press = new TranslateTransform();
        face.RenderTransform = press;
        button.AddHandler(UIElement.PointerPressedEvent, new Microsoft.UI.Xaml.Input.PointerEventHandler((_, _) =>
            press.Y = 2), true);
        button.AddHandler(UIElement.PointerReleasedEvent, new Microsoft.UI.Xaml.Input.PointerEventHandler((_, _) =>
            press.Y = 0), true);
        button.PointerCaptureLost += (_, _) => press.Y = 0;
        button.PointerEntered += (_, _) => face.Opacity = .80;
        button.PointerExited += (_, _) => { press.Y = 0; face.Opacity = 1; };
        Select(button, false, tablet, classic);
        return button;
    }

    internal static void Select(Button key, bool active, bool tablet, bool classic = false)
    {
        var face = (Grid)key.Content;
        var accent = Ink(classic ? 0x85B2FFu : tablet ? 0xFFD188u : 0x92FFC3u);
        var legend = face.Children.OfType<TextBlock>().Last();
        legend.Foreground = active ? accent : Ink(0xE0E7E3);
        face.BorderThickness = !active ? new Thickness(0) : tablet ? new Thickness(3,0,0,0) : new Thickness(0,0,0,2);
        face.BorderBrush = accent;
        if (tablet) face.Background = Ink(classic ? (active ? 0x293C58u : 0x1B2028u) : (active ? 0x304550u : 0x15232Au));
    }

    internal static void Pair(FrameworkElement first, FrameworkElement second, bool across)
    {
        Grid.SetColumnSpan(first, across ? 1 : 2);
        Grid.SetColumnSpan(second, across ? 1 : 2);
        Grid.SetColumn(second, across ? 1 : 0);
        Grid.SetRow(second, across ? 0 : 1);
    }

    // Visit only owned content. Avoid changing WinUI template internals or the OSB editor.
    internal static void FinishPage(Page page, bool tablet, bool classic = false)
    {
        if (page is Pages.MfdLayoutPage) return;
        page.FontFamily = new FontFamily(tablet || classic ? "Segoe UI Variable" : "Cascadia Mono");
        page.Foreground = Ink(classic ? 0xEEF2F8u : tablet ? 0xDCE6EDu : 0xBAE6CAu);
        if (page.Content is FrameworkElement root) Treat(root, tablet, classic);
    }

    internal static void Treat(FrameworkElement element, bool tablet, bool classic = false)
    {
        var accent = Ink(classic ? 0x85B2FFu : tablet ? 0xEDBF75u : 0x7FEAAFu);
        var edge = Ink(classic ? 0x37414Eu : tablet ? 0x405969u : 0x315A47u);
        var fill = Ink(classic ? 0x222832u : tablet ? 0x1C2C34u : 0x0D1D16u);
        var radius = new CornerRadius(classic ? 8 : tablet ? 5 : 1);
        switch (element)
        {
            case Canvas: return;
            case Panel panel:
                foreach (var child in panel.Children.OfType<FrameworkElement>()) Treat(child, tablet, classic);
                break;
            case ScrollViewer scroller when scroller.Content is FrameworkElement content:
                Treat(content, tablet, classic);
                break;
            case Border border when border.Child is StackPanel group:
                border.Background = fill;
                border.BorderBrush = edge;
                border.CornerRadius = radius;
                border.BorderThickness = classic ? new Thickness(1) : tablet ? new Thickness(0,0,0,1) : new Thickness(2,0,0,0);
                Treat(group, tablet, classic);
                break;
            case Expander expander:
                expander.CornerRadius = radius;
                expander.BorderBrush = edge;
                expander.Background = fill;
                expander.Foreground = accent;
                if (expander.Content is FrameworkElement body) Treat(body, tablet, classic);
                break;
            case Button button when button.Content is string:
                button.Background = classic ? Ink(0x282F3A) : tablet ? Ink(0x274758) : Ink(0x102C22);
                button.Foreground = Ink(classic ? 0xEEF2F8u : tablet ? 0xEFF3F5u : 0xABFAC9u);
                button.BorderBrush = edge;
                button.CornerRadius = radius;
                button.BorderThickness = classic ? new Thickness(1) : tablet ? new Thickness(0,0,0,2) : new Thickness(1);
                button.FontFamily = new FontFamily(tablet || classic ? "Segoe UI Variable" : "Cascadia Mono");
                break;
            case ComboBox or NumberBox or TextBox:
                var control = (Control)element;
                control.BorderBrush = edge;
                control.CornerRadius = radius;
                control.Background = Ink(classic ? 0x282F3Au : tablet ? 0x0B1C27u : 0x04130Du);
                break;
            case HyperlinkButton link:
                link.Foreground = accent;
                break;
            case TextBlock label when label.FontSize >= 18 || label.CharacterSpacing >= 80:
                label.Foreground = accent;
                label.FontFamily = new FontFamily(tablet || classic ? "Segoe UI Variable" : "Cascadia Mono");
                break;
        }
    }
}
