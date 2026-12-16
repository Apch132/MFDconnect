using MFDConnect.Shared.Models.Map;

namespace MFDConnect.Core.Map;

public sealed partial class MapTrafficSource
{
    private sealed record Survey(MapTrafficContact[]? Contacts, DateTimeOffset Received, bool Degraded, int Generation, long Sequence, int Epoch);
    private sealed class Lease(MapTrafficSource source) : IDisposable
    {
        private int _closed;
        public void Dispose()
        {
            if (Interlocked.Exchange(ref _closed, 1) == 0 &&
                Interlocked.Decrement(ref source._users) == 0)
            {
                Interlocked.Increment(ref source._epoch);
                source.PostTraffic(null);
            }
        }
    }

    private int _users, _running, _epoch, _coalesced;
    public int DemandEpoch => Volatile.Read(ref _epoch);
    private Survey? _pending;
    private DateTimeOffset _emptyUntil;
    public bool IsRequested => Volatile.Read(ref _users) > 0;

    public IDisposable RequestTraffic()
    {
        Interlocked.Increment(ref _users);
        return new Lease(this);
    }

    // Never call a map listener from the native dispatch thread.
    public void PostTraffic(MapTrafficContact[]? contacts, bool degraded=false, int generation=0, long sequence=0)
    {
        if (Interlocked.Exchange(ref _pending, new Survey(contacts, DateTimeOffset.UtcNow,
            degraded,generation,sequence,DemandEpoch)) != null) Interlocked.Increment(ref _coalesced);
        Schedule();
    }

    private void Schedule()
    {
        if (Interlocked.CompareExchange(ref _running, 1, 0) == 0)
            ThreadPool.QueueUserWorkItem(_ => Drain());
    }

    private void Drain()
    {
        try
        {
            while (Interlocked.Exchange(ref _pending, null) is { } survey)
            {
                var now = DateTimeOffset.UtcNow;
                if (!IsRequested || survey.Epoch!=DemandEpoch || survey.Contacts is null || now - survey.Received >= _options.SoftStaleAfter)
                    MarkUnavailable();
                else if (survey.Contacts.Length > 0)
                    SetTraffic(survey.Contacts, now, survey.Degraded ? "TFC DEGRADED" : null);
                else
                {
                    lock (_gate)
                    {
                        _contacts.Clear();
                        _statusOverride = null;
                        _available = true;
                        _emptyUntil = survey.Received + _options.SoftStaleAfter;
                        _traffic = new([], true, "TFC 0", ++_revision, MapOverlayStatus.Available);
                    }
                    Changed?.Invoke(this, EventArgs.Empty);
                }
                if (TrafficTrace.Enabled)
                {
                    var state=Traffic;
                    TrafficTrace.Write($"feed g={survey.Generation} seq={survey.Sequence} rev={state.Revision} " +
                        $"ingested={state.Contacts.Length} state={state.Status} coalesced={_coalesced}");
                }
            }
        }
        catch (Exception ex)
        {
            System.Diagnostics.Trace.TraceError("Traffic listener failed: {0}", ex.GetType().Name);
        }
        finally
        {
            Volatile.Write(ref _running, 0);
            if (Volatile.Read(ref _pending) != null) Schedule();
        }
    }
}
