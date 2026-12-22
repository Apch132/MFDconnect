using System.Numerics;
using System.Runtime.InteropServices;
using System.Runtime.InteropServices.WindowsRuntime;
using MFDConnect.Core.Radar;
using MFDConnect.Shared.Contracts;
using MFDConnect.Shared.Models.Builder;
using MFDConnect.Shared.Models.LayoutBuilder;
using MFDConnect.Shared.Models.Telemetry;
using MFDConnect.Shared.Presentation.Hud;
using MFDConnect.UI.ViewModels.Mfd;
using Microsoft.UI;
using Microsoft.UI.Composition;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Hosting;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Imaging;
using Windows.UI;

namespace MFDConnect.UI.Controls.Hud;

public sealed partial class HudSymbologyView
{
    // Extra image under the bezel covers motion between UI and terrain frames.
    private const int BorderDip = 36;
    private HudFlirMode _mode;
    private BuilderRuntimeOsbView? _slot;
    private CompositionVisualSurface? _ink;
    private CancellationTokenSource? _session;
    private PfdScene? _scene;
    private WriteableBitmap? _bitmap;
    private TerrainView? _origin;
    private readonly Level _wide = new(false), _near = new(true);
    private bool _rendering;
    private long _nextFrame;
    private readonly CompositeTransform _correction = new();
    private double _framePitch, _frameBank;

    internal ICivilAirportSource? AirportSource { get; set; }
    internal void SetFlirSlot(BuilderRuntimeOsbView? slot) => _slot = slot;

    // Alpha silhouette only. White strokes retain their original widths and
    // positions, with a one-pixel black keyline even against the BHOT sky.
    private void SetPhosphor(bool active)
    {
        Phosphor.Color = active ? Colors.White : Color.FromArgb(255, 0x3E, 0xC4, 0x78);
        PhosphorDim.Color = active ? Color.FromArgb(255, 220, 220, 220) : Color.FromArgb(255, 0x2A, 0x8F, 0x56);
        Nav.Color = active ? Colors.White : Color.FromArgb(255, 0x3D, 0xB8, 0xC9);
        RootCanvas.Background = active ? null : Black;
        if (!active)
        {
            ElementCompositionPreview.SetElementChildVisual(InkShadow, null);
            if (_ink != null) _ink.SourceVisual = null;
            _ink = null;
            return;
        }

        var source = ElementCompositionPreview.GetElementVisual(RootCanvas);
        var compositor = source.Compositor;
        _ink = compositor.CreateVisualSurface();
        _ink.SourceVisual = source;
        var mask = compositor.CreateMaskBrush();
        mask.Source = compositor.CreateColorBrush(Colors.Black);
        mask.Mask = compositor.CreateSurfaceBrush(_ink);
        var group = compositor.CreateContainerVisual();
        group.RelativeSizeAdjustment = Vector2.One;
        foreach (var offset in new[] { Vector3.UnitX, -Vector3.UnitX, Vector3.UnitY, -Vector3.UnitY })
        {
            var edge = compositor.CreateSpriteVisual();
            edge.RelativeSizeAdjustment = Vector2.One;
            edge.Offset = offset;
            edge.Brush = mask;
            group.Children.InsertAtTop(edge);
        }
        ElementCompositionPreview.SetElementChildVisual(InkShadow, group);
        Canvas.SetLeft(Thermal, -BorderDip);
        Canvas.SetTop(Thermal, -BorderDip);
        Thermal.RenderTransform = _correction;
    }

    private void PositionTag()
    {
        var size = new Vector2((float)_w, (float)_h);
        if (_ink != null && _ink.SourceSize != size) _ink.SourceSize = size;
        if (Thermal.Width != _w + 2*BorderDip || Thermal.Height != _h + 2*BorderDip)
        {
            Thermal.Width = _w + 2*BorderDip;
            Thermal.Height = _h + 2*BorderDip;
        }
        var edge = _slot?.Edge ?? BuilderOsbEdge.Bottom;
        var button = MfdBezelGeometry.At(edge, _slot?.Index ?? 5);
        var axis = button.Axis / MfdBezelGeometry.Pixels;
        Canvas.SetLeft(ModeTag, button.Horizontal ? axis*_w-29 : edge == BuilderOsbEdge.Left ? 2 : _w-60);
        Canvas.SetTop(ModeTag, !button.Horizontal ? axis*_h-15 : edge == BuilderOsbEdge.Top ? 2 : _h-32);
    }

    private sealed class Level(bool detail)
    {
        private PfdTerrain? _field;
        private bool _loading;
        private long _retry;
        public bool Failed { get; private set; }

        public void Clear()
        {
            _field = null;
            _loading = Failed = false;
            _retry = 0;
        }

        public PfdTerrain? Update(TerrainView view, long now, CancellationToken token)
        {
            bool Covers(double fraction) => _field != null &&
                _field.Origin.SameArea(view, fraction*_field.TileNm/view.Nm);
            if (!_loading && now >= _retry && (!Covers(.13) || _field!.Partial))
                _ = Read(view, token);
            return Covers(.26) ? _field : null;
        }

        private async Task Read(TerrainView view, CancellationToken token)
        {
            _loading = true;
            PfdTerrain? next = null;
            try { next = await PfdTerrain.ReadFlirAsync(view, detail, token); }
            catch (OperationCanceledException) when (token.IsCancellationRequested) { return; }
            catch (Exception ex) { System.Diagnostics.Debug.WriteLine(ex); }
            if (token.IsCancellationRequested) return;
            _loading = false;
            Failed = next == null;
            if (next != null) _field = next;
            _retry = Environment.TickCount64 + (next is { Partial:false } ? 0 : 4000);
        }
    }

