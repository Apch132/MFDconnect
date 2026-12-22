using MFDConnect.Shared.Models.LayoutBuilder;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using MFDConnect.Shared.Models.Builder;

namespace MFDConnect.UI.Views.Mfd.Shell;

/// <summary>
/// Permanent OSB label strip for one bezel edge (9 fixed slots).
/// Labels are presentation-only — not touch targets. Physical navigation stays on hardware.
/// </summary>
public sealed partial class MfdOsbLabelStripView : UserControl
{
    public const int SlotCount = 9;

    private readonly TextBlock[] _labels = new TextBlock[SlotCount];
    private readonly Border[] _labelHosts = new Border[SlotCount];
    private BuilderOsbEdge _edge = BuilderOsbEdge.Left;
    private bool _built;
    private bool _readableOverlay;
    private CivilOsbPresentation? _civilPresentation;
    private readonly Border[] _civilHosts = new Border[SlotCount];
    private readonly TextBlock[] _civilLabels = new TextBlock[SlotCount];

    public MfdOsbLabelStripView()
    {
        InitializeComponent();
        Loaded += OnLoaded;
        CivilCanvas.SizeChanged += (_, _) => LayoutCivilSlots();
    }

    public static readonly DependencyProperty EdgeProperty =
        DependencyProperty.Register(
            nameof(Edge),
            typeof(BuilderOsbEdge),
            typeof(MfdOsbLabelStripView),
            new PropertyMetadata(BuilderOsbEdge.Left, OnEdgeChanged));

    public BuilderOsbEdge Edge
    {
        get => (BuilderOsbEdge)GetValue(EdgeProperty);
        set => SetValue(EdgeProperty, value);
    }

    /// <summary>Applies projected OSB slots for this edge. Empty/missing indices clear the label.</summary>
    public void ApplySlots(IReadOnlyList<BuilderRuntimeOsbView> slots)
    {
        CivilCanvas.Visibility = Visibility.Collapsed;
        SlotsGrid.Visibility = Visibility.Visible;
        EnsureBuilt();
        ArgumentNullException.ThrowIfNull(slots);

        var byIndex = new string?[SlotCount + 1];
        var available = new bool[SlotCount + 1];
        for (var i = 1; i <= SlotCount; i++)
        {
            available[i] = true;
        }

        foreach (var slot in slots)
        {
            if (slot.Edge != _edge || slot.Index < 1 || slot.Index > SlotCount)
            {
                continue;
            }

            if (!slot.IsVisible)
            {
                byIndex[slot.Index] = null;
                continue;
            }

            var label = string.IsNullOrWhiteSpace(slot.ActionLabel) ? slot.Title : slot.ActionLabel!;
            byIndex[slot.Index] = string.IsNullOrWhiteSpace(label)
                ? null
                : label.Trim().ToUpperInvariant();
            available[slot.Index] = slot.IsAvailable && slot.IsEnabled;
        }

        var activeBrush = ResolveBrush("MfdPhosphorBrush");
        var mutedBrush = ResolveBrush("MfdInkMutedBrush");

        for (var i = 0; i < SlotCount; i++)
        {
            var index = i + 1;
            var text = byIndex[index];
            _labels[i].Text = text ?? string.Empty;
            _labels[i].Opacity = string.IsNullOrEmpty(text) ? 0 : 1;
            _labels[i].Foreground = available[index] ? activeBrush : mutedBrush;
        }
    }

    // CIV uses an independent presentation on the same physical axes. The MIL
    // tracks and brushes below remain untouched, including on a mode switch.
    internal void ApplyCivilSlots(IReadOnlyList<BuilderRuntimeOsbView> slots,
        Func<BuilderRuntimeOsbView,(bool Available,bool Selected)> stateFor)
    {
        SlotsGrid.Visibility = Visibility.Collapsed;
        CivilCanvas.Visibility = Visibility.Visible;
        _civilPresentation ??= new CivilOsbPresentation();
        for (int i=0; i<SlotCount; i++)
        {
            if (_civilHosts[i] is null)
            {
                var (host,label)=CivilOsbPresentation.Create();
                _civilHosts[i]=host;
                _civilLabels[i]=label;
                CivilCanvas.Children.Add(host);
            }
            var slot=slots.LastOrDefault(s=>s.Edge==_edge && s.Index==i+1);
            var text=slot is { IsVisible:true }
                ? (string.IsNullOrWhiteSpace(slot.ActionLabel) ? slot.Title : slot.ActionLabel!)
                : string.Empty;
            _civilLabels[i].Text=text.Trim().ToUpperInvariant();
            _civilHosts[i].Visibility=string.IsNullOrWhiteSpace(text) ? Visibility.Collapsed : Visibility.Visible;
            if (slot is null || _civilHosts[i].Visibility!=Visibility.Visible) continue;
            var state=stateFor(slot);
            _civilPresentation.Apply(_civilHosts[i],_civilLabels[i],
                slot.IsEnabled && slot.IsAvailable && state.Available,state.Selected);
        }
        LayoutCivilSlots();
    }

