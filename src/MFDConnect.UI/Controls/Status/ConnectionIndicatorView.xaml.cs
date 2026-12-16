using MFDConnect.UI.Themes;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace MFDConnect.UI.Controls.Status;

/// <summary>
/// Connection state indicator (dot + label). Presentation only.
/// </summary>
public sealed partial class ConnectionIndicatorView : UserControl
{
    public static readonly DependencyProperty StateProperty =
        DependencyProperty.Register(
            nameof(State),
            typeof(ConnectionState),
            typeof(ConnectionIndicatorView),
            new PropertyMetadata(ConnectionState.Disconnected, OnPresentationChanged));

    public static readonly DependencyProperty TextProperty =
        DependencyProperty.Register(
            nameof(Text),
            typeof(string),
            typeof(ConnectionIndicatorView),
            new PropertyMetadata(string.Empty, OnPresentationChanged));

    public ConnectionIndicatorView()
    {
        InitializeComponent();
        Loaded += (_, _) => RefreshPresentation();
    }

    public ConnectionState State
    {
        get => (ConnectionState)GetValue(StateProperty);
        set => SetValue(StateProperty, value);
    }

    public string Text
    {
        get => (string)GetValue(TextProperty);
        set => SetValue(TextProperty, value);
    }

    private static void OnPresentationChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is ConnectionIndicatorView view)
        {
            view.RefreshPresentation();
        }
    }

    private void RefreshPresentation()
    {
        if (StateLabel is null || Dot is null)
        {
            return;
        }

        var status = StatusSemantics.ToStatusLevel(State);
        StateLabel.Text = string.IsNullOrWhiteSpace(Text)
            ? StatusSemantics.ToDisplayLabel(State)
            : Text;

        var brush = ThemeBrushResolver.GetBrush(
            this,
            StatusSemantics.ToBrushKey(status),
            ThemeTokenKeys.DisabledBrush);
        StateLabel.Foreground = brush;
        Dot.Fill = brush;
    }
}
