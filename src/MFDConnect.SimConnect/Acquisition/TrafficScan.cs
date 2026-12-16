using System.Buffers.Binary;
using System.Runtime.InteropServices;
using System.Text;
using MFDConnect.Shared.Models.Map;

namespace MFDConnect.SimConnect.Acquisition;

// One owner (dispatch thread). No subscriptions per aircraft. Each optional field
// has a separate definition so rejected data cannot break position reports.
internal sealed partial class TrafficScan(TimeProvider clock, Func<bool> wanted,
    Action<TrafficResult> publish, uint radius = 20000, int budgetMs = 600, uint objectType = 2, bool diagnostics = false,
    Func<int>? demandEpoch = null, Action<TrafficSurvey>? survey = null, bool aiState = false)
{
    internal const uint Removed = 81120, Definition = 600000;
    internal const int Limit = 256;
    private static readonly UTF8Encoding StrictUtf8 = new(false,true);
    private static readonly (string Name,string Unit)[] Fields =
    [
        ("IS USER SIM","bool"), ("PLANE LATITUDE","degrees"), ("PLANE LONGITUDE","degrees"),
        ("PLANE ALTITUDE","feet"), ("PLANE HEADING DEGREES TRUE","degrees"),
        ("GROUND VELOCITY","knots"), ("TITLE",""), ("ATC ID","")
    ];
    private readonly Dictionary<uint,int> _registration = [], _requests = [];
    private readonly HashSet<int> _disabled = [], _rejected = [];
    private readonly Dictionary<uint,MapTrafficContact> _positions = [];
    private readonly Dictionary<(int,uint),object> _extras = [];
    private readonly HashSet<(int,uint)> _indices = [];
    private readonly uint[] _totals = new uint[survey!=null && aiState ? 7 : 6];
    private readonly HashSet<uint> _self = [];
    private uint _request = 1000000, _first;
    private bool _registered, _active, _pending, _invalid;
    private int _generation, _received;
    private long _start, _sequence;
    private uint? _user;
    private TrafficResult? _last;
    private readonly int[] _raw = new int[survey!=null && aiState ? 7 : 6];
    private readonly Dictionary<string,int> _reasons = [];
    private readonly HashSet<uint> _rawIds = [];
    private readonly byte[] _salt = System.Security.Cryptography.RandomNumberGenerator.GetBytes(16);
    private int _epoch, _expired;
    private bool _partial;
    private double _userLat, _userLon;
    private readonly Dictionary<uint,MapTrafficContact> _history = [];
    private readonly HashSet<uint> _excluded = [];
    private int _late, _demand, _removals;
    private double _firstMs = -1, _lastMs = -1;
    private bool Measuring => survey != null;
    private bool Tracing => diagnostics || Measuring || TrafficTrace.Enabled;
    private int Slots => Measuring && aiState ? 7 : 6;
    private void Note(string reason)
    {
        if (Tracing) _reasons[reason] = _reasons.GetValueOrDefault(reason)+1;
    }
    private string Alias(uint id) => Convert.ToHexString(
        System.Security.Cryptography.HMACSHA256.HashData(_salt,BitConverter.GetBytes(id)),0,5);
    private string Summary(MapTrafficContact[]? contacts)
    {
        var count=contacts?.Length;
        var current=contacts ?? [];
        var age=current.Length==0 ? "NA" :
            (clock.GetUtcNow()-current.Min(c=>c.ObservedAtUtc!.Value)).TotalMilliseconds.ToString("F0");
        var slots = string.Join(",", _raw.Select((n,i)=>$"{n}/{_totals[i]}"));
        var ids = string.Join(",", _rawIds.Take(12).Select(id=> Alias(id) +
            (id==_user ? ":own" : _positions.ContainsKey(id) ? ":pos" : ":skip")));
        return $"requests={_demand} slots={slots} firstMs={_firstMs:F0} lastMs={_lastMs:F0} " +
            $"lateTotal={_late} removed={_removals} expired={_expired} decoded={_positions.Count} published={count?.ToString() ?? "NA"} " +
            $"maxAgeMs={age} headings={current.Count(c=>c.HeadingTrueDegrees!=null)} titles={current.Count(c=>c.AircraftModel!=null)} " +
            $"speeds={current.Count(c=>c.GroundSpeedKnots!=null)} callsigns={current.Count(c=>c.Callsign!=null)} " +
            $"unknown={count?.ToString() ?? "NA"} ids={ids} reasons=" +
            string.Join(",",_reasons.Select(pair=>$"{pair.Key}:{pair.Value}"));
    }

    internal void Reset(int generation)
    {
        if (_active) Send(null,"RESET");
        _generation = generation;
        _pending = _active = false;
        _last = null;
        _history.Clear();
        _requests.Clear();
        _probe?.Reset();
    }

    private void Send(MapTrafficContact[]? contacts,string status)
    {
        var detail = Tracing ? Summary(contacts) : "";
        _last = new(_generation,_sequence,status,contacts,_received,_totals[1],detail);
        if (TrafficTrace.Enabled && status!="REMOVED") TrafficTrace.Write($"scan g={_generation} seq={_sequence} {status} {detail}");
        publish(_last);
    }

    internal void Tick(ISimConnectTransport api, Reception now)
    {
        if (now.Generation != _generation) return;
        int epoch = demandEpoch?.Invoke() ?? 0;
        if (_epoch!=epoch) { Reset(now.Generation); _epoch=epoch; }
        if (!wanted())
        {
            if (_active) Reset(now.Generation);
            return;
        }
        if (!_registered)
        {
            _registered = true;
            if (radius is 0 or > 200000) { _disabled.Add(1); }
            try { _registration[api.Event(Removed,"ObjectRemoved")] = -1; }
            catch (Exception e) when (TransportError(e)) { if (_probe!=null) _probe.RemovedFailed=true; }
            if (Measuring)
            {
                try { _registration[api.Event(Added,"ObjectAdded")] = -2; }
                catch (Exception e) when (TransportError(e)) { _probe!.AddedFailed=true; }
                if (aiState)
                {
                    try { _registration[api.Add(Definition+6,"AI TRAFFIC STATE","",true)] = 6; }
                    catch (Exception e) when (TransportError(e)) { _disabled.Add(6); }
                }
            }
            for (int i=0;i<Fields.Length;i++)
            {
                int slot = Math.Max(1,i-2);
                var (name,unit) = Fields[i];
                try { _registration[api.Add(Definition+(uint)slot,name,unit,unit=="")] = slot; }
                catch (Exception e) when (TransportError(e)) { _disabled.Add(slot); }
            }
        }
        if (_disabled.Contains(1))
        {
            if (!_active || _last?.Status != "DEFINITION") Send(null,"DEFINITION");
            _active = true;
            return;
        }
        double elapsed = clock.GetElapsedTime(_start,now.Tick).TotalMilliseconds;
        if (_pending && elapsed >= budgetMs)
        {
            _pending = false;

            if (!_user.HasValue) Note("noUser");
            if (elapsed>1500) Note("timeout");
            if (_received==0 || _received!=_totals[1]) Note("missingPositions");
            if (_self.Any(id=>id!=_user) || (_user.HasValue && _positions.ContainsKey(_user.Value)))
            {
                Note("ownConflict");
                _invalid=true;
            }
            if (_invalid || elapsed>1500 || !_user.HasValue || (_history.Count==0 && _received!=_totals[1]))
            {
                _history.Clear();
                Send(null, _invalid ? "INVALID" : "INCOMPLETE");
            }
            else
            {
                object? Get(int slot,uint id) => _disabled.Contains(slot) || _rejected.Contains(slot) ? null : _extras.GetValueOrDefault((slot,id));
                _partial |= _received==0 || _received!=_totals[1];
                _history.Remove(_user.Value);
                foreach (var id in _history.Keys.ToArray())
                {
                    if (now.Utc - _history[id].ObservedAtUtc >= TimeSpan.FromSeconds(15))
                    { _history.Remove(id); _expired++; }
                }
                foreach (var (id,c) in _positions)
                {
                    if (_removed.Contains(id) || _excluded.Contains(id)) continue;
                    if (c.LatitudeDegrees==_userLat && c.LongitudeDegrees==_userLon)
                        Note("sameLatLon");
                    // Reject implausible remote zeroes only when outside the requested area.
                    if (Distance(_userLat,_userLon,c.LatitudeDegrees,c.LongitudeDegrees)>radius+1000)
                    {
                        Note("outsideRadius");
                        _probe?.Outside.Add(id);
                        _history.Remove(id);
                        _partial=true;
                        continue;
                    }
                    _history[id]=c with
                    {
                        HeadingTrueDegrees = Get(2,id) as double?,
                        GroundSpeedKnots = Get(3,id) as double?,
                        AircraftModel = Get(4,id) as string,
                        Callsign = Get(5,id) as string
                    };
                }
                if (!_partial)
                    foreach (var id in _history.Keys.Where(id=>!_positions.ContainsKey(id)).ToArray())
                        _history.Remove(id);
                if (_history.Count>Limit)
                {
                    _history.Clear();
                    Note("historyLimit");
                    Send(null,"INVALID");
                }
                else if (_partial && _history.Count==0) Send(null,"INCOMPLETE");
                else Send(_history.Values.ToArray(),_partial ? "DEGRADED" : "OK");
            }
            if (survey != null) survey(Snapshot(now,elapsed));
        }
        if (_active && elapsed < 1000) return;
        _active = _pending = true;
        _start = now.Tick;
        _sequence++;
        _probe?.Begin();
        _partial = _invalid = false;
        _excluded.Clear(); _expired=0;
        _rejected.Clear();
        Array.Clear(_raw); _rawIds.Clear(); _reasons.Clear();
        _firstMs = _lastMs = -1;
        _demand = _removals = 0;
        foreach (var slot in _disabled) Note($"disabled{slot}");
        _received = 0;
        _user = null;
        _removed.Clear(); _indices.Clear(); _positions.Clear(); _extras.Clear(); _self.Clear();
        Array.Clear(_totals);
        _requests.Clear();
        _first = _request;
        _request += (uint)Slots;
        for (int slot = 0;slot<Slots;slot++)
        {
            if (_disabled.Contains(slot)) continue;
            try
            {
                uint send = api.Nearby(_first+(uint)slot,Definition+(uint)Math.Max(slot,1),
                    slot==0 ? 0 : radius, slot==0 ? 0u : objectType);
                _demand++;
                _requests[send] = slot;
            }
            catch (Exception e) when (TransportError(e)) { Note($"send{slot}"); Reject(slot); }
        }
    }

    internal static double Distance(double lat,double lon,double otherLat,double otherLon)
    {
        const double rad = Math.PI / 180;
        var a = Math.Pow(Math.Sin((lat-otherLat)*rad/2),2) +
            Math.Cos(lat*rad)*Math.Cos(otherLat*rad)*Math.Pow(Math.Sin((lon-otherLon)*rad/2),2);
        return 12742000*Math.Asin(Math.Sqrt(Math.Clamp(a,0,1)));
    }

    private static bool TransportError(Exception e) => e is COMException or ArgumentException or
        InvalidOperationException or NotSupportedException or EntryPointNotFoundException;
    private void Reject(int slot)
    {
        if (slot <= 1) _invalid = true;
        else _rejected.Add(slot);
    }

    internal bool Fault(uint send, uint code = 0)
    {
        if (_registration.TryGetValue(send,out int slot))
        {
            Note($"registration{slot}-{code}");
            if (_probe != null && slot==-2) _probe.AddedFailed=true;
            if (_probe != null && slot==-1) _probe.RemovedFailed=true;
            if (slot >= 0) { _disabled.Add(slot); Reject(slot); }
            return true;
        }
        if (!_requests.TryGetValue(send,out slot)) return false;
        Note($"request{slot}-{code}");
        Reject(slot);
        return true;
    }

    private static uint U(ReadOnlySpan<byte> b,int offset) => BinaryPrimitives.ReadUInt32LittleEndian(b[offset..]);
    private static double D(ReadOnlySpan<byte> b,int offset) => BinaryPrimitives.ReadDoubleLittleEndian(b[offset..]);
    private string Key(uint id) => $"{_generation}/{id}";

    internal void Receive(ReadOnlySpan<byte> b,Reception now)
    {
        if (!_active) return;
        if (now.Generation != _generation) { Note("generation"); return; }
        if (b.Length<24 || U(b,0)!=b.Length) { Note("length"); return; }
        if (_probe!=null && U(b,8)==5 && U(b,16) is Added or Removed)
        {
            uint eventId=U(b,20);
            _probe.Event(eventId,U(b,16)==Added,b.Length>=28 ? U(b,24) : null,
                _history.ContainsKey(eventId) || _positions.ContainsKey(eventId),now.Utc);
        }
        if (U(b,8)==5 && U(b,16)==Removed)
        {
            uint removed=U(b,20);
            _removals++;
            _history.Remove(removed);
            if (_pending) { if (_removed.Count < Limit) _removed.Add(removed); else _invalid=true; }
            if (_last?.Contacts is { } prior && prior.Any(c=>c.ContactId==Key(removed)))
            {
                var rest = prior.Where(c=>c.ContactId!=Key(removed)).ToArray();
                if (_last.Status=="DEGRADED")
                    Send(rest.Length==0 ? null : rest, rest.Length==0 ? "INCOMPLETE" : "DEGRADED");
                else Send(rest,"REMOVED");
            }
            return;
        }
        if (U(b,8)!=9) return;
        if (b.Length<40) { Note("header"); return; }
        if (!_pending || U(b,12)-_first>=Slots) { _late++; return; }
        int slot=(int)(U(b,12)-_first);
        if (Tracing)
        {
            _raw[slot]++;
            _probe?.Bytes(b.Length);
            if (slot==1 && _rawIds.Count<Limit) _rawIds.Add(U(b,16));
            _lastMs=clock.GetElapsedTime(_start,now.Tick).TotalMilliseconds;
            if (_firstMs<0) _firstMs=_lastMs;
        }
        if (_disabled.Contains(slot)) return;
        uint id=U(b,16), entry=U(b,28), total=U(b,32);
        string? failure = U(b,20)!=Definition+Math.Max(slot,1) ? "definition" :
            U(b,24)!=0 ? "flags" : U(b,36)!=(slot<=1 ? 4 : 1) ? "fields" :
            b.Length!=(slot<=1 ? 72 : slot>=4 ? 296 : 48) ? "size" :
            total is 0 or > Limit ? "limit" : entry==0 || entry>total ? "index" :
            _totals[slot]!=0 && _totals[slot]!=total ? "total" :
            !_indices.Add((slot,entry)) ? "duplicate" : null;
        if (_probe!=null && slot==1) _probe.Position(id,b,now,failure,total);
        if (failure!=null) { Note($"{failure}{slot}"); Reject(slot); return; }
        _totals[slot]=total;
        if (slot==0)
        {
            if (total!=1 || D(b,40)!=1) { Note("user"); _invalid=true; }
            else
            {
                if (_probe!=null) _probe.Own=Point.Read(b,now);
                _userLat=D(b,48); _userLon=D(b,56);
                if (_userLat is >= -90 and <= 90 && _userLon is >= -180 and <= 180) _user=id;
                else { Note("userPosition"); _invalid=true; }
            }
            return;
        }
        if (slot==1)
        {
            _received++;
            if (_removed.Contains(id)) { Note("removed"); _partial=true; return; }
            double own=D(b,40), lat=D(b,48), lon=D(b,56), alt=D(b,64);
            if (own==1) { if (!_self.Add(id)) { Note("duplicateSelf"); _invalid=true; } return; }
            if (own!=0 || !(lat is >= -90 and <= 90 && lon is >= -180 and <= 180 &&
                alt is >= -2000 and <= 500000) || !_positions.TryAdd(id,
                new(Key(id),lat,lon,AltitudeFeet:alt,Tag:"UNKNOWN",ObservedAtUtc:now.Utc)))
            {
                Note(own!=0 ? "identity" : _positions.ContainsKey(id) ? "duplicateID" : "coordinates");
                _partial=true;
                _excluded.Add(id);
                _history.Remove(id);
                _positions.Remove(id);
            }
            return;
        }
        if (slot<4)
        {
            double n=D(b,40);
            if (slot==2 ? n is >=0 and <=360 : n is >=0 and <=10000)
                _extras.TryAdd((slot,id),slot==2 ? n%360 : n);
            return;
        }
        var bytes=b[40..];
        if (slot==6)
        {
            _extras.TryAdd((slot,id),ProbeState.ReadState(bytes));
            return;
        }
        int end=bytes.IndexOf((byte)0);
        if (end<=0 || (slot==5 && end>32)) { Note($"text{slot}"); return; }
        try
        {
            var value=StrictUtf8.GetString(bytes[..end]).Trim();
            if (value.Length==0 || value.Any(char.IsControl)) { Note($"text{slot}"); return; }
            _extras.TryAdd((slot,id),value);
        }
        catch (DecoderFallbackException) { Note($"encoding{slot}"); }
    }
    private readonly HashSet<uint> _removed = [];
}

internal sealed record TrafficResult(int Generation,long Sequence,string Status,
    MapTrafficContact[]? Contacts,int Received,uint Expected,string Detail);
