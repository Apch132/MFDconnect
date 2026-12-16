using MFDConnect.UI.Themes;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;

namespace MFDConnect.UI.Controls.Common;

/// <summary>
/// Destructive / significant confirmation — physical VALIDATE / BACK only. Presentation only.
/// </summary>
public sealed partial class ConfirmationDialogView : UserControl
{
    public static readonly DependencyProperty TitleProperty =
        DependencyProperty.Register(nameof(Title), typeof(string), typeof(ConfirmationDialogView),
            new PropertyMetadata(string.Empty, OnPresentationChanged));

    public static readonly DependencyProperty MessageProperty =
        DependencyProperty.Register(nameof(Message), typeof(string), typeof(ConfirmationDialogView),
            new PropertyMetadata(string.Empty, OnPresentationChanged));

    public static readonly DependencyProperty ConfirmLabelProperty =
        DependencyProperty.Register(nameof(ConfirmLabel), typeof(string), typeof(ConfirmationDialogView),
            new PropertyMetadata(string.Empty, OnPresentationChanged));

    public static readonly DependencyProperty CancelLabelProperty =
        DependencyProperty.Register(nameof(CancelLabel), typeof(string), typeof(ConfirmationDialogView),
            new PropertyMetadata(string.Empty, OnPresentationChanged));

    public static readonly DependencyProperty IsDestructiveProperty =
        DependencyProperty.Register(nameof(IsDestructive), typeof(bool), typeof(ConfirmationDialogView),
            new PropertyMetadata(false, OnPresentationChanged));

    public static readonly DependencyProperty IsOpenProperty =
        DependencyProperty.Register(nameof(IsOpen), typeof(bool), typeof(ConfirmationDialogView),
            new PropertyMetadata(true, OnPresentationChanged));

    public static readonly DependencyProperty OutcomeProperty =
        DependencyProperty.Register(nameof(Outcome), typeof(ConfirmationOutcome), typeof(ConfirmationDialogView),
            new PropertyMetadata(ConfirmationOutcome.None, OnPresentationChanged));

    public ConfirmationDialogView()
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

    public string ConfirmLabel
    {
        get => (string)GetValue(ConfirmLabelProperty);
        set => SetValue(ConfirmLabelProperty, value);
    }

    public string CancelLabel
    {
        get => (string)GetValue(CancelLabelProperty);
        set => SetValue(CancelLabelProperty, value);
    }

    public bool IsDestructive
    {
        get => (bool)GetValue(IsDestructiveProperty);
        set => SetValue(IsDestructiveProperty, value);
    }

    public bool IsOpen
    {
        get => (bool)GetValue(IsOpenProperty);
        set => SetValue(IsOpenProperty, value);
    }

    public ConfirmationOutcome Outcome
    {
        get => (ConfirmationOutcome)GetValue(OutcomeProperty);
        set => SetValue(OutcomeProperty, value);
    }

    /// <summary>VALIDATE — confirm action.</summary>
    public void Confirm()
    {
        if (!IsOpen)
        {
            return;
        }

        Outcome = ConfirmationSemantics.ApplyConfirm(Outcome);
        IsOpen = false;
    }

    /// <summary>BACK — cancel action.</summary>
    public void Cancel()
    {
        if (!IsOpen)
        {
            return;
        }

        Outcome = ConfirmationSemantics.ApplyCancel(Outcome);
        IsOpen = false;
    }

    public void Reset()
    {
        Outcome = ConfirmationOutcome.None;
        IsOpen = true;
    }

    private static void OnPresentationChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is ConfirmationDialogView view)
        {
            view.RefreshPresentation();
        }
    }

    private void RefreshPresentation()
    {
        if (TitleText is null || MessageText is null || ConfirmLabelText is null || CancelLabelText is null
            || ConfirmGlyphText is null || CancelGlyphText is null || OutcomeText is null)
        {
            return;
        }

        Visibility = IsOpen ? Visibility.Visible : Visibility.Collapsed;

        TitleText.Text = Title ?? string.Empty;
        MessageText.Text = Message ?? string.Empty;
        ConfirmLabelText.Text = ConfirmationSemantics.ResolveConfirmLabel(IsDestructive, ConfirmLabel);
        CancelLabelText.Text = ConfirmationSemantics.ResolveCancelLabel(CancelLabel);
        ConfirmGlyphText.Text = ConfirmationSemantics.ConfirmGlyph;
        CancelGlyphText.Text = ConfirmationSemantics.CancelGlyph;
        OutcomeText.Text = Outcome == ConfirmationOutcome.None
            ? string.Empty
            : Outcome.ToString().ToUpperInvariant();

        var confirmBrush = ThemeBrushResolver.TryGetBrush(this, ConfirmationSemantics.ToConfirmBrushKey(IsDestructive));
        if (confirmBrush is not null)
        {
            ConfirmLabelText.Foreground = confirmBrush;
            ConfirmGlyphText.Foreground = confirmBrush;
            if (RootBorder is not null && confirmBrush is SolidColorBrush solid && IsDestructive)
            {
                RootBorder.BorderBrush = solid;
            }
        }

        var cancelBrush = ThemeBrushResolver.TryGetBrush(this, ConfirmationSemantics.ToCancelBrushKey());
        if (cancelBrush is not null)
        {
            CancelLabelText.Foreground = cancelBrush;
            CancelGlyphText.Foreground = cancelBrush;
        }
    }
}
