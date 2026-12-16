using MFDConnect.Shared.Models.Map;

namespace MFDConnect.Core.Map;

public sealed partial class MapNavigationSource
{
    private sealed record Survey(MapNavigationFeature[]? Features,bool Partial,int Epoch,DateTimeOffset Received);
    private sealed class Lease(MapNavigationSource source):IDisposable
    {
        private int closed;
        public void Dispose()
        {
            if (Interlocked.Exchange(ref closed,1)==0) source.ReleaseNavigation();
        }
    }
    private int users,epoch,running;
    private Survey? pending;
    private DateTimeOffset _emptyUntil;
    public bool IsRequested=>Volatile.Read(ref users)>0;
    public int DemandEpoch=>Volatile.Read(ref epoch);
    public IDisposable RequestNavigation()
    {
        lock (_gate) Interlocked.Increment(ref users);
        NavaidTrace.Write($"feed acquire users={Volatile.Read(ref users)} epoch={DemandEpoch}");
        return new Lease(this);
    }

    private void ReleaseNavigation()
    {
        lock (_gate)
        {
            int remaining=Interlocked.Decrement(ref users);
            NavaidTrace.Write($"feed release users={remaining} epoch={DemandEpoch}");
            if (remaining!=0) return;
            int current=Interlocked.Increment(ref epoch);
            pending=new Survey(null,false,current,DateTimeOffset.UtcNow);
        }
        Schedule();
    }

    public void PostNavigation(MapNavigationFeature[]? features,bool partial,int epoch)
    {
        // Only a bounded state lock. No map listeners run on the native thread.
        lock (_gate)
        {
            if (epoch!=DemandEpoch || (!IsRequested && features!=null)) return;
            pending=new Survey(features,partial,epoch,DateTimeOffset.UtcNow);
        }
        Schedule();
    }

    private void Schedule()
    {
        if (Interlocked.CompareExchange(ref running,1,0)==0)
            ThreadPool.QueueUserWorkItem(_=>Drain());
    }

    private bool ApplyFeedLocked(Survey item)
    {
        if (item.Epoch!=DemandEpoch) return false;
        bool unavailable=!IsRequested || item.Features==null ||
            (item.Partial && item.Features.Length==0) ||
            DateTimeOffset.UtcNow-item.Received>=_options.SoftStaleAfter;
        if (unavailable && !_available && !_notImplemented && _features.Count==0) return false;
        _features.Clear(); _notImplemented=false; _emptyUntil=default; _statusOverride=null;
        if (unavailable)
        {
            _available=false;
            _navigation=Empty(++_revision);
        }
        else if (item.Features!.Length==0)
        {
            _available=true;
            _emptyUntil=item.Received+_options.SoftStaleAfter;
            _navigation=new([],true,"NAVAID 0",++_revision,MapOverlayStatus.Available);
        }
        else
        {
            foreach (var feature in item.Features) Store(feature,item.Received);
            _available=true;
            _statusOverride=item.Partial?"NAVAID PARTIAL":null;
            _navigation=BuildState(++_revision,item.Received);
        }
        return true;
    }

    private void Drain()
    {
        try
        {
            while (true)
            {
                bool changed;
                lock (_gate)
                {
                    if (pending is not { } item) break;
                    pending=null;
                    changed=ApplyFeedLocked(item);
                }
                // Outside all locks, including demand synchronization.
                if (changed)
                {
                    var state=Navigation;
                    NavaidTrace.Write($"feed applied features={state.Features.Length} state={state.Status} epoch={DemandEpoch}");
                    Changed?.Invoke(this,EventArgs.Empty);
                }
            }
        }
        catch (Exception ex)
        {
            System.Diagnostics.Trace.TraceError("Navigation listener failed: {0}",ex.GetType().Name);
        }
        finally
        {
            Volatile.Write(ref running,0);
            bool more;
            lock (_gate) more=pending!=null;
            if (more) Schedule();
        }
    }
}
