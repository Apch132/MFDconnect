using MFDConnect.UI.Themes;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace MFDConnect.UI.Controls.Common;

/// <summary>
/// Compact action prompt (VALIDATE / BACK). Presentation only — physical-button operable.
/// </summary>
public sealed partial class ActionPromptView : UserControl
{
    public static readonly DependencyProperty PromptTextProperty =
        DependencyProperty.Register(nameof(PromptText), typeof(string), typeof(ActionPromptView),
            new PropertyMetadata(string.Empty, OnPresentationChanged));

    public static readonly DependencyProperty PrimaryLabelProperty =
        DependencyProperty.Register(nameof(PrimaryLabel), typeof(string), typeof(ActionPromptView),
            new PropertyMetadata(string.Empty, OnPresentationChanged));

    public static readonly DependencyProperty SecondaryLabelProperty =
        DependencyProperty.Register(nameof(SecondaryLabel), typeof(string), typeof(ActionPromptView),
            new PropertyMetadata(string.Empty, OnPresentationChanged));

    public static readonly DependencyProperty IsPrimaryDestructiveProperty =
        DependencyProperty.Register(nameof(IsPrimaryDestructive), typeof(bool), typeof(ActionPromptView),
            new PropertyMetadata(false, OnPresentationChanged));

    public static readonly DependencyProperty IsOpenProperty =
        DependencyProperty.Register(nameof(IsOpen), typeof(bool), typeof(ActionPromptView),
            new PropertyMetadata(true, OnPresentationChanged));

    public static readonly DependencyProperty OutcomeProperty =
        DependencyProperty.Register(nameof(Outcome), typeof(ConfirmationOutcome), typeof(ActionPromptView),
            new PropertyMetadata(ConfirmationOutcome.None, OnPresentationChanged));

    public ActionPromptView()
    {
        InitializeComponent();
        Loaded += (_, _) => RefreshPresentation();
    }

    public string PromptText
    {
        get => (string)GetValue(PromptTextProperty);
        set => SetValue(PromptTextProperty, value);
    }

    public string PrimaryLabel
    {
        get => (string)GetValue(PrimaryLabelProperty);
        set => SetValue(PrimaryLabelProperty, value);
    }

    public string SecondaryLabel
    {
        get => (string)GetValue(SecondaryLabelProperty);
        set => SetValue(SecondaryLabelProperty, value);
    }

    public bool IsPrimaryDestructive
    {
        get => (bool)GetValue(IsPrimaryDestructiveProperty);
        set => SetValue(IsPrimaryDestructiveProperty, value);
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

    public void Confirm()
    {
        if (!IsOpen)
        {
            return;
        }

        Outcome = ConfirmationSemantics.ApplyConfirm(Outcome);
        IsOpen = false;
    }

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
        if (d is ActionPromptView view)
        {
            view.RefreshPresentation();
        }
    }

    private void RefreshPresentation()
    {
        if (PromptTextBlock is null || PrimaryLabelText is null || SecondaryLabelText is null || OutcomeText is null)
        {
            return;
        }

        Visibility = IsOpen ? Visibility.Visible : Visibility.Collapsed;

        PromptTextBlock.Text = PromptText ?? string.Empty;
        PrimaryLabelText.Text = ConfirmationSemantics.ResolveConfirmLabel(IsPrimaryDestructive, PrimaryLabel);
        SecondaryLabelText.Text = ConfirmationSemantics.ResolveCancelLabel(SecondaryLabel);
        OutcomeText.Text = Outcome == ConfirmationOutcome.None
            ? string.Empty
            : Outcome.ToString().ToUpperInvariant();

        var primaryBrush = ThemeBrushResolver.TryGetBrush(
            this,
            ConfirmationSemantics.ToConfirmBrushKey(IsPrimaryDestructive));
        if (primaryBrush is not null)
        {
            PrimaryLabelText.Foreground = primaryBrush;
        }

        var secondaryBrush = ThemeBrushResolver.TryGetBrush(this, ConfirmationSemantics.ToCancelBrushKey());
        if (secondaryBrush is not null)
        {
            SecondaryLabelText.Foreground = secondaryBrush;
        }
    }
}
