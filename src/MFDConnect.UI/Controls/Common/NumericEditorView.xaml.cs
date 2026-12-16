using MFDConnect.UI.Themes;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;

namespace MFDConnect.UI.Controls.Common;

/// <summary>
/// Shared numeric editor (LEFT/RIGHT field, UP/DOWN, VALIDATE/BACK). Presentation only — DPs + physical API.
/// </summary>
public sealed partial class NumericEditorView : UserControl
{
    public static readonly DependencyProperty LabelProperty =
        DependencyProperty.Register(nameof(Label), typeof(string), typeof(NumericEditorView),
            new PropertyMetadata(string.Empty, OnPresentationChanged));

    public static readonly DependencyProperty UnitProperty =
        DependencyProperty.Register(nameof(Unit), typeof(string), typeof(NumericEditorView),
            new PropertyMetadata(string.Empty, OnPresentationChanged));

    public static readonly DependencyProperty ValueProperty =
        DependencyProperty.Register(nameof(Value), typeof(double), typeof(NumericEditorView),
            new PropertyMetadata(0d, OnPresentationChanged));

    public static readonly DependencyProperty CommittedValueProperty =
        DependencyProperty.Register(nameof(CommittedValue), typeof(double), typeof(NumericEditorView),
            new PropertyMetadata(0d, OnPresentationChanged));

    public static readonly DependencyProperty MinimumProperty =
        DependencyProperty.Register(nameof(Minimum), typeof(double), typeof(NumericEditorView),
            new PropertyMetadata(0d, OnPresentationChanged));

    public static readonly DependencyProperty MaximumProperty =
        DependencyProperty.Register(nameof(Maximum), typeof(double), typeof(NumericEditorView),
            new PropertyMetadata(100d, OnPresentationChanged));

    public static readonly DependencyProperty CoarseStepProperty =
        DependencyProperty.Register(nameof(CoarseStep), typeof(double), typeof(NumericEditorView),
            new PropertyMetadata(10d, OnPresentationChanged));

    public static readonly DependencyProperty FineStepProperty =
        DependencyProperty.Register(nameof(FineStep), typeof(double), typeof(NumericEditorView),
            new PropertyMetadata(1d, OnPresentationChanged));

    public static readonly DependencyProperty ActiveFieldIndexProperty =
        DependencyProperty.Register(nameof(ActiveFieldIndex), typeof(int), typeof(NumericEditorView),
            new PropertyMetadata(0, OnPresentationChanged));

    public static readonly DependencyProperty FieldCountProperty =
        DependencyProperty.Register(nameof(FieldCount), typeof(int), typeof(NumericEditorView),
            new PropertyMetadata(1, OnPresentationChanged));

    public static readonly DependencyProperty EditModeProperty =
        DependencyProperty.Register(nameof(EditMode), typeof(NumericEditMode), typeof(NumericEditorView),
            new PropertyMetadata(NumericEditMode.CoarseFine, OnPresentationChanged));

    public static readonly DependencyProperty UseFineStepProperty =
        DependencyProperty.Register(nameof(UseFineStep), typeof(bool), typeof(NumericEditorView),
            new PropertyMetadata(false, OnPresentationChanged));

    public static readonly DependencyProperty IsEditingProperty =
        DependencyProperty.Register(nameof(IsEditing), typeof(bool), typeof(NumericEditorView),
            new PropertyMetadata(false, OnPresentationChanged));

    public static readonly DependencyProperty IsAvailableProperty =
        DependencyProperty.Register(nameof(IsAvailable), typeof(bool), typeof(NumericEditorView),
            new PropertyMetadata(true, OnPresentationChanged));

    public static readonly DependencyProperty UnavailableTextProperty =
        DependencyProperty.Register(nameof(UnavailableText), typeof(string), typeof(NumericEditorView),
            new PropertyMetadata(NumericEditorSemantics.DefaultUnavailableText, OnPresentationChanged));

    public static readonly DependencyProperty DisplayFormatProperty =
        DependencyProperty.Register(nameof(DisplayFormat), typeof(string), typeof(NumericEditorView),
            new PropertyMetadata(string.Empty, OnPresentationChanged));

    public NumericEditorView()
    {
        InitializeComponent();
        Loaded += (_, _) => RefreshPresentation();
    }

    public string Label
    {
        get => (string)GetValue(LabelProperty);
        set => SetValue(LabelProperty, value);
    }

    public string Unit
    {
        get => (string)GetValue(UnitProperty);
        set => SetValue(UnitProperty, value);
    }

    public double Value
    {
        get => (double)GetValue(ValueProperty);
        set => SetValue(ValueProperty, value);
    }

    public double CommittedValue
    {
        get => (double)GetValue(CommittedValueProperty);
        set => SetValue(CommittedValueProperty, value);
    }

    public double Minimum
    {
        get => (double)GetValue(MinimumProperty);
        set => SetValue(MinimumProperty, value);
    }

    public double Maximum
    {
        get => (double)GetValue(MaximumProperty);
        set => SetValue(MaximumProperty, value);
    }

    public double CoarseStep
    {
        get => (double)GetValue(CoarseStepProperty);
        set => SetValue(CoarseStepProperty, value);
    }

