using MFDConnect.UI.Themes;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;

namespace MFDConnect.UI.Controls.Indicators;

/// <summary>
/// Mode text pill (not color-only). Presentation only — mode string injected.
/// </summary>
public sealed partial class ModeIndicatorView : UserControl
{
    public static readonly DependencyProperty ModeProperty =
        DependencyProperty.Register(
            nameof(Mode),
            typeof(string),
            typeof(ModeIndicatorView),
            new PropertyMetadata(string.Empty, OnPresentationChanged));

    public static readonly DependencyProperty LabelProperty =
        DependencyProperty.Register(
            nameof(Label),
            typeof(string),
            typeof(ModeIndicatorView),
            new PropertyMetadata(string.Empty, OnPresentationChanged));

    public static readonly DependencyProperty IsAvailableProperty =
        DependencyProperty.Register(
            nameof(IsAvailable),
            typeof(bool),
            typeof(ModeIndicatorView),
            new PropertyMetadata(true, OnPresentationChanged));

    public static readonly DependencyProperty ShowLabelProperty =
        DependencyProperty.Register(
            nameof(ShowLabel),
            typeof(bool),
            typeof(ModeIndicatorView),
            new PropertyMetadata(true, OnPresentationChanged));

    public ModeIndicatorView()
    {
        InitializeComponent();
        Loaded += (_, _) => RefreshPresentation();
    }

    public string Mode
    {
        get => (string)GetValue(ModeProperty);
        set => SetValue(ModeProperty, value);
    }

    public string Label
    {
        get => (string)GetValue(LabelProperty);
        set => SetValue(LabelProperty, value);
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
        if (d is ModeIndicatorView view)
        {
            view.RefreshPresentation();
        }
    }

    private void RefreshPresentation()
    {
        if (ModeText is null || LabelText is null)
        {
            return;
        }

        LabelText.Text = Label ?? string.Empty;
        LabelText.Visibility = ShowLabel && !string.IsNullOrWhiteSpace(Label)
            ? Visibility.Visible
            : Visibility.Collapsed;

        ModeText.Text = FlagSemantics.ResolveModeText(Mode, IsAvailable);

        var brushKey = IsAvailable ? ThemeTokenKeys.CyanBrush : ThemeTokenKeys.DisabledBrush;
        var brush = ThemeBrushResolver.TryGetBrush(this, brushKey) ?? ModeText.Foreground;
        ModeText.Foreground = brush;
        if (RootBorder is not null && brush is SolidColorBrush solid)
        {
            RootBorder.BorderBrush = solid;
        }
    }
}