    private void LayoutCivilSlots()
    {
        if (CivilCanvas.Visibility!=Visibility.Visible || CivilCanvas.ActualWidth<=0 || CivilCanvas.ActualHeight<=0)
            return;
        bool horizontal=_edge is BuilderOsbEdge.Top or BuilderOsbEdge.Bottom;
        var axes=Enumerable.Range(0,SlotCount)
            .Where(i=>_civilHosts[i]?.Visibility==Visibility.Visible)
            .Select(i=>(Index:i,Axis:MfdBezelGeometry.At(_edge,i+1).Axis)).ToArray();
        foreach (var item in axes)
        {
            var host=_civilHosts[item.Index];
            double gap=axes.Where(a=>a.Index!=item.Index)
                .Select(a=>Math.Abs(a.Axis-item.Axis)).DefaultIfEmpty(double.PositiveInfinity).Min();
            var scale=(horizontal ? CivilCanvas.ActualWidth : CivilCanvas.ActualHeight)/MfdBezelGeometry.Pixels;
            var size=CivilOsbPresentation.Size(horizontal,gap*scale);
            host.Width=size.Width;
            host.Height=size.Height;
            // Keep each physical axis even when the owner assigns adjacent interleaved keys.
            double centerX=horizontal ? item.Axis*CivilCanvas.ActualWidth/MfdBezelGeometry.Pixels
                : _edge==BuilderOsbEdge.Left ? 34 : CivilCanvas.ActualWidth-34;
            double centerY=!horizontal ? item.Axis*CivilCanvas.ActualHeight/MfdBezelGeometry.Pixels
                : _edge==BuilderOsbEdge.Top ? 15 : CivilCanvas.ActualHeight-16;
            Canvas.SetLeft(host,centerX-size.Width/2);
            Canvas.SetTop(host,centerY-size.Height/2);
        }
    }

    public void ClearSlots() => ApplySlots(Array.Empty<BuilderRuntimeOsbView>());

    /// <summary>
    /// Minimal local black behind labels for readability over MAP (016.6).
    /// Does not change slot geometry or alignment.
    /// </summary>
    public void SetReadableOverlay(bool enabled)
    {
        _readableOverlay = enabled;
        if (!_built)
        {
            return;
        }

        var brush = enabled
            ? new SolidColorBrush(Windows.UI.Color.FromArgb(0x99, 0x00, 0x00, 0x00))
            : null;
        for (var i = 0; i < SlotCount; i++)
        {
            if (_labelHosts[i] is null)
            {
                continue;
            }

            _labelHosts[i].Background = brush;
        }
    }

    private static void OnEdgeChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is MfdOsbLabelStripView strip)
        {
            strip._edge = (BuilderOsbEdge)e.NewValue!;
            strip._built = false;
            strip.EnsureBuilt();
            strip.ClearSlots();
        }
    }

    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        _edge = Edge;
        EnsureBuilt();
    }

    private void EnsureBuilt()
    {
        if (_built || SlotsGrid is null)
        {
            return;
        }

        SlotsGrid.Children.Clear();
        SlotsGrid.RowDefinitions.Clear();
        SlotsGrid.ColumnDefinitions.Clear();

        var horizontal = _edge is BuilderOsbEdge.Top or BuilderOsbEdge.Bottom;
        // A spacer before each cell keeps its centre independent of neighbour widths.
        void AddTrack(double size)
        {
            var length = new GridLength(Math.Max(0, size), GridUnitType.Star);
            if (horizontal)
                SlotsGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = length });
            else
                SlotsGrid.RowDefinitions.Add(new RowDefinition { Height = length });
        }

        double cursor = 0;
        for (var i = 1; i <= SlotCount; i++)
        {
            var button = MfdBezelGeometry.At(_edge, i);
            var span = MfdBezelGeometry.Span(button);
            AddTrack(button.Axis - span / 2 - cursor);
            AddTrack(span);
            cursor = button.Axis + span / 2;
        }
        AddTrack(MfdBezelGeometry.Pixels - cursor);

        for (var i = 0; i < SlotCount; i++)
        {
            var (host, label) = MfdOsbLabelPresentation.Create(_edge);
            label.Opacity = 0;
            host.Background = _readableOverlay
                ? new SolidColorBrush(Windows.UI.Color.FromArgb(0x99, 0x00, 0x00, 0x00))
                : null;
            if (horizontal)
                Grid.SetColumn(host, 2 * i + 1);
            else
                Grid.SetRow(host, 2 * i + 1);

            _labels[i] = label;
            _labelHosts[i] = host;
            SlotsGrid.Children.Add(host);
        }

        _built = true;
    }

    private Brush ResolveBrush(string key)
    {
        if (Application.Current?.Resources.TryGetValue(key, out var value) == true
            && value is Brush brush)
        {
            return brush;
        }

        return new SolidColorBrush(Windows.UI.Color.FromArgb(255, 200, 200, 200));
    }
}
