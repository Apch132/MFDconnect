using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Shapes;
using MFDConnect.Shared.Updates;
using Windows.Foundation;
using Windows.UI;

namespace MFDConnect.UI.Views.Launcher;

/// <summary>
/// Recessed cockpit annunciator inspired by F/A-18 BIT and caution lamps:
/// matte housing, smoked glass, condensed legend, amber backlight only when active.
/// </summary>
public sealed class BitUpdateLamp : UserControl
{
    private readonly Border _glass;
    private readonly Border _frame;
    private readonly TextBlock _line1;
    private readonly TextBlock _line2;
    private readonly Canvas _glyph;
    private readonly Border _halo;
    private readonly TranslateTransform _press = new();
    private UpdateLampState _state = UpdateLampState.Unknown;

    public event EventHandler? Activated;

    public BitUpdateLamp()
    {
        Width = 168;
        Height = 50;
        IsTabStop = false;
        RenderTransform = _press;

        _line1 = Legend(11);
        _line2 = Legend(10);
        var text = new StackPanel
        {
            Spacing = 0,
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(8, 1, 0, 0),
        };
        text.Children.Add(_line1);
        text.Children.Add(_line2);

        _glyph = new Canvas
        {
            Width = 22,
            Height = 28,
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(0, 0, 7, 0),
        };

        var face = new Grid();
        face.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        face.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        face.Children.Add(text);
        Grid.SetColumn(_glyph, 1);
        face.Children.Add(_glyph);

        _frame = new Border
        {
            BorderThickness = new Thickness(1.5),
            CornerRadius = new CornerRadius(1),
            Child = face,
        };
        _glass = new Border
        {
            Background = Brush(0xFF07090A),
            BorderBrush = Brush(0xFF14181A),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(1),
            Padding = new Thickness(2),
            Child = _frame,
        };
        var housing = new Border
        {
            Background = Brush(0xFF101214),
            BorderBrush = Brush(0xFF050607),
            BorderThickness = new Thickness(2, 2, 1, 1),
            CornerRadius = new CornerRadius(1),
            Padding = new Thickness(2),
            Child = _glass,
        };
        _halo = new Border
        {
            CornerRadius = new CornerRadius(2),
            IsHitTestVisible = false,
            Opacity = 0,
            Background = new SolidColorBrush(Color.FromArgb(0x40, 0xC8, 0x86, 0x28)),
            Margin = new Thickness(-2),
        };

        var root = new Grid();
        root.Children.Add(_halo);
        root.Children.Add(housing);
        Content = root;

        PointerPressed += OnPressed;
        PointerReleased += OnReleased;
        PointerCanceled += (_, _) => ReleasePress();
        PointerExited += (_, _) => ReleasePress();
        Apply(UpdateLampState.Unknown);
    }

    public void Apply(UpdateLampState state)
    {
        _state = state;
        bool lit = state == UpdateLampState.UpdateAvailable;
        (_line1.Text, _line2.Text) = state switch
        {
            UpdateLampState.UpdateAvailable => ("UPDATE", "AVAIL"),
            UpdateLampState.UpToDate => ("APP", "UP TO DATE"),
            UpdateLampState.Checking => ("CHECKING", ""),
            UpdateLampState.Disabled => ("CHECK", "OFF"),
            UpdateLampState.Unreachable => ("GITHUB", "N/A"),
            UpdateLampState.CheckError => ("CHECK", "ERROR"),
            _ => ("STATUS", "N/A"),
        };

        _line1.Foreground = lit ? Amber(0xF4) : Brush(0xFF5C645E);
        _line2.Foreground = lit ? Amber(0xD0) : Brush(0xFF525A54);
        _frame.BorderBrush = lit ? Amber(0xE8) : Brush(0xFF3A423C);
        _glass.Background = lit
            ? new LinearGradientBrush
            {
                StartPoint = new Point(0, 0),
                EndPoint = new Point(1, 1),
                GradientStops =
                {
                    new GradientStop { Color = Color.FromArgb(255, 32, 20, 8), Offset = 0 },
                    new GradientStop { Color = Color.FromArgb(255, 14, 11, 8), Offset = 0.5 },
                    new GradientStop { Color = Color.FromArgb(255, 26, 16, 6), Offset = 1 },
                },
            }
            : Brush(0xFF07090A);
        _halo.Opacity = lit ? 0.7 : 0;
        DrawGlyph(state, lit);
        IsHitTestVisible = lit;
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(
            this, lit ? "Update available" : (_line1.Text + " " + _line2.Text).Trim());
    }

    private void DrawGlyph(UpdateLampState state, bool lit)
    {
        _glyph.Children.Clear();
        var ink = lit ? Amber(0xF0) : Brush(0xFF565E58);
        if (state == UpdateLampState.UpdateAvailable)
        {
            _glyph.Children.Add(Line(11, 3, 11, 16, ink));
            _glyph.Children.Add(Line(6, 12, 11, 18, ink));
            _glyph.Children.Add(Line(16, 12, 11, 18, ink));
            _glyph.Children.Add(Line(5, 22, 17, 22, ink));
        }
        else if (state == UpdateLampState.UpToDate)
        {
            _glyph.Children.Add(Line(6, 8, 16, 20, ink));
            _glyph.Children.Add(Line(16, 8, 6, 20, ink));
        }
    }

    private void OnPressed(object sender, PointerRoutedEventArgs e)
    {
        if (_state != UpdateLampState.UpdateAvailable) return;
        _press.Y = 1.5;
        CapturePointer(e.Pointer);
    }

    private void OnReleased(object sender, PointerRoutedEventArgs e)
    {
        bool fire = _press.Y > 0 && _state == UpdateLampState.UpdateAvailable;
        ReleasePress();
        ReleasePointerCapture(e.Pointer);
        if (fire) Activated?.Invoke(this, EventArgs.Empty);
    }

    private void ReleasePress() => _press.Y = 0;

    private static TextBlock Legend(double size) => new()
    {
        FontFamily = new FontFamily("Consolas"),
        FontSize = size,
        FontWeight = Microsoft.UI.Text.FontWeights.SemiBold,
        CharacterSpacing = 80,
        LineHeight = 14,
    };

    private static Line Line(double x1, double y1, double x2, double y2, Brush stroke) => new()
    {
        X1 = x1, Y1 = y1, X2 = x2, Y2 = y2,
        Stroke = stroke,
        StrokeThickness = 1.6,
        StrokeStartLineCap = PenLineCap.Square,
        StrokeEndLineCap = PenLineCap.Square,
    };

    private static SolidColorBrush Amber(byte alpha) =>
        new(Color.FromArgb(alpha, 0xE2, 0xA3, 0x3C));

    private static SolidColorBrush Brush(uint argb) => new(Color.FromArgb(
        (byte)(argb >> 24), (byte)(argb >> 16), (byte)(argb >> 8), (byte)argb));
}
