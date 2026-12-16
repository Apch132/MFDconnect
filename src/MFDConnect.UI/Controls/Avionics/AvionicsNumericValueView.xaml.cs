using MFDConnect.UI.Themes;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace MFDConnect.UI.Controls.Avionics;

/// <summary>Primary or secondary numeric readout + optional unit. Presentation only.</summary>
public sealed partial class AvionicsNumericValueView : UserControl
{
    public static readonly DependencyProperty TextProperty =
        DependencyProperty.Register(
            nameof(Text),
            typeof(string),
            typeof(AvionicsNumericValueView),
            new PropertyMetadata("—", OnChanged));

    public static readonly DependencyProperty UnitProperty =
        DependencyProperty.Register(
            nameof(Unit),
            typeof(string),
            typeof(AvionicsNumericValueView),
            new PropertyMetadata(string.Empty, OnChanged));

    public static readonly DependencyProperty VisualStateProperty =
        DependencyProperty.Register(
            nameof(VisualState),
            typeof(AvionicsVisualState),
            typeof(AvionicsNumericValueView),
            new PropertyMetadata(AvionicsVisualState.Normal, OnChanged));

    public static readonly DependencyProperty IsPrimaryProperty =
        DependencyProperty.Register(
            nameof(IsPrimary),
            typeof(bool),
            typeof(AvionicsNumericValueView),
            new PropertyMetadata(true, OnChanged));

    public AvionicsNumericValueView()
    {
        InitializeComponent();
        Loaded += (_, _) => Refresh();
    }

    public string Text
    {
        get => (string)GetValue(TextProperty);
        set => SetValue(TextProperty, value);
    }

    public string Unit
    {
        get => (string)GetValue(UnitProperty);
        set => SetValue(UnitProperty, value);
    }

    public AvionicsVisualState VisualState
    {
        get => (AvionicsVisualState)GetValue(VisualStateProperty);
        set => SetValue(VisualStateProperty, value);
    }

    public bool IsPrimary
    {
        get => (bool)GetValue(IsPrimaryProperty);
        set => SetValue(IsPrimaryProperty, value);
    }

    private static void OnChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is AvionicsNumericValueView view)
        {
            view.Refresh();
        }
    }

    private void Refresh()
    {
        if (ValueDisplay is null || UnitDisplay is null)
        {
            return;
        }

        ValueDisplay.Text = string.IsNullOrWhiteSpace(Text) ? "—" : Text;
        ValueDisplay.FontSize = IsPrimary ? 28 : 16;
        ValueDisplay.FontWeight = IsPrimary
            ? Microsoft.UI.Text.FontWeights.SemiBold
            : Microsoft.UI.Text.FontWeights.Normal;

        var hasUnit = !string.IsNullOrWhiteSpace(Unit);
        UnitDisplay.Text = Unit ?? string.Empty;
        UnitDisplay.Visibility = hasUnit ? Visibility.Visible : Visibility.Collapsed;

        var brush = ThemeBrushResolver.TryGetBrush(this, AvionicsStateSemantics.ToAccentBrushKey(VisualState));
        if (brush is not null)
        {
            ValueDisplay.Foreground = brush;
            UnitDisplay.Foreground = ThemeBrushResolver.TryGetBrush(this, AvionicsTokenKeys.InkMutedBrush) ?? brush;
        }

        Opacity = AvionicsStateSemantics.ToOpacity(VisualState);
    }
}
