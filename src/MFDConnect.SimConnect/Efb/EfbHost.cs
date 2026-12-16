using MFDConnect.Shared.Contracts;
using MFDConnect.Shared.Models.Session;

namespace MFDConnect.SimConnect.Efb;

// Serialized restarts: a previous session must have cleared the sink and closed its handle.
public sealed class EfbHost : IEfbStatus, IDisposable
{
    private readonly ILauncherSessionOrchestrator _owner;
    private readonly EfbSession _session;
    private readonly object _gate = new();
    private CancellationTokenSource? _active;
    private Task _worker = Task.CompletedTask;
    private bool _disposed;
    public string Summary => _session.Summary;
    public EfbHost(ILauncherSessionOrchestrator owner,IMapFlightPlanSource map,IRuntimeDiagnosticLog log)
    {
        _owner=owner;
        _session=new((IEfbMapSink)map, line=>log.Append("EFB","Info",line));
        owner.StateChanged+=Changed;
        Changed(null,EventArgs.Empty);
    }
    private void Changed(object? sender,EventArgs args)
    {
        lock (_gate)
        {
            if (_disposed || _owner.State!=SessionState.Running)
            {
                _active?.Cancel();
                _active=null;
                return;
            }
            if (_active!=null) return;
            var cts=_active=new CancellationTokenSource();
            _worker=_worker.ContinueWith(_=>
            {
                try { _session.Run(cts.Token); }
                finally
                {
                    lock (_gate)
                    {
                        if (_active==cts) _active=null;
                        cts.Dispose();
                    }
                }
            },CancellationToken.None,TaskContinuationOptions.None,TaskScheduler.Default);
        }
    }

    public Task StopAsync()
    {
        lock (_gate)
        {
            _disposed=true;
            _owner.StateChanged-=Changed;
            _active?.Cancel();
            return _worker;
        }
    }
    public void Dispose() => _ = StopAsync();
}