    public double FineStep
    {
        get => (double)GetValue(FineStepProperty);
        set => SetValue(FineStepProperty, value);
    }

    public int ActiveFieldIndex
    {
        get => (int)GetValue(ActiveFieldIndexProperty);
        set => SetValue(ActiveFieldIndexProperty, value);
    }

    public int FieldCount
    {
        get => (int)GetValue(FieldCountProperty);
        set => SetValue(FieldCountProperty, value);
    }

    public NumericEditMode EditMode
    {
        get => (NumericEditMode)GetValue(EditModeProperty);
        set => SetValue(EditModeProperty, value);
    }

    public bool UseFineStep
    {
        get => (bool)GetValue(UseFineStepProperty);
        set => SetValue(UseFineStepProperty, value);
    }

    public bool IsEditing
    {
        get => (bool)GetValue(IsEditingProperty);
        set => SetValue(IsEditingProperty, value);
    }

    public bool IsAvailable
    {
        get => (bool)GetValue(IsAvailableProperty);
        set => SetValue(IsAvailableProperty, value);
    }

    public string UnavailableText
    {
        get => (string)GetValue(UnavailableTextProperty);
        set => SetValue(UnavailableTextProperty, value);
    }

    public string DisplayFormat
    {
        get => (string)GetValue(DisplayFormatProperty);
        set => SetValue(DisplayFormatProperty, value);
    }

    /// <summary>LEFT — select previous field / digit group.</summary>
    public void MoveLeft()
    {
        if (!IsAvailable)
        {
            return;
        }

        ActiveFieldIndex = NumericEditorSemantics.MoveField(ActiveFieldIndex, Math.Max(1, FieldCount), -1);
        IsEditing = true;
    }

    /// <summary>RIGHT — select next field / digit group.</summary>
    public void MoveRight()
    {
        if (!IsAvailable)
        {
            return;
        }

        ActiveFieldIndex = NumericEditorSemantics.MoveField(ActiveFieldIndex, Math.Max(1, FieldCount), 1);
        IsEditing = true;
    }

    /// <summary>UP — increase active field.</summary>
    public void Increment() => Nudge(+1);

    /// <summary>DOWN — decrease active field.</summary>
    public void Decrement() => Nudge(-1);

    /// <summary>VALIDATE — commit draft when in range.</summary>
    public bool TryValidate()
    {
        if (!IsAvailable || !NumericEditorSemantics.CanCommit(Value, Minimum, Maximum))
        {
            return false;
        }

        CommittedValue = Value;
        IsEditing = false;
        return true;
    }

    /// <summary>BACK — restore committed value and leave edit.</summary>
    public void Cancel()
    {
        Value = CommittedValue;
        IsEditing = false;
    }

    private void Nudge(int direction)
    {
        if (!IsAvailable)
        {
            return;
        }

        IsEditing = true;
        Value = EditMode == NumericEditMode.DigitByDigit
            ? NumericEditorSemantics.ApplyDigitStep(Value, ActiveFieldIndex, direction, Minimum, Maximum)
            : NumericEditorSemantics.ApplyStep(
                Value,
                NumericEditorSemantics.ResolveStep(UseFineStep, CoarseStep, FineStep),
                direction,
                Minimum,
                Maximum);
    }

    private static void OnPresentationChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is NumericEditorView view)
        {
            view.RefreshPresentation();
        }
    }

    private void RefreshPresentation()
    {
        if (ValueText is null || LabelText is null || UnitText is null || ModeText is null
            || StateGlyphText is null || FieldHintText is null)
        {
            return;
        }

        LabelText.Text = Label ?? string.Empty;
        LabelText.Visibility = string.IsNullOrWhiteSpace(Label) ? Visibility.Collapsed : Visibility.Visible;

        var format = string.IsNullOrWhiteSpace(DisplayFormat) ? null : DisplayFormat;
        ValueText.Text = NumericEditorSemantics.FormatValue(Value, format, IsAvailable, UnavailableText);
        UnitText.Text = IsAvailable ? (Unit ?? string.Empty) : string.Empty;
        UnitText.Visibility = string.IsNullOrWhiteSpace(UnitText.Text) ? Visibility.Collapsed : Visibility.Visible;

        ModeText.Text = NumericEditorSemantics.ToModeLabel(EditMode, UseFineStep);
        StateGlyphText.Text = NumericEditorSemantics.ToStateGlyph(IsEditing);

        var fields = Math.Max(1, FieldCount);
        var field = NumericEditorSemantics.MoveField(ActiveFieldIndex, fields, 0);
        FieldHintText.Text = IsAvailable
            ? $"FLD {field + 1}/{fields}"
            : string.Empty;

        var brush = ThemeBrushResolver.TryGetBrush(this, NumericEditorSemantics.ToBrushKey(IsAvailable, IsEditing));
        if (brush is not null)
        {
            ValueText.Foreground = brush;
            StateGlyphText.Foreground = brush;
            if (RootBorder is not null && brush is SolidColorBrush solid)
            {
                RootBorder.BorderBrush = solid;
            }
        }
    }
}
