using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Markup;

namespace MFDConnect.UI.Controls.Overlays;

/// <summary>
/// Dimmed host for confirmation / blocking prompts. Presentation only — ContentProperty = Body.
/// </summary>
[ContentProperty(Name = nameof(Body))]
public sealed partial class ModalOverlayHost : UserControl
{
    public static readonly DependencyProperty BodyProperty =
        DependencyProperty.Register(nameof(Body), typeof(object), typeof(ModalOverlayHost),
            new PropertyMetadata(null, OnPresentationChanged));

    public static readonly DependencyProperty IsOpenProperty =
        DependencyProperty.Register(nameof(IsOpen), typeof(bool), typeof(ModalOverlayHost),
            new PropertyMetadata(false, OnPresentationChanged));

    public static readonly DependencyProperty DimOpacityProperty =
        DependencyProperty.Register(nameof(DimOpacity), typeof(double), typeof(ModalOverlayHost),
            new PropertyMetadata(OverlaySemantics.DefaultDimOpacity, OnPresentationChanged));

    public ModalOverlayHost()
    {
        InitializeComponent();
        Loaded += (_, _) => RefreshPresentation();
    }

    public object? Body
    {
        get => GetValue(BodyProperty);
        set => SetValue(BodyProperty, value);
    }

    public bool IsOpen
    {
        get => (bool)GetValue(IsOpenProperty);
        set => SetValue(IsOpenProperty, value);
    }

    public double DimOpacity
    {
        get => (double)GetValue(DimOpacityProperty);
        set => SetValue(DimOpacityProperty, value);
    }

    public void Open() => IsOpen = true;

    public void Close() => IsOpen = false;

    private static void OnPresentationChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is ModalOverlayHost view)
        {
            view.RefreshPresentation();
        }
    }

    private void RefreshPresentation()
    {
        if (RootGrid is null || DimLayer is null || BodyPresenter is null || ContentHost is null)
        {
            return;
        }

        Visibility = IsOpen ? Visibility.Visible : Visibility.Collapsed;
        BodyPresenter.Content = Body;
        DimLayer.Opacity = OverlaySemantics.ClampDimOpacity(DimOpacity);
    }
}
