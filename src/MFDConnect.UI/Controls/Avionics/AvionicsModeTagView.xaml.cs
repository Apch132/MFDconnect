using MFDConnect.UI.Themes;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace MFDConnect.UI.Controls.Avionics;

/// <summary>Mode encart / tag. Presentation only.</summary>
public sealed partial class AvionicsModeTagView : UserControl
{
    public static readonly DependencyProperty ModeProperty =
        DependencyProperty.Register(
            nameof(Mode),
            typeof(string),
            typeof(AvionicsModeTagView),
            new PropertyMetadata(string.Empty, OnChanged));

    public static readonly DependencyProperty VisualStateProperty =
        DependencyProperty.Register(
            nameof(VisualState),
            typeof(AvionicsVisualState),
            typeof(AvionicsModeTagView),
            new PropertyMetadata(AvionicsVisualState.Active, OnChanged));

    public AvionicsModeTagView()
    {
        InitializeComponent();
        Loaded += (_, _) => Refresh();
    }

    public string Mode
    {
        get => (string)GetValue(ModeProperty);
        set => SetValue(ModeProperty, value);
    }

    public AvionicsVisualState VisualState
    {
        get => (AvionicsVisualState)GetValue(VisualStateProperty);
        set => SetValue(VisualStateProperty, value);
    }

    private static void OnChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is AvionicsModeTagView view)
        {
            view.Refresh();
        }
    }

    private void Refresh()
    {
        if (ModeDisplay is null || RootBorder is null)
        {
            return;
        }

        ModeDisplay.Text = string.IsNullOrWhiteSpace(Mode) ? "—" : Mode.ToUpperInvariant();
        var brush = ThemeBrushResolver.TryGetBrush(this, AvionicsStateSemantics.ToAccentBrushKey(VisualState));
        if (brush is not null)
        {
            ModeDisplay.Foreground = brush;
            RootBorder.BorderBrush = brush;
        }

        var fill = ThemeBrushResolver.TryGetBrush(this, AvionicsStateSemantics.ToFillBrushKey(VisualState));
        if (fill is not null)
        {
            RootBorder.Background = fill;
        }

        Opacity = AvionicsStateSemantics.ToOpacity(VisualState);
    }
}
