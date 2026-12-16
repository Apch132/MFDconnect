using MFDConnect.UI.Themes;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace MFDConnect.UI.Controls.Status;

/// <summary>
/// Discrete ON/OFF (or custom) state indicator with caption. Presentation only.
/// </summary>
public sealed partial class StateIndicatorView : UserControl
{
    public static readonly DependencyProperty IsActiveProperty =
        DependencyProperty.Register(
            nameof(IsActive),
            typeof(bool),
            typeof(StateIndicatorView),
            new PropertyMetadata(false, OnPresentationChanged));

    public static readonly DependencyProperty LabelProperty =
        DependencyProperty.Register(
            nameof(Label),
            typeof(string),
            typeof(StateIndicatorView),
            new PropertyMetadata(string.Empty, OnPresentationChanged));

    public static readonly DependencyProperty ActiveTextProperty =
        DependencyProperty.Register(
            nameof(ActiveText),
            typeof(string),
            typeof(StateIndicatorView),
            new PropertyMetadata("ON", OnPresentationChanged));

    public static readonly DependencyProperty InactiveTextProperty =
        DependencyProperty.Register(
            nameof(InactiveText),
            typeof(string),
            typeof(StateIndicatorView),
            new PropertyMetadata("OFF", OnPresentationChanged));

    public StateIndicatorView()
    {
        InitializeComponent();
        Loaded += (_, _) => RefreshPresentation();
    }

    public bool IsActive
    {
        get => (bool)GetValue(IsActiveProperty);
        set => SetValue(IsActiveProperty, value);
    }

    public string Label
    {
        get => (string)GetValue(LabelProperty);
        set => SetValue(LabelProperty, value);
    }

    public string ActiveText
    {
        get => (string)GetValue(ActiveTextProperty);
        set => SetValue(ActiveTextProperty, value);
    }

    public string InactiveText
    {
        get => (string)GetValue(InactiveTextProperty);
        set => SetValue(InactiveTextProperty, value);
    }

    private static void OnPresentationChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is StateIndicatorView view)
        {
            view.RefreshPresentation();
        }
    }

    private void RefreshPresentation()
    {
        if (StateText is null || CaptionText is null || Marker is null)
        {
            return;
        }

        CaptionText.Text = Label ?? string.Empty;
        CaptionText.Visibility = string.IsNullOrWhiteSpace(Label)
            ? Visibility.Collapsed
            : Visibility.Visible;

        StateText.Text = IsActive ? ActiveText : InactiveText;
        var brushKey = IsActive ? ThemeTokenKeys.OkBrush : ThemeTokenKeys.DisabledBrush;
        var brush = ThemeBrushResolver.GetBrush(this, brushKey, ThemeTokenKeys.DisabledBrush);
        StateText.Foreground = brush;
        Marker.Background = brush;
    }
}
