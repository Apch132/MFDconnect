using MFDConnect.UI.Controls.Status;
using MFDConnect.UI.Themes;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;

namespace MFDConnect.UI.Controls.Overlays;

/// <summary>
/// Blocking message surface — physical VALIDATE acknowledge. Presentation only.
/// </summary>
public sealed partial class BlockingMessageView : UserControl
{
    public static readonly DependencyProperty TitleProperty =
        DependencyProperty.Register(nameof(Title), typeof(string), typeof(BlockingMessageView),
            new PropertyMetadata(string.Empty, OnPresentationChanged));

    public static readonly DependencyProperty MessageProperty =
        DependencyProperty.Register(nameof(Message), typeof(string), typeof(BlockingMessageView),
            new PropertyMetadata(string.Empty, OnPresentationChanged));

    public static readonly DependencyProperty AcknowledgeLabelProperty =
        DependencyProperty.Register(nameof(AcknowledgeLabel), typeof(string), typeof(BlockingMessageView),
            new PropertyMetadata(string.Empty, OnPresentationChanged));

    public static readonly DependencyProperty SeverityProperty =
        DependencyProperty.Register(nameof(Severity), typeof(StatusLevel), typeof(BlockingMessageView),
            new PropertyMetadata(StatusLevel.Caution, OnPresentationChanged));

    public static readonly DependencyProperty IsOpenProperty =
        DependencyProperty.Register(nameof(IsOpen), typeof(bool), typeof(BlockingMessageView),
            new PropertyMetadata(true, OnPresentationChanged));

    public BlockingMessageView()
    {
        InitializeComponent();
        Loaded += (_, _) => RefreshPresentation();
    }

    public string Title
    {
        get => (string)GetValue(TitleProperty);
        set => SetValue(TitleProperty, value);
    }

    public string Message
    {
        get => (string)GetValue(MessageProperty);
        set => SetValue(MessageProperty, value);
    }

    public string AcknowledgeLabel
    {
        get => (string)GetValue(AcknowledgeLabelProperty);
        set => SetValue(AcknowledgeLabelProperty, value);
    }

    public StatusLevel Severity
    {
        get => (StatusLevel)GetValue(SeverityProperty);
        set => SetValue(SeverityProperty, value);
    }

    public bool IsOpen
    {
        get => (bool)GetValue(IsOpenProperty);
        set => SetValue(IsOpenProperty, value);
    }

    /// <summary>VALIDATE — dismiss the blocking message.</summary>
    public void Acknowledge()
    {
        if (!IsOpen)
        {
            return;
        }

        IsOpen = false;
    }

    public void Reset() => IsOpen = true;

    private static void OnPresentationChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is BlockingMessageView view)
        {
            view.RefreshPresentation();
        }
    }

    private void RefreshPresentation()
    {
        if (TitleText is null || MessageText is null || AcknowledgeText is null || GlyphText is null)
        {
            return;
        }

        Visibility = IsOpen ? Visibility.Visible : Visibility.Collapsed;
        TitleText.Text = OverlaySemantics.ResolveBlockingTitle(Title);
        MessageText.Text = Message ?? string.Empty;
        AcknowledgeText.Text = OverlaySemantics.ResolveAcknowledgeLabel(AcknowledgeLabel);
        GlyphText.Text = StatusSemantics.ToGlyph(Severity);

        var brush = ThemeBrushResolver.TryGetBrush(this, OverlaySemantics.ToBlockingBrushKey(Severity));
        if (brush is not null)
        {
            TitleText.Foreground = brush;
            GlyphText.Foreground = brush;
            AcknowledgeText.Foreground = brush;
            if (RootBorder is not null && brush is SolidColorBrush solid)
            {
                RootBorder.BorderBrush = solid;
            }
        }
    }
}
