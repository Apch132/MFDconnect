using MFDConnect.Core.Radar;

namespace MFDConnect.UI.Views.Mfd.Pages;

public sealed partial class RadarPage
{
    private CancellationTokenSource? _pending;
    private TerrainView? _requested, _displayed;
    private long _refresh;
    private string _quality = "";

    private TerrainView? _anchor;

    private void ClearTerrain()
    {
        _pending?.Cancel();
        _pending = null;
        _requested = _displayed = _anchor = null;
        _quality = "";
        _refresh = 0;
        _sweep.Purge(Environment.TickCount64);
    }

    private void ShowTerrain(RadarInput? data)
    {
        _local.Text = "";
        if (TerrainView.From(data, _controls.RangeNm) is not { } target)
        {
            if (_pending != null || _displayed != null || _quality.Length > 0) ClearTerrain();
            _status.Text = _demo ? "DEMO   /   NO SOURCE" :
                data?.Latitude is > 85.05112878 or < -85.05112878 ? "OUT OF COVERAGE" : "NAV N/A";
            return;
        }

        // Bound cumulative drift of older strips, even across many accepted frames.
        if ((_requested is { } pending && !pending.SameArea(target, 0.25)) ||
            (_anchor is { } anchor && !anchor.Matches(target, 0.03, 3)) ||
            (_displayed is { } last && (!last.Matches(target, 0.03, 3) || !_sweep.HasSource)))
            ClearTerrain();
        _local.Text = _quality;
        if (_displayed == null) _status.Text = _quality.Length == 0 ? "LOADING DEM" : "DEM N/A";
        if (_pending != null || (_displayed is { } visible && visible.Matches(target, 0.006, 1)
            && Environment.TickCount64 < _refresh) || (_displayed == null && Environment.TickCount64 < _refresh)) return;
        _ = DrawTerrain(target);
    }

    private async Task DrawTerrain(TerrainView target)
    {
        using var request = new CancellationTokenSource();
        _pending = request;
        _requested = target;
        try
        {
            var frame = await Terrain.RenderAsync(target, request.Token);
            if (request.IsCancellationRequested || !IsLoaded || _hidden || _mode != RadarMode.Terrain ||
                TerrainView.From(RadarInput.Read(_aircraft.Current, DateTimeOffset.UtcNow), _controls.RangeNm)
                    is not { } current || !target.Matches(current, 0.03, 3)) return;
            _refresh = Environment.TickCount64 + (frame.Missing > 0 ? 15000 : 60000);
            if (frame.Missing == frame.Count)
            {
                _displayed = null;
                _anchor = target;
                _sweep.Purge(Environment.TickCount64);
                _status.Text = "DEM N/A";
                _quality = "TILES UNAVAILABLE";
                return;
            }
            long now = Environment.TickCount64;
            if (!_sweep.Offer(frame.Pixels, now, now + 65000, now)) return;
            _anchor ??= target;
            _displayed = target;
            _status.Text = "";
            _quality = $"{(frame.Missing == 0 ? "DEM" : "PARTIAL")}   Z{target.Zoom}   {frame.Count-frame.Missing}/{frame.Count} TILES   {frame.Milliseconds} ms";
            _local.Text = _quality;
        }
        catch (OperationCanceledException) when (request.IsCancellationRequested) { }
        catch (Exception ex)
        {
            if (request.IsCancellationRequested) return;
            System.Diagnostics.Trace.WriteLine($"TERR: {ex}");
            _quality = "DEM ERROR";
            _displayed = null;
            _anchor = target;
            _sweep.Purge(Environment.TickCount64);
            _status.Text = "DEM N/A";
            _refresh = Environment.TickCount64 + 5000;
        }
        finally
        {
            if (_pending == request) { _pending = null; _requested = null; }
        }
    }
}
