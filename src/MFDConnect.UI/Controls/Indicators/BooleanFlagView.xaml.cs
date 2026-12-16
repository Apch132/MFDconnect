using MFDConnect.UI.Themes;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace MFDConnect.UI.Controls.Indicators;

/// <summary>
/// Simple boolean ON/OFF flag with caption. Presentation only.
/// </summary>
public sealed partial class BooleanFlagView : UserControl
{
    public static readonly DependencyProperty IsActiveProperty =
        DependencyProperty.Register(
            nameof(IsActive),
            typeof(bool),
            typeof(BooleanFlagView),
            new PropertyMetadata(false, OnPresentationChanged));

    public static readonly DependencyProperty LabelProperty =
        DependencyProperty.Register(
            nameof(Label),
            typeof(string),
            typeof(BooleanFlagView),
            new PropertyMetadata(string.Empty, OnPresentationChanged));

    public static readonly DependencyProperty ActiveTextProperty =
        DependencyProperty.Register(
            nameof(ActiveText),
            typeof(string),
            typeof(BooleanFlagView),
            new PropertyMetadata("ON", OnPresentationChanged));

    public static readonly DependencyProperty InactiveTextProperty =
        DependencyProperty.Register(
            nameof(InactiveText),
            typeof(string),
            typeof(BooleanFlagView),
            new PropertyMetadata("OFF", OnPresentationChanged));

    public static readonly DependencyProperty IsAvailableProperty =
        DependencyProperty.Register(
            nameof(IsAvailable),
            typeof(bool),
            typeof(BooleanFlagView),
            new PropertyMetadata(true, OnPresentationChanged));

    public static readonly DependencyProperty ShowLabelProperty =
        DependencyProperty.Register(
            nameof(ShowLabel),
            typeof(bool),
            typeof(BooleanFlagView),
            new PropertyMetadata(true, OnPresentationChanged));

    public BooleanFlagView()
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

    public bool IsAvailable
    {
        get => (bool)GetValue(IsAvailableProperty);
        set => SetValue(IsAvailableProperty, value);
    }

    public bool ShowLabel
    {
        get => (bool)GetValue(ShowLabelProperty);
        set => SetValue(ShowLabelProperty, value);
    }

    private static void OnPresentationChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is BooleanFlagView view)
        {
            view.RefreshPresentation();
        }
    }

    private void RefreshPresentation()
    {
        if (StateText is null || LabelText is null || Marker is null)
        {
            return;
        }

        LabelText.Text = Label ?? string.Empty;
        LabelText.Visibility = ShowLabel && !string.IsNullOrWhiteSpace(Label)
            ? Visibility.Visible
            : Visibility.Collapsed;

        StateText.Text = IsAvailable
            ? FlagSemantics.ToDisplayLabel(IsActive, ActiveText, InactiveText)
            : "UNAVAILABLE";

        var brushKey = FlagSemantics.ToBrushKey(IsActive && IsAvailable, IsAvailable);
        var brush = ThemeBrushResolver.GetBrush(this, brushKey, ThemeTokenKeys.DisabledBrush);
        StateText.Foreground = brush;
        Marker.Background = brush;
    }
}