    private void ResetScene()
    {
        _session?.Cancel();
        _session?.Dispose();
        _session = null;
        _origin = null;
        _wide.Clear();
        _near.Clear();
        _nextFrame = 0;
        Thermal.Visibility = Visibility.Collapsed;
    }

    internal void StopFlir()
    {
        if (_mode == HudFlirMode.Off) return;
        ResetScene();
        _scene = null;
        Thermal.Source = _bitmap = null;
        ModeTag.Visibility = FlirWarning.Visibility = Visibility.Collapsed;
        _mode = HudFlirMode.Off;
        SetPhosphor(false);
    }

    private void Status(string? status)
    {
        FlirWarning.Visibility = status == null ? Visibility.Collapsed : Visibility.Visible;
        FlirStatus.Text = status ?? "";
    }

    internal void UpdateFlir(HudPageViewModel vm)
    {
        if (vm.Flir == HudFlirMode.Off) { StopFlir(); return; }
        if (_mode != vm.Flir)
        {
            if (_mode == HudFlirMode.Off) SetPhosphor(true);
            _mode = vm.Flir;
            ModeText.Text = "FLIR\n" + vm.FlirLabel;
            ModeTag.Visibility = Visibility.Visible;
            Thermal.Visibility = Visibility.Collapsed;
            _nextFrame = 0;
        }
        PositionTag();
        var model = vm.Symbology;
        var state = vm.FlirState;
        var utc = DateTimeOffset.UtcNow;
        bool Fresh(TelemetryValue<double> value) => value.Quality == TelemetryValueQuality.Current &&
            double.IsFinite(value.Value) && value.ReceivedAtUtc is { } time && (utc-time).TotalMilliseconds is >= 0 and <= 500;
        var input = RadarInput.Read(state, utc);
        if (state == null || !model.HasAttitude || !Fresh(state.Attitude.PitchDegrees) ||
            !Fresh(state.Attitude.BankDegrees) || Math.Abs(model.PitchDegrees) >= 80 ||
            input?.MslFeet is not double altitude || TerrainView.From(input, 10) is not { } view)
        {
            if (_session != null) ResetScene();
            Status("FLIR N/A");
            return;
        }
        if (_origin is not { } origin || !origin.SameArea(view, .26))
        {
            ResetScene();
            _session = new();
        }
        _origin = view;
        var token = _session!.Token;
        var now = Environment.TickCount64;
        var wide = _wide.Update(view, now, token);
        var near = _near.Update(view, now, token);
        if (wide == null)
        {
            Thermal.Visibility = Visibility.Collapsed;
            Status(_wide.Failed ? "FLIR N/A" : "FLIR LOAD");
            return;
        }
        if (Thermal.Visibility == Visibility.Visible) Align(model);
        if (_rendering || now < _nextFrame || _w < 32 || _h < 32) return;
        _nextFrame = now + 30;
        _ = DrawFlir(view, altitude, wide, near, model,
            Fresh(state.Altitude.RadioAltitudeFeet) ? state.Altitude.RadioAltitudeFeet.Value : null, token);
    }

    // Follow the same interpolated pitch and bank between completed CPU frames.
    private void Align(HudSymbologyModel live)
    {
        var (sin,cos) = Math.SinCos(live.BankDegrees*Math.PI/180);
        var delta = (_framePitch-live.PitchDegrees)*Px;
        _correction.CenterX = _cx + BorderDip;
        _correction.CenterY = _cy + BorderDip;
        _correction.Rotation = HudAttitudeConventions.ShortestBankDeltaDegrees(_frameBank, live.BankDegrees);
        _correction.TranslateX = -delta*sin;
        _correction.TranslateY = delta*cos;
    }

    private async Task DrawFlir(TerrainView view, double altitude, PfdTerrain wide, PfdTerrain? near,
        HudSymbologyModel attitude, double? agl, CancellationToken token)
    {
        _rendering = true;
        var mode = _mode;
        double width = _w, height = _h;
        try
        {
            var reusable = _scene;
            var airports = AirportSource?.Snapshot.Airports ?? default;
            var scene = await Task.Run(() =>
            {
                var target = reusable ?? new PfdScene();
                target.RenderFlir(attitude.PitchDegrees, attitude.BankDegrees, view,
                    altitude, wide, near, agl, mode == HudFlirMode.BlackHot,
                    width + 2*BorderDip, height + 2*BorderDip, token, airports);
                return target;
            }, token);
            if (token.IsCancellationRequested || mode != _mode || width != _w || height != _h) return;
            _scene = scene;
            if (_bitmap == null) Thermal.Source = _bitmap = new WriteableBitmap(768,768);
            using (var stream = _bitmap.PixelBuffer.AsStream())
                stream.Write(MemoryMarshal.AsBytes(scene.Pixels.AsSpan()));
            _bitmap.Invalidate();
            _framePitch = attitude.PitchDegrees;
            _frameBank = attitude.BankDegrees;
            Align(Model);
            Thermal.Visibility = Visibility.Visible;
            Status(wide.Partial || near?.Partial == true || _near.Failed ? "FLIR PART" : null);
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested) { }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine(ex);
            if (!token.IsCancellationRequested)
            {
                Thermal.Visibility = Visibility.Collapsed;
                Status("FLIR N/A");
                _nextFrame = Environment.TickCount64 + 1000;
            }
        }
        finally { _rendering = false; }
    }
}
