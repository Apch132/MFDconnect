using System.Buffers.Binary;
using System.Runtime.InteropServices;
using System.Text;
using MFDConnect.Shared.Contracts;
using MFDConnect.Shared.Models.SimConnectCatalog;

namespace MFDConnect.SimConnect.Acquisition;

internal enum ReadingState { Pending, Valid, Invalid, Timeout, Rejected, Fault }
internal readonly record struct Observation(Field Field, double Number, string? Text, Reception? Received,
    long Sequence, ReadingState State, string? Error);

// Only the dispatch thread owns routes and queues. Readers copy value types under
// one short lock. No parsing, tracker updates, projections or IO in the reader lock.
internal sealed class NativeAcquisition(ISimVarCatalog catalog, SimVarIndexLimits limits, TimeProvider time,
    Action<int,string,string,string?>? log = null) : IAcquisitionPlan
{
    private sealed class Route(BlockPlan plan, int retries)
    {
        internal readonly BlockPlan Plan = plan;
        internal readonly int Retries = retries;
        internal uint Request, Definition;
        internal readonly HashSet<string> Rejected = [];
        internal int Added;
        internal long Last;
        internal bool Received, Active, Silent;
    }

    private readonly RequestRegistry<Route> _registry = new();
    private readonly List<Route> _routes = [];
    private readonly Queue<Route> _pending = [];
    private readonly Dictionary<uint,Route> _repair = [];
    private readonly Queue<Route> _retired = [];
    private readonly Dictionary<string,Observation> _values = new(StringComparer.Ordinal);
    private readonly object _gate = new();
    private long _sequence, _check;
    private int _generation;
    private uint? _object;
    private bool _engines, _payload;
    private int _discovered;
    internal Action<Field,long>? ObserveField { get; init; }
    internal int DiscoveryCompleted => Volatile.Read(ref _discovered);
    internal long RejectedPackets { get; private set; }
    internal readonly HudBlockRxMetrics Rt = new("Realtime"), Fast = new("Fast"), Env = new("Environment");
    // Both producer and reader are the dispatch owner. Use this to avoid locking when no position changed.
    internal long AirportPositionVersion { get; private set; }

    internal int CopyTo(Dictionary<string,Observation> snapshot)
    {
        lock (_gate)
        {
            snapshot.Clear();
            foreach (var pair in _values) snapshot.Add(pair.Key, pair.Value);
            return _generation;
        }
    }

    // Read the same validated observations already used by native telemetry. No extra SimVars.
    internal bool TryAirportPosition(Reception now, long since, out double latitude, out double longitude,
        long afterSequence = 0)
    {
        lock (_gate)
        {
            if (now.Generation == _generation &&
                _values.TryGetValue(SimVarIds.Latitude, out var lat) && lat.State == ReadingState.Valid &&
                _values.TryGetValue(SimVarIds.Longitude, out var lon) && lon.State == ReadingState.Valid &&
                lat.Sequence > afterSequence && lon.Sequence > afterSequence &&
                lat.Received is { } a && lon.Received is { } b && a.Tick >= since && b.Tick >= since &&
                time.GetElapsedTime(Math.Min(a.Tick, b.Tick), now.Tick) <= TimeSpan.FromSeconds(1))
            {
                latitude = lat.Number;
                longitude = lon.Number;
                return true;
            }
        }
        latitude = longitude = double.NaN;
        return false;
    }

    public void Reset(ISimConnectTransport api, Reception now)
    {
        foreach (var r in _routes) Close(api, r);
        while (_retired.TryDequeue(out var old)) Close(api, old);
        _routes.Clear();
        _repair.Clear();
        _pending.Clear();
        _registry.Reset();
        _object = null;
        _engines = _payload = false;
        _discovered = 0;
        _check = now.Tick;
        lock (_gate) { _generation = now.Generation; _values.Clear(); }
        Rt.Reset(); Fast.Reset(); Env.Reset();
        log?.Invoke(_generation, "session", "start", null);
        log?.Invoke(_generation, SimVarIds.OxygenTotalPct, "unresolved", "No documented generic source. Legacy name rejected.");
        foreach (var plan in BlockPlan.Initial(catalog)) Enqueue(plan);
    }

    private void Enqueue(BlockPlan block, int retries = 0)
    {
        _pending.Enqueue(new(block, retries));
        lock (_gate)
            foreach (var f in block.Fields)
                _values.TryAdd(f.Key, new(f, double.NaN, null, null, 0, ReadingState.Pending, null));
    }

    public void Pause(bool paused, Reception now)
    {
        if (!paused)
        {
            foreach (var r in _routes) r.Last = now.Tick;
            _check = now.Tick;
        }
        log?.Invoke(_generation, "session", paused ? "paused" : "resumed", null);
    }

    private void Close(ISimConnectTransport api, Route r)
    {
        // An entirely rejected definition was never created by the server.
        if (r.Added == r.Rejected.Count) return;
        try
        {
            if (r.Active && r.Plan.Period != WirePeriod.Once)
                _registry.Record(api.Request(r.Request, r.Definition, WirePeriod.Never), r.Request, "stop");
        }
        catch (COMException ex) { log?.Invoke(_generation, r.Plan.Name, "stop_error", ex.Message); }
        try { _registry.Record(api.Clear(r.Definition), r.Request, "clear"); }
        catch (COMException ex) { log?.Invoke(_generation, r.Plan.Name, "clear_error", ex.Message); }
    }

    public void Tick(ISimConnectTransport api, Reception now)
    {
        // Coalesce all named Add failures drained in the same dispatch turn.
        // Recreate only healthy siblings, preserving the original wire order.
        foreach (var failed in _repair.Values)
        {
            var keep = failed.Plan.Fields.Where(f => !failed.Rejected.Contains(f.Key)).ToArray();
            if (keep.Length > 0) Enqueue(new(failed.Plan.Name, failed.Plan.Period, keep));
        }
        _repair.Clear();
        for (int i = 0; i < 8 && _retired.TryDequeue(out var dead); i++) Close(api, dead);
        for (int i = 0; i < 8 && _pending.TryDequeue(out var route); i++)
        {
            (route.Request, route.Definition) = _registry.Reserve(route);
            route.Last = now.Tick;
            _routes.Add(route);
            try
            {
                foreach (var f in route.Plan.Fields)
                {
                    _registry.Record(api.Add(route.Definition, f.Name, f.Unit, f.Kind == SimVarValueKind.String),
                        route.Request, f.Key);
                    route.Added++;
                }
                var send = api.Request(route.Request, route.Definition, route.Plan.Period);
                route.Active = true;
                _registry.Record(send, route.Request, "request");
                log?.Invoke(_generation, route.Plan.Name, "registered",
                    $"request={route.Request} definition={route.Definition} send={send}");
            }
            catch (Exception ex) when (ex is COMException or ArgumentException or InvalidOperationException)
            {
                Fail(route, ReadingState.Fault, ex.Message);
            }
        }
        if (time.GetElapsedTime(_check, now.Tick).TotalMilliseconds < 50) return;
        _check = now.Tick;
        for (int i = _routes.Count - 1; i >= 0; i--)
        {
            var r = _routes[i];
            if (r.Silent) continue;
            int timeout = r.Plan.Period switch
            {
                WirePeriod.Once => 1500,
                WirePeriod.Second => 3000,
                _ => r.Received ? 1000 : 2000
            };
            if (time.GetElapsedTime(r.Last, now.Tick).TotalMilliseconds > timeout)
                Fail(r, ReadingState.Timeout, "no response");
        }
    }

    private void Retire(Route r)
    {
        _registry.Retire(r.Request);
        _routes.Remove(r);
        _retired.Enqueue(r);
    }

    private void Fail(Route r, ReadingState state, string error)
    {
        // A quiet stream is not a rejected definition. After two renewals keep
        // listening, so a long gap cannot permanently unsubscribe a healthy family.
        bool listen = state == ReadingState.Timeout && r.Plan.Period != WirePeriod.Once && r.Retries >= 2;
        if (listen) r.Silent = true;
        else Retire(r);
        var plan = r.Plan;
        log?.Invoke(_generation, plan.Name, state.ToString(), error);
        lock (_gate)
            foreach (var f in plan.Fields)
                _values[f.Key] = _values[f.Key] with { State = state, Error = error };
        if (listen) return;
        if (state == ReadingState.Timeout && r.Retries < (plan.Period == WirePeriod.Once ? 1 : 2))
        {
            Enqueue(plan, r.Retries + 1);
            return;
        }
        if (plan.Fields.Length > 1)
        {
            int mid = plan.Fields.Length / 2;
            foreach (var part in new[] { plan.Fields[..mid], plan.Fields[mid..] })
                Enqueue(new(plan.Name + "/" + part[0].Id, plan.Period, part));
        }
        else if (plan.Period == WirePeriod.Once)
        {
            _discovered++;
            if (_discovered == 19) log?.Invoke(_generation, "session", "discovered", null);
            Expand(plan.Fields[0], null);
        }
    }

    private void Expand(Field f, int? count)
    {
        bool payload = f.Id == SimVarIds.PayloadStationCount;
        if (payload ? _payload : _engines || f.Id != SimVarIds.NumberOfEngines) return;
        if (payload) _payload = true; else _engines = true;
        int n = Math.Clamp(count ?? (payload ? 0 : 1), 0, payload ? limits.MaxPayloadStations : limits.MaxEngines);
        foreach (var plan in BlockPlan.Indexed(catalog, payload, n)) Enqueue(plan);
    }

    public void Fault(uint code, uint send, uint index, Reception now)
    {
        if (now.Generation != _generation) return;
        var route = _registry.ResolveError(send, out var op);
        var request = _registry.RequestOf(send);
        var reason = $"code={code} send={send} index={index} request={request} operation={op ?? "unknown"}";
        var target = route ?? (request.HasValue ? _repair.GetValueOrDefault(request.Value) : null);
        if (code == 7 && target != null && target.Plan.Fields.Any(f => f.Key == op))
        {
            if (target.Plan.Period != WirePeriod.Once)
            {
                if (route != null)
                {
                    Retire(route);
                    _repair.Add(route.Request, route);
                }
                target.Rejected.Add(op!);
                lock (_gate)
                    _values[op!] = _values[op!] with { State = ReadingState.Rejected, Error = reason };
                log?.Invoke(_generation, target.Plan.Name, "Rejected", reason);
                return;
            }
            target.Rejected.Add(op!);
        }
        if (route is null)
        {
            log?.Invoke(_generation, "transport", request.HasValue ? "late_error" : "unmatched", reason);
            return;
        }
        Fail(route, code == 7 ? ReadingState.Rejected : ReadingState.Fault, reason);
    }

    private static uint Read(ReadOnlySpan<byte> b, int offset) =>
        BinaryPrimitives.ReadUInt32LittleEndian(b[offset..]);

    public void Receive(ReadOnlySpan<byte> packet, Reception now)
    {
        if (now.Generation != _generation || packet.Length < 40 || Read(packet, 8) != 8 ||
            Read(packet, 0) != packet.Length || Read(packet, 24) != 0 ||
            _registry.Resolve(Read(packet, 12)) is not { } r ||
            Read(packet, 20) != r.Definition || Read(packet, 36) != r.Plan.Fields.Length ||
            packet.Length != 40 + r.Plan.Size || (_object.HasValue && Read(packet,16) != _object))
        {
            RejectedPackets++;
            uint request = packet.Length >= 16 ? Read(packet,12) : 0;
            var kind = _registry.IsRetired(request) ? "retired_packet" : "rejected";
            log?.Invoke(_generation, "transport", kind, packet.Length < 40
                ? $"short size={packet.Length}" : $"request={request} definition={Read(packet,20)} object={Read(packet,16)} flags={Read(packet,24)} count={Read(packet,36)} size={packet.Length} header={Read(packet,0)}");
            return;
        }
        _object ??= Read(packet,16);
        int offset = 40;
        long sequence = ++_sequence;
        bool valid = true;
        int? count = null;
        lock (_gate)
        {
            foreach (var f in r.Plan.Fields)
            {
                var data = packet.Slice(offset, f.Size);
                offset += f.Size;
                string? text = null;
                double n = double.NaN;
                if (f.Kind == SimVarValueKind.String)
                {
                    int end = data.IndexOf((byte)0);
                    text = Encoding.Latin1.GetString(end < 0 ? data : data[..end]);
                }
                else n = BinaryPrimitives.ReadDoubleLittleEndian(data);
                if (text is null && (!double.IsFinite(n) ||
                    (f.Kind == SimVarValueKind.Int32 && (n < int.MinValue || n > int.MaxValue || n != Math.Truncate(n))) ||
                    (f.Id is SimVarIds.Pitch or SimVarIds.Latitude && Math.Abs(n) > 90) ||
                    (f.Id is SimVarIds.Bank or SimVarIds.Longitude && Math.Abs(n) > 180) ||
                    (f.Id is SimVarIds.NumberOfEngines or SimVarIds.PayloadStationCount &&
                        (n < 0 || n > int.MaxValue || n != Math.Truncate(n)))))
                {
                    _values[f.Key] = _values[f.Key] with { State = ReadingState.Invalid, Error = "invalid numeric payload" };
                    valid = false;
                    continue;
                }
                _values[f.Key] = new(f, n, text, now, sequence, ReadingState.Valid, null);
                if (f.Id is SimVarIds.Latitude or SimVarIds.Longitude) AirportPositionVersion = sequence;
                if (f.Id is SimVarIds.NumberOfEngines or SimVarIds.PayloadStationCount) count = (int)n;
            }
        }
        if (valid && ObserveField is { } observe)
            foreach (var f in r.Plan.Fields) observe(f, now.Tick);
        r.Last = now.Tick;
        r.Received = true;
        r.Silent = false;
        if (r.Plan.Period == WirePeriod.Once)
        {
            Retire(r);
            _discovered++;
            if (_discovered == 19) log?.Invoke(_generation, "session", "discovered", null);
            Expand(r.Plan.Fields[0], count);
        }
        var stats = r.Plan.Fields[0].Id switch
        {
            SimVarIds.Pitch => Rt, SimVarIds.GroundSpeed => Fast,
            SimVarIds.AmbientTemperature => Env, _ => null
        };
        if (valid) stats?.RecordRx(time.GetElapsedTime(0, now.Tick).TotalMilliseconds);
        else stats?.RecordInvalid();
        log?.Invoke(_generation, r.Plan.Name, valid ? "accepted" : "rejected", null);
    }
}
