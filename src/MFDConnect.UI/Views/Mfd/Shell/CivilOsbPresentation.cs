using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Windows.UI;

namespace MFDConnect.UI.Views.Mfd.Shell;

/// <summary>Native equivalent of key() in the approved CIV HTML reference.</summary>
internal sealed class CivilOsbPresentation
{
    internal static (double Width,double Height) Size(bool horizontal,double nearestAxisGap) =>
        (horizontal ? Math.Clamp(nearestAxisGap-4,1,64) : 64,
         horizontal ? 30 : Math.Clamp(nearestAxisGap-2,1,30));

    private static Color Rgb(uint rgb) =>
        Color.FromArgb(255,(byte)(rgb>>16),(byte)(rgb>>8),(byte)rgb);

    private readonly Brush Idle=new LinearGradientBrush
    {
        StartPoint=new Windows.Foundation.Point(0,0),
        EndPoint=new Windows.Foundation.Point(0,1),
        GradientStops=
        {
            new GradientStop { Color=Rgb(0x263f57), Offset=0 },
            new GradientStop { Color=Rgb(0x091522), Offset=1 },
        }
    };
    private readonly Brush Active=new SolidColorBrush(Rgb(0x94ecff));
    private readonly Brush Outline=new SolidColorBrush(Rgb(0x4c6a83));
    private readonly Brush Accent=new SolidColorBrush(Rgb(0x6be4ff));
    private readonly Brush White=new SolidColorBrush(Rgb(0xf6fbff));
    private readonly Brush Ink=new SolidColorBrush(Rgb(0x081421));
    private readonly Brush Muted=new SolidColorBrush(Rgb(0x8293a5));

    internal static (Border Host,TextBlock Label) Create()
    {
        var label=new TextBlock
        {
            FontFamily=new FontFamily("Arial"),
            FontSize=15,
            FontWeight=Microsoft.UI.Text.FontWeights.Bold,
            TextAlignment=TextAlignment.Center,
            TextWrapping=TextWrapping.NoWrap,
            MaxLines=1,
            IsHitTestVisible=false,
        };
        var host=new Border
        {
            Width=64, Height=30,
            BorderThickness=new Thickness(1),
            Padding=new Thickness(2),
            Child=new Viewbox { Child=label, Stretch=Stretch.Uniform, StretchDirection=StretchDirection.DownOnly },
            IsHitTestVisible=false,
        };
        return (host,label);
    }

    internal void Apply(Border host,TextBlock label,bool enabled,bool selected)
    {
        bool active=enabled && selected;
        host.Background=active ? Active : Idle;
        host.BorderBrush=active ? Accent : Outline;
        label.Foreground=active ? Ink : enabled ? White : Muted;
    }
}
