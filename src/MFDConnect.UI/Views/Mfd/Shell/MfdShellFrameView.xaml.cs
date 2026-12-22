using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using MFDConnect.Shared.Models.Builder;
using MFDConnect.Shared.Models.Mfd;
using MFDConnect.UI.Controls.Overlays;

namespace MFDConnect.UI.Views.Mfd.Shell;

/// <summary>
/// Permanent MFD shell frame (016.1): page content zone, OSB label slots,
/// avionics overlay host, and alert rail. No developer chrome.
/// </summary>
public sealed partial class MfdShellFrameView : UserControl
{
    public MfdShellFrameView()
    {
        InitializeComponent();
    }

    public static readonly DependencyProperty PageContentProperty =
        DependencyProperty.Register(
            nameof(PageContent),
            typeof(UIElement),
            typeof(MfdShellFrameView),
            new PropertyMetadata(null, OnPageContentChanged));

    /// <summary>Main page content (typically the workspace <see cref="Frame"/>).</summary>
    public UIElement? PageContent
    {
        get => (UIElement?)GetValue(PageContentProperty);
        set => SetValue(PageContentProperty, value);
    }

    /// <summary>Shell-level modal overlay host (avionics overlays).</summary>
    public ModalOverlayHost AvionicsOverlay => OverlayHost;

    /// <summary>Permanent alert rail host — add/remove children; no fake alerts by default.</summary>
    public Panel AlertRail => AlertHost;

    /// <summary>
    /// When true, OSB strips collapse so page content fills the full 768×768 (HUD root).
    /// Labels remain suppressed; hardware navigation is unaffected.
    /// </summary>
    public void SetFullBleedContent(bool fullBleed)
    {
        if (fullBleed)
        {
            SetMapUnderChrome(false);
        }

        TopStripRow.Height = new GridLength(fullBleed ? 0 : MfdOsbLabelPresentation.TopExtent);
        BottomStripRow.Height = new GridLength(fullBleed ? 0 : MfdOsbLabelPresentation.BottomExtent);
        LeftStripCol.Width = new GridLength(fullBleed ? 0 : MfdOsbLabelPresentation.LeftExtent);
        RightStripCol.Width = new GridLength(fullBleed ? 0 : MfdOsbLabelPresentation.RightExtent);
        TopOsbStrip.Visibility = fullBleed ? Visibility.Collapsed : Visibility.Visible;
        LeftOsbStrip.Visibility = fullBleed ? Visibility.Collapsed : Visibility.Visible;
        RightOsbStrip.Visibility = fullBleed ? Visibility.Collapsed : Visibility.Visible;
        BottomOsbStrip.Visibility = fullBleed ? Visibility.Collapsed : Visibility.Visible;
        if (fullBleed)
        {
            ClearOsbSurface();
        }
    }

    /// <summary>
    /// 016.6 — MAP under OSB: content spans the full 768×768 while OSB label strips
    /// remain visible overlays (map readable underneath). Not HUD full-bleed.
    /// </summary>
    public void SetMapUnderChrome(bool enabled)
    {
        if (enabled)
        {
            TopStripRow.Height = new GridLength(MfdOsbLabelPresentation.TopExtent);
            BottomStripRow.Height = new GridLength(MfdOsbLabelPresentation.BottomExtent);
            LeftStripCol.Width = new GridLength(MfdOsbLabelPresentation.LeftExtent);
            RightStripCol.Width = new GridLength(MfdOsbLabelPresentation.RightExtent);
            TopOsbStrip.Visibility = Visibility.Visible;
            LeftOsbStrip.Visibility = Visibility.Visible;
            RightOsbStrip.Visibility = Visibility.Visible;
            BottomOsbStrip.Visibility = Visibility.Visible;
            Grid.SetRow(ContentZone, 0);
            Grid.SetRowSpan(ContentZone, 3);
            Grid.SetColumn(ContentZone, 0);
            Grid.SetColumnSpan(ContentZone, 3);
            Canvas.SetZIndex(ContentZone, 0);
            Canvas.SetZIndex(TopOsbStrip, 10);
            Canvas.SetZIndex(LeftOsbStrip, 10);
            Canvas.SetZIndex(RightOsbStrip, 10);
            Canvas.SetZIndex(BottomOsbStrip, 10);
            TopOsbStrip.SetReadableOverlay(true);
            LeftOsbStrip.SetReadableOverlay(true);
            RightOsbStrip.SetReadableOverlay(true);
            BottomOsbStrip.SetReadableOverlay(true);
        }
        else
        {
            Grid.SetRow(ContentZone, 1);
            Grid.SetRowSpan(ContentZone, 1);
            Grid.SetColumn(ContentZone, 1);
            Grid.SetColumnSpan(ContentZone, 1);
            Canvas.SetZIndex(ContentZone, 0);
            Canvas.SetZIndex(TopOsbStrip, 0);
            Canvas.SetZIndex(LeftOsbStrip, 0);
            Canvas.SetZIndex(RightOsbStrip, 0);
            Canvas.SetZIndex(BottomOsbStrip, 0);
            TopOsbStrip.SetReadableOverlay(false);
            LeftOsbStrip.SetReadableOverlay(false);
            RightOsbStrip.SetReadableOverlay(false);
            BottomOsbStrip.SetReadableOverlay(false);
        }
    }

    /// <summary>Binds Builder-projected OSB surface labels to edge strips.</summary>
    public void ApplyOsbSurface(BuilderRuntimeOsbSurface surface)
    {
        ArgumentNullException.ThrowIfNull(surface);
        var slots = surface.Slots;
        TopOsbStrip.ApplySlots(slots);
        LeftOsbStrip.ApplySlots(slots);
        RightOsbStrip.ApplySlots(slots);
        BottomOsbStrip.ApplySlots(slots);
    }

    internal void ApplyCivilOsbSurface(BuilderRuntimeOsbSurface surface,
        Func<BuilderRuntimeOsbView,(bool Available,bool Selected)> stateFor)
    {
        var slots=surface.Slots;
        TopOsbStrip.ApplyCivilSlots(slots,stateFor);
        LeftOsbStrip.ApplyCivilSlots(slots,stateFor);
        RightOsbStrip.ApplyCivilSlots(slots,stateFor);
        BottomOsbStrip.ApplyCivilSlots(slots,stateFor);
    }

    /// <summary>Software contrast, dimming and symbol intensity; no page reload or HUD edits.</summary>
    public void ApplyDisplayState(MfdDisplayState state, MfdPageKey page)
    {
        ContrastVeil.Opacity = state.ContrastVeilOpacity;
        DisplayDimmer.Opacity = state.DimmerOpacity;
        var symbols = state.SymbolOpacity;
        TopOsbStrip.Opacity = LeftOsbStrip.Opacity = RightOsbStrip.Opacity = BottomOsbStrip.Opacity = symbols;
        // MAP symbols are adjusted by the map bridge. HUD symbology remains frozen.
        PageHost.Opacity = page is MfdPageKey.Map or MfdPageKey.Hud ? 1.0 : symbols;
    }

    public void ClearOsbSurface()
    {
        TopOsbStrip.ClearSlots();
        LeftOsbStrip.ClearSlots();
        RightOsbStrip.ClearSlots();
        BottomOsbStrip.ClearSlots();
    }

    private static void OnPageContentChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is MfdShellFrameView frame && frame.PageHost is not null)
        {
            frame.PageHost.Content = e.NewValue;
        }
    }
}
