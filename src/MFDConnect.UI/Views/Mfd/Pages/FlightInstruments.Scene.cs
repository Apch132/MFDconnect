using MFDConnect.Core.Map;
using MFDConnect.Core.Radar;
using MFDConnect.Shared.Models.AircraftState;
using Microsoft.UI.Xaml;
using System.Runtime.InteropServices;
using System.Runtime.InteropServices.WindowsRuntime;

namespace MFDConnect.UI.Views.Mfd.Pages;

internal sealed partial class FlightInstruments
{
    // One waiter per layer. Completion is marshalled back to the UI context.
    // A previous generation can neither publish a result nor clear a new waiter.
    private sealed class Layer<T> where T:class
    {
        private CancellationTokenSource? _pending;
        private long _next;
        public T? Data { get; private set; }
        public bool Busy => _pending!=null;

        public void Stop()
        {
            _pending?.Cancel();
            _pending=null;
            _next=0;
            Data=null;
        }

        public async Task Fetch(Func<CancellationToken,Task<T?>> load,Func<T,bool> partial)
        {
            if(Busy || Environment.TickCount64<_next) return;
            using var request=new CancellationTokenSource(TimeSpan.FromSeconds(18));
            _pending=request;
            long wait=15000;
            try
            {
                var data=await load(request.Token);
                if(!request.IsCancellationRequested && data!=null)
                {
                    if(!partial(data)) wait=0;
                    Data=data;
                }
            }
            catch(OperationCanceledException) { }
            catch(Exception ex) { System.Diagnostics.Trace.WriteLine(ex); }
            finally
            {
                if(_pending==request)
                {
                    _pending=null;
                    _next=Environment.TickCount64+wait;
                }
            }
        }
    }

    private readonly Layer<PfdTerrain> _near=new(),_wide=new();
    private readonly Layer<HsiBasemap> _map=new();
    private long _revision;
    private bool _rendering;
    private string? _provider;
    private TerrainView? _lastView;

    private void ResetLayers()
    {
        _revision++;
        _near.Stop();
        _wide.Stop();
        _map.Stop();
        _request?.Cancel();
        _grid=null;
        _center=null;
        _lastView=null;
        _retry=0;
    }

    private static PfdTerrain? Field(Layer<PfdTerrain> layer,TerrainView view,bool detail)
    {
        var tile=layer.Data;
        bool Near(double fraction) => tile!=null && tile.Origin.SameArea(view,tile.TileNm*fraction/view.Nm);
        if(!Near(.13) || tile?.Partial==true)
            _=layer.Fetch(ct=>PfdTerrain.ReadAsync(view,detail,ct),field=>field.Partial);
        return Near(.26) ? tile : null;
    }

    private async Task Present(AircraftState state,RadarInput motion)
    {
        if(_bitmap==null || _scene==null) return;
        _rendering=true;
        try
        {
            var pitch=-Value(state.Attitude.PitchDegrees);
            var bank=-Value(state.Attitude.BankDegrees);
            var radio=Value(state.Altitude.RadioAltitudeFeet);
            var view=TerrainView.From(motion,10);
            int pip=_pip;
            double range=_range;
            PfdTerrain? wide=null,near=null;
            HsiBasemap? map=null;
            short[]? grid=null;
            if(view is { } area)
            {
                if(_lastView is { } last && !last.SameArea(area,.5)) ResetLayers();
                _lastView=area;
                if(_sv && motion.MslFeet!=null && pitch is >-80 and <80)
                {
                    wide=Field(_wide,area,false);
                    near=Field(_near,area,true);
                }
                if(pip==2)
                {
                    if(_request==null && Environment.TickCount64>=_retry &&
                        (_center==null || !_center.Value.SameArea(area,.12)))
                        _=Sample(area with { Heading=0 });
                    if(motion.MslFeet!=null && _center is { } origin && origin.SameArea(area,.2)) grid=_grid;
                }
                if(pip==1)
                {
                    var provider=_catalog?.Active;
                    string? url=provider?.IsAvailable==true ? provider.TileUrlTemplate : null;
                    if(url!=_provider) { _map.Stop(); _provider=url; }
                    map=_map.Data;
                    if(url!=null && (map==null || !map.Covers(area,range,.13) || map.Partial))
                        _=_map.Fetch(ct=>HsiBasemap.ReadAsync(url,area,range,ct),m=>m.Partial);
                    if(map!=null && !map.Covers(area,range,.23)) map=null;
                }
            }
            long revision=_revision;
            var center=_center;
            bool attitude=pitch.HasValue && bank.HasValue;
            var airports=attitude && wide!=null ? _airports?.Snapshot.Airports ?? default : default;
            await Task.Run(()=>
            {
                if(attitude) _scene.Render(pitch.GetValueOrDefault(),bank.GetValueOrDefault(),view,motion.MslFeet,wide,near,radio,airports);
                else Array.Fill(_scene.Pixels,unchecked((int)0xff071728));
                if(map!=null && view is { } pos) map.Draw(_scene.Pixels,pos);
                else _scene.Rose(view,motion.MslFeet,center,grid,range,pip);
            });
            if(revision!=_revision || !IsLoaded) return;
            var latest=_aircraft.Current;
            if(latest==null || latest.Metadata.AcquisitionGeneration!=state.Metadata.AcquisitionGeneration ||
                DateTimeOffset.UtcNow-(state.Metadata.SourceCapturedAtUtc ?? state.Metadata.PublishedAtUtc)>TimeSpan.FromSeconds(2))
                return;
            using(var buffer=_bitmap.PixelBuffer.AsStream())
                buffer.Write(MemoryMarshal.AsBytes(_scene.Pixels.AsSpan()));
            _bitmap.Invalidate();
            _land.Visibility=Visibility.Visible;
            _nt=_nl=_nb=_z=0;
            string svs=!_sv ? "SVS OFF" : wide==null ? (_wide.Busy ? "SVS LOAD" : "SVS N/A")
                : wide.Partial ? "SVS PART" : "SVS ON";
            string? status=pip switch
            {
                1 when view==null => "NO POSITION",
                1 when map==null => _map.Busy ? "MAP LOAD" : "MAP N/A",
                1 when map.Partial => "MAP PART",
                2 when grid==null => _request!=null ? "TERR LOAD" : "TERR N/A",
                _ => null
            };
            Pfd(state,view,pitch,bank,svs,status);
            Finish();
        }
        catch(Exception ex)
        {
            System.Diagnostics.Trace.WriteLine(ex);
            _land.Visibility=Visibility.Collapsed;
            _nt=_nl=_nb=_z=0;
            Text(384,340,"PFD N/A",26,Amber);
            Finish();
        }
        finally { _rendering=false; }
    }
}
