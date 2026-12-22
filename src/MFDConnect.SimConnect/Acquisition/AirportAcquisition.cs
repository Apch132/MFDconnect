using System.Buffers.Binary;
using System.Collections.Immutable;
using System.Diagnostics;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Text;
using MFDConnect.Shared.Contracts;
using MFDConnect.Shared.Models.Map;

namespace MFDConnect.SimConnect.Acquisition;

// MSFS 2024 SimConnect.h (packed C++ layout). The public RECV_ID page also lists the
// experimental PICK slot; the retail header omits it. IsListItem is DWORD, not C++ bool.
internal sealed class AirportAcquisition(TimeProvider clock, ICivilAirportFeed feed)
{
    internal const uint AirportList = 18, FacilityData = 28, FacilityEnd = 29, FacilityConflict = 30;
    private const int ListHeader = 28, AirportStride = 36, FacilityHeader = 40;
    private const uint AirportType = 0, RunwayType = 1, FrequencyType = 3, PavementType = 23,
        ApproachLightsType = 24, VasiType = 25;
    private const int InventoryLimit = 48, PacketLimit = 128, RowLimit = 8192, ChildLimit = 256,
        MaxInFlight = 3, RequestInterval = 150, ListTimeout = 5000, DetailTimeout = 4000,
        ListRefresh = 15000, ListLifetime = 35000, DetailRefresh = 60000, DetailLifetime = 120000;
    private static readonly double RegionLimit = Math.Pow(Math.Sin(120d / 3440.065 / 2), 2);
    // The projected terrain shows runways up to 24 NM away; refresh optional children
    // with an approach margin. First looks still fill distant airports' NRST charts.
    private static readonly double EnrichmentRefreshLimit = Math.Pow(Math.Sin(30d / 3440.065 / 2), 2);

    private enum Part { Main, Secondary, PrimaryRight, SecondaryRight }
    private static readonly Part[] Parts = Enum.GetValues<Part>();
    private static uint Definition(Part part) => 910000010u + (uint)part;
    private static IEnumerable<string> Fields(Part part)
    {
        yield return "OPEN AIRPORT";
        foreach (var field in new[] { "LATITUDE", "LONGITUDE", "ICAO", "REGION", "N_RUNWAYS" })
            yield return field;
        if (part == Part.Main)
        {
            yield return "NAME64";
            yield return "N_FREQUENCIES";
        }
        yield return "OPEN RUNWAY";
        if (part == Part.Main)
            foreach (var field in new[] { "LATITUDE", "LONGITUDE", "ALTITUDE", "HEADING", "LENGTH", "WIDTH", "SURFACE" })
                yield return field;
        foreach (var field in new[] { "PRIMARY_NUMBER", "PRIMARY_DESIGNATOR", "SECONDARY_NUMBER", "SECONDARY_DESIGNATOR" })
            yield return field;
        if (part == Part.Main)
        {
            yield return "TRUE_SLOPE";
            yield return "EDGE_LIGHTS";
            yield return "CENTER_LIGHTS";
        }
        else
        {
            foreach (var field in new[] { "LATITUDE", "LONGITUDE", "HEADING", "LENGTH", "WIDTH" })
                yield return field;
        }
        // The wire kinds PAVEMENT, APPROACH_LIGHTS and VASI do not identify the end/side.
        // Request only one named child of each kind per definition, so its identity survives
        // missing children and reordered packets. Attachment requires the actual runway parent.
        if (part is Part.Main or Part.Secondary)
        {
            string end = part == Part.Main ? "PRIMARY" : "SECONDARY";
            foreach (var field in Child(end + "_THRESHOLD", "LENGTH", "ENABLE"))
                yield return field;
            foreach (var field in Child(end + "_APPROACH_LIGHTS", "SYSTEM", "STROBE_COUNT",
                "HAS_END_LIGHTS", "HAS_REIL_LIGHTS", "HAS_TOUCHDOWN_LIGHTS", "ON_GROUND",
                "ENABLE", "OFFSET", "SPACING", "SLOPE"))
                yield return field;
        }
        string vasi = part switch
        {
            Part.Main => "PRIMARY_LEFT_VASI",
            Part.Secondary => "SECONDARY_LEFT_VASI",
            Part.PrimaryRight => "PRIMARY_RIGHT_VASI",
            _ => "SECONDARY_RIGHT_VASI"
        };
        foreach (var field in Child(vasi, "TYPE", "BIAS_X", "BIAS_Z", "SPACING", "ANGLE"))
            yield return field;
        yield return "CLOSE RUNWAY";
        if (part == Part.Main)
            foreach (var field in Child("FREQUENCY", "TYPE", "FREQUENCY", "NAME"))
                yield return field;
        yield return "CLOSE AIRPORT";

        static IEnumerable<string> Child(string name, params string[] fields) =>
            ["OPEN " + name, .. fields, "CLOSE " + name];
    }

    private sealed class Slot
    {
        internal uint Id;
        internal long Next;
        internal int Failures;
    }

    private sealed class Entry(CivilAirport airport, long listedAt)
    {
        internal CivilAirport Airport = airport;
        internal long ListedAt = listedAt;
        internal long? NameAt, RunwayCountAt, RunwaysCompleteAt, FrequenciesCompleteAt;
        internal Dictionary<uint, CachedRunway> Runways = [];
        internal readonly Dictionary<(int Type, uint Hertz), long> FrequencySeen = [];
        internal readonly Slot[] Slots = [new(), new(), new(), new()];
    }

    private sealed class Inventory(uint id, long deadline)
    {
        internal readonly uint Id = id;
        internal readonly long Deadline = deadline;
        internal readonly Dictionary<string, CivilAirport> Airports = new(StringComparer.Ordinal);
        internal readonly HashSet<uint> Parts = [];
        internal uint Total, Rows;
        internal bool Partial;
    }

    private readonly record struct Header(uint Unique, uint Parent, bool Listed, uint Index, uint Count);
    private sealed record Root(uint Unique, int? Runways, string? Name, int? Frequencies);
    private sealed record CachedRunway(CivilRunway Runway, long Seen);
    private sealed record RunwayRow(Header Header, CivilRunway Runway);
    private sealed record FrequencyRow(Header Header, int Type, uint Hertz, string? Name);
    private sealed record ChildRow(uint Parent, uint Type, double? Threshold = null,
        CivilApproachLights? Approach = null, CivilVasi? Vasi = null);

    private sealed class Detail(Entry entry, Part part, long deadline)
    {
        internal readonly Entry Entry = entry;
        internal readonly Part Part = part;
        internal readonly long Deadline = deadline;
        internal Root? Root;
        internal bool Ambiguous;
        internal readonly HashSet<RunwayRow> Runways = [];
        internal readonly HashSet<FrequencyRow> Frequencies = [];
        internal readonly HashSet<ChildRow> Children = [];
    }

    private readonly Dictionary<string, Entry> _entries = new(StringComparer.Ordinal);
    private readonly Dictionary<uint, Detail> _active = [];
    private readonly Dictionary<uint, Part> _definitionSends = [];
    private readonly Dictionary<uint, uint> _requestSends = [];
    private readonly HashSet<Part> _disabled = [];
    private uint _nextId = 910000100;
    private int _epoch = -1, _definitionIndex;
    private long _nextList, _nextDetail, _nextExpiry;
    private bool _missingListExport, _missingDetailExport;
    private Inventory? _inventory;
    private DateTimeOffset? _inventoryAt;
    private string? _inventoryFailure;

    internal void Position(double latitude, double longitude) => feed.Position(latitude, longitude);
    internal void Reset()
    {
        CancelRequests();
        _epoch = -1;
        _entries.Clear();
        _inventoryAt = null;
        _inventoryFailure = null;
        feed.Reset();
    }

    private void CancelRequests()
    {
        foreach (var request in _active.Values) request.Entry.Slots[(int)request.Part].Id = 0;
        _active.Clear();
        _inventory = null;
        _nextList = _nextDetail = _nextExpiry = 0;
    }

    private void Publish(CivilAirportDemand demand)
    {
        var airports = Ranked(demand).Select(entry => entry.Airport).ToImmutableArray();
        var status = airports.IsEmpty
            ? _inventoryFailure ?? (_inventoryAt.HasValue ? "NO AIRPORTS" : "AIRPORTS LOADING")
            : _inventoryFailure != null || airports.Any(a => !a.DetailAvailable) ? "AIRPORTS PART" : "AIRPORTS";
        feed.Publish(_epoch, new(airports, status, _inventoryAt));
    }

    private IEnumerable<Entry> Ranked(CivilAirportDemand demand) =>
        _entries.Values.OrderBy(e => Distance(e.Airport, demand)).ThenBy(e => e.Airport.Key, StringComparer.Ordinal);

    private void Remember(uint packet, uint request)
    {
        if (_requestSends.Count >= 512) _requestSends.Remove(_requestSends.Keys.First());
        _requestSends[packet] = request;
    }

    internal bool Fault(uint sent, uint code, Reception now)
    {
        var demand = feed.Demand;
        if (_definitionSends.TryGetValue(sent, out var part))
        {
            _disabled.Add(part);
            foreach (var (id, work) in _active.ToArray())
                if (work.Part == part) Finish(id, now, false, false);
            if (part == Part.Main) MarkUnavailable();
        }
        else if (_requestSends.Remove(sent, out var request))
        {
            if (demand is { } currentDemand && currentDemand.Epoch == _epoch)
            {
                if (_inventory?.Id == request)
                    FinishInventory(currentDemand, now, "AIRPORT LIST N/A");
                else Finish(request, now, false);
            }
        }
        else return false;
        if (demand is { } current && current.Epoch == _epoch) Publish(current);
        Trace.TraceWarning("SimConnect airport facility request rejected: {0}", code);
        return true;
    }

    internal void Tick(ISimConnectTransport api, Reception now)
    {
        if (feed.Demand is not { } demand) return;
        long ms = Ms(now);
        bool changed = false;
        if (_epoch != demand.Epoch)
        {
            CancelRequests();
            _epoch = demand.Epoch;
            _inventoryFailure = null;
            foreach (var (key, entry) in _entries.ToArray())
                if (Distance(entry.Airport, demand) > RegionLimit) _entries.Remove(key);
            if (_entries.Count == 0) _inventoryAt = null;
            changed = true;
        }

        if (ms >= _nextExpiry)
        {
            _nextExpiry = ms + 1000;
            changed |= Expire(ms);
        }

        if (_definitionIndex < Parts.Length && !_missingDetailExport)
        {
            var part = Parts[_definitionIndex++];
            try
            {
                foreach (string field in Fields(part))
                    _definitionSends[api.FacilityDefinition(Definition(part), field)] = part;
            }
            catch (Exception ex) when (IsFacilityError(ex))
            {
                _disabled.Add(part);
                if (ex is EntryPointNotFoundException or NotSupportedException) _missingDetailExport = true;
                if (part == Part.Main) MarkUnavailable();
                Trace.TraceWarning("SimConnect airport definition unavailable: {0}", ex.Message);
                changed = true;
            }
        }

        if (_inventory is { } list && ms >= list.Deadline)
        {
            FinishInventory(demand, now, "AIRPORT LIST TIMEOUT");
            changed = true;
        }
        if (_active.Count > 0)
            foreach (var (id, work) in _active.ToArray())
                if (ms >= work.Deadline) changed |= Finish(id, now, false);

        if (_inventory == null && ms >= _nextList && !_missingListExport)
        {
            uint id = ++_nextId;
            _nextList = ms + ListRefresh;
            try
            {
                Remember(api.FacilityList(0, id), id); // SDK's regional AIRPORT list (EX1).
                _inventory = new(id, ms + ListTimeout);
            }
            catch (Exception ex) when (IsFacilityError(ex))
            {
                _missingListExport = ex is EntryPointNotFoundException or NotSupportedException;
                _inventoryFailure = "AIRPORT LIST N/A";
                _nextList = ms + ListTimeout;
                Trace.TraceWarning("SimConnect airport list unavailable: {0}", ex.Message);
                changed = true;
            }
        }

        if (!_missingDetailExport && _active.Count < MaxInFlight && ms >= _nextDetail && _entries.Count != 0)
        {
            _nextDetail = ms + RequestInterval;
            changed |= RequestDetail(api, demand, now, ms);
        }
        if (changed) Publish(demand);
    }

    private bool Expire(long ms)
    {
        bool changed = false;
        foreach (var (key, entry) in _entries.ToArray())
        {
            if (ms - entry.ListedAt >= ListLifetime)
            {
                _entries.Remove(key);
                foreach (var slot in entry.Slots)
                    if (slot.Id != 0) _active.Remove(slot.Id);
                changed = true;
                _inventoryFailure ??= "AIRPORT LIST STALE";
                continue;
            }

            var airport = entry.Airport;
            var staleRunways = entry.Runways.Where(r => Expired(r.Value.Seen, ms)).Select(r => r.Key).ToArray();
            var staleFrequencies = ExpiredKeys(entry.FrequencySeen, ms);
            bool expiredName = Expired(entry.NameAt, ms);
            bool expiredRunwayCount = Expired(entry.RunwayCountAt, ms);
            bool expiredRunwayList = Expired(entry.RunwaysCompleteAt, ms);
            bool expiredFrequencyList = Expired(entry.FrequenciesCompleteAt, ms);
            if (!expiredName && !expiredRunwayCount && !expiredRunwayList && !expiredFrequencyList &&
                staleRunways.Length == 0 && staleFrequencies.Length == 0)
                continue;

            if (expiredName) entry.NameAt = null;
            if (expiredRunwayCount) entry.RunwayCountAt = null;
            if (expiredRunwayList) entry.RunwaysCompleteAt = null;
            if (expiredFrequencyList) entry.FrequenciesCompleteAt = null;
            foreach (var runway in staleRunways) entry.Runways.Remove(runway);
            foreach (var frequency in staleFrequencies) entry.FrequencySeen.Remove(frequency);
            if (staleRunways.Length > 0) airport = SetRunways(airport, entry.Runways);
            entry.Airport = airport with
            {
                Name = expiredName ? null : airport.Name,
                RunwayCount = expiredRunwayCount ? null : airport.RunwayCount,
                RunwayState = expiredRunwayList || staleRunways.Length > 0
                    ? airport.Runways.IsEmpty ? CivilAirportRunwayState.Unavailable : CivilAirportRunwayState.Partial
                    : airport.RunwayState,
                TowerHz = expiredFrequencyList ? null : airport.TowerHz,
                TowerState = expiredFrequencyList ? CivilAirportTowerState.Unavailable : airport.TowerState,
                Frequencies = staleFrequencies.Length == 0 ? airport.Frequencies :
                    [.. airport.Frequencies.Where(r => entry.FrequencySeen.ContainsKey((r.Type, r.Hertz)))],
                DetailAvailable = airport.DetailAvailable && !expiredRunwayList && !expiredFrequencyList && staleRunways.Length == 0
            };
            changed = true;
        }
        return changed;
    }

    private static bool Expired(long? observed, long ms) =>
        observed.HasValue && ms - observed.Value >= DetailLifetime;

    private static T[] ExpiredKeys<T>(Dictionary<T, long> observed, long ms) where T : notnull =>
        observed.Where(item => Expired(item.Value, ms)).Select(item => item.Key).ToArray();

    private bool RequestDetail(ISimConnectTransport api, CivilAirportDemand demand, Reception now, long ms)
    {
        var ranked = Ranked(demand).ToArray();
        foreach (var part in Parts)
        {
            if ((int)part >= _definitionIndex || _disabled.Contains(part)) continue;
            foreach (var entry in ranked.OrderBy(e => e.Slots[(int)part].Failures))
            {
                var slot = entry.Slots[(int)part];
                if (slot.Id != 0 || slot.Next > ms ||
                    part != Part.Main && (entry.Airport.Runways.IsEmpty || entry.Slots[0].Id != 0 ||
                        slot.Next != 0 && Distance(entry.Airport, demand) > EnrichmentRefreshLimit))
                    continue;
                uint id = ++_nextId;
                _active.Add(id, new(entry, part, ms + DetailTimeout));
                slot.Id = id;
                try
                {
                    Remember(api.AirportDetail(Definition(part), id, entry.Airport.Ident, entry.Airport.Region), id);
                    return false;
                }
                catch (Exception ex) when (IsFacilityError(ex))
                {
                    if (ex is EntryPointNotFoundException or NotSupportedException)
                    {
                        _missingDetailExport = true;
                        MarkUnavailable();
                    }
                    Trace.TraceWarning("SimConnect airport detail unavailable: {0}", ex.Message);
                    return Finish(id, now, false);
                }
            }
        }
        return false;
    }

    private void MarkUnavailable()
    {
        foreach (var entry in _entries.Values)
            entry.Airport = MarkUnavailable(entry.Airport);
    }

    private static CivilAirport MarkUnavailable(CivilAirport airport) => airport with
    {
        RunwayState = airport.RunwayState == CivilAirportRunwayState.Unknown
            ? CivilAirportRunwayState.Unavailable : airport.RunwayState,
        TowerState = airport.TowerState == CivilAirportTowerState.Unknown
            ? CivilAirportTowerState.Unavailable : airport.TowerState
    };

    private static bool IsFacilityError(Exception ex) => ex is COMException or InvalidOperationException or
        ArgumentException or NotSupportedException or EntryPointNotFoundException or IOException;

    internal void Receive(ReadOnlySpan<byte> packet, Reception now)
    {
        if (packet.Length < 16 || U(packet, 0) != packet.Length ||
            feed.Demand is not { } demand || demand.Epoch != _epoch) return;
        uint kind = U(packet, 8), id = U(packet, 12);
        if (kind == AirportList && _inventory is { } inventory && inventory.Id == id)
        {
            if (Ms(now) >= inventory.Deadline)
            {
                FinishInventory(demand, now, "AIRPORT LIST TIMEOUT");
                Publish(demand);
                return;
            }
            Append(packet, inventory);
            if (inventory.Total != 0 && inventory.Parts.Count == inventory.Total)
            {
                FinishInventory(demand, now, inventory.Partial ? "AIRPORT LIST PART" : null);
                Publish(demand);
            }
            return;
        }
        if (!_active.TryGetValue(id, out var work)) return;
        if (Ms(now) >= work.Deadline)
        {
            Finish(id, now, false);
            Publish(demand);
        }
        else if (kind == FacilityEnd && packet.Length == 16 || kind == FacilityConflict)
        {
            Finish(id, now, kind == FacilityEnd, kind == FacilityEnd);
            Publish(demand);
        }
        else if (kind == FacilityData && packet.Length >= FacilityHeader) ReadDetail(packet, work);
    }

    private static void Append(ReadOnlySpan<byte> packet, Inventory inventory)
    {
        if (packet.Length < ListHeader) { inventory.Partial = true; return; }
        uint rows = U(packet, 16), index = U(packet, 20), total = U(packet, 24);
        if (total is 0 or > PacketLimit || index >= total || inventory.Total != 0 && inventory.Total != total)
        {
            inventory.Partial = true;
            return;
        }
        if (!inventory.Parts.Add(index)) return;
        inventory.Total = total;
        // The SDK exposes a trailing array; read only whole entries, tolerate trailing bytes.
        uint available = Math.Min((uint)((packet.Length - ListHeader) / AirportStride), RowLimit - inventory.Rows);
        uint readable = Math.Min(rows, available);
        inventory.Partial |= readable != rows;
        inventory.Rows += readable;
        for (int i = 0; i < readable; i++)
        {
            var row = packet.Slice(ListHeader + i * AirportStride, AirportStride);
            string? ident = Code(row[..9], 8), region = Code(row.Slice(9, 3), 2);
            // SIMCONNECT_DATA_FACILITY_AIRPORT already supplies field elevation in meters.
            double lat = D(row, 12), lon = D(row, 20), elev = D(row, 28) / 0.3048;
            if (ident is null or "" || region == null || !Valid(lat, lon) || !double.IsFinite(elev))
            {
                inventory.Partial = true;
                continue;
            }
            var airport = new CivilAirport(ident, region, lat, lon, elev);
            if (!inventory.Airports.TryAdd(airport.Key, airport) && inventory.Airports[airport.Key] != airport)
                inventory.Partial = true;
        }
    }

    private void FinishInventory(CivilAirportDemand demand, Reception now, string? failure)
    {
        var inventory = _inventory!;
        _inventory = null;
        _inventoryFailure = failure;
        if (failure != null) _nextList = Ms(now) + ListTimeout;
        var listed = inventory.Airports;
        if (failure == null || listed.Count > 0) _inventoryAt = now.Utc;
        IEnumerable<CivilAirport> candidates = listed.Values;
        if (failure != null) candidates = candidates.Concat(_entries.Where(e => !listed.ContainsKey(e.Key)).Select(e => e.Value.Airport));

        var selected = candidates.Select(a => (Airport: a, Distance: Distance(a, demand)))
            .Where(item => item.Distance <= RegionLimit)
            .OrderBy(item => item.Distance).ThenBy(item => item.Airport.Key, StringComparer.Ordinal)
            .Take(InventoryLimit).Select(item => item.Airport).ToArray();
        var previous = new Dictionary<string, Entry>(_entries);
        _entries.Clear();
        foreach (var airport in selected)
        {
            if (previous.TryGetValue(airport.Key, out var entry) &&
                Near(entry.Airport.Latitude, entry.Airport.Longitude, airport.Latitude, airport.Longitude))
            {
                if (listed.ContainsKey(airport.Key)) entry.ListedAt = Ms(now);
                entry.Airport = entry.Airport with
                {
                    Latitude = airport.Latitude, Longitude = airport.Longitude, ElevationFeet = airport.ElevationFeet
                };
                _entries.Add(airport.Key, entry);
            }
            else
            {
                var next = _missingDetailExport || _disabled.Contains(Part.Main) ? MarkUnavailable(airport) : airport;
                _entries.Add(airport.Key, new(next, Ms(now)));
            }
        }
        foreach (var (id, work) in _active.ToArray())
            if (_entries.GetValueOrDefault(work.Entry.Airport.Key) != work.Entry) _active.Remove(id);
    }

    private bool Finish(uint id, Reception now, bool ended, bool trustRecords = true)
    {
        if (!_active.Remove(id, out var work)) return false;
        var slot = work.Entry.Slots[(int)work.Part];
        slot.Id = 0;
        var prior = work.Entry.Airport;
        long ms = Ms(now);
        bool complete = false;
        if (trustRecords && !work.Ambiguous && work.Root is { } root)
        {
            var rows = ByIndex(work.Runways.Where(r => IsChild(r.Header, root, root.Runways)), r => r.Header)
                .ToArray();
            // Reused parent IDs cannot identify children, but do not invalidate the footprints.
            var repeatedParents = rows.GroupBy(r => r.Header.Unique).Where(g => g.Count() > 1)
                .Select(g => g.Key).ToHashSet();
            bool gotRunways = ended && root.Runways == rows.Length;
            if (work.Part == Part.Main)
            {
                var frequencies = ByIndex(work.Frequencies.Where(r => IsChild(r.Header, root, root.Frequencies)),
                    r => r.Header).ToArray();
                bool gotFrequencies = ended && root.Frequencies == frequencies.Length;
                var channels = frequencies.Where(r => r.Type > 0 && r.Hertz is > 0 and <= int.MaxValue)
                    .Select(r => new CivilAirportFrequency(r.Type, r.Hertz, r.Name)).ToArray();
                if (root.Name != null) work.Entry.NameAt = ms;
                int? runwayCount = root.Runways ?? prior.RunwayCount;
                bool countChanged = root.Runways.HasValue && prior.RunwayCount.HasValue && root.Runways != prior.RunwayCount;
                if (root.Runways.HasValue) work.Entry.RunwayCountAt = ms;
                if (gotFrequencies)
                {
                    work.Entry.FrequenciesCompleteAt = ms;
                    work.Entry.FrequencySeen.Clear();
                }
                if (gotRunways)
                    work.Entry.RunwaysCompleteAt = ms;
                uint? tower = gotFrequencies ? frequencies.Where(r => r.Type == 6 &&
                    r.Hertz is >= 118000000 and <= 136995000).Select(r => (uint?)r.Hertz).Min() : prior.TowerHz;
                var previousRunways = work.Entry.Runways;
                var runways = gotRunways ? new Dictionary<uint, CachedRunway>() : previousRunways;
                foreach (var row in rows)
                {
                    uint index = row.Header.Index;
                    if (runways.Count == ChildLimit && !runways.ContainsKey(index)) continue;
                    var old = previousRunways.GetValueOrDefault(index)?.Runway;
                    var runway = KeepKnown(row.Runway, old != null && SameRunway(old, row.Runway) ? old : null);
                    if (!repeatedParents.Contains(row.Header.Unique)) runway = Attach(runway, row, work);
                    runways[index] = new(runway, ms);
                }
                work.Entry.Runways = runways;
                bool keepComplete = !countChanged && prior.RunwayState == CivilAirportRunwayState.Complete &&
                    runwayCount == runways.Count;
                if (!gotRunways && !keepComplete) work.Entry.RunwaysCompleteAt = null;
                var runwayState = gotRunways || keepComplete ? CivilAirportRunwayState.Complete :
                    runways.Count != 0 ? CivilAirportRunwayState.Partial : CivilAirportRunwayState.Unavailable;
                var towerState = gotFrequencies ? tower.HasValue ? CivilAirportTowerState.Available :
                    frequencies.Any(r => r.Type == 6) ? CivilAirportTowerState.Unavailable : CivilAirportTowerState.NoTower :
                    prior.TowerState == CivilAirportTowerState.Unknown ? CivilAirportTowerState.Unavailable : prior.TowerState;
                complete = gotRunways && gotFrequencies;
                var knownChannels = (gotFrequencies ? channels : channels.Concat(prior.Frequencies))
                    .DistinctBy(r => (r.Type, r.Hertz)).Take(ChildLimit)
                    .OrderBy(r => r.Type).ThenBy(r => r.Hertz).ToImmutableArray();
                foreach (var channel in channels) work.Entry.FrequencySeen[(channel.Type, channel.Hertz)] = ms;
                if (work.Entry.FrequencySeen.Count > knownChannels.Length)
                {
                    var knownKeys = knownChannels.Select(c => (c.Type, c.Hertz)).ToHashSet();
                    foreach (var key in work.Entry.FrequencySeen.Keys.Where(k => !knownKeys.Contains(k)).ToArray())
                        work.Entry.FrequencySeen.Remove(key);
                }
                work.Entry.Airport = SetRunways(prior with
                {
                    Name = root.Name ?? prior.Name,
                    RunwayCount = runwayCount,
                    Frequencies = knownChannels,
                    TowerHz = tower, TowerState = towerState, RunwayState = runwayState,
                    DetailAvailable = runwayState == CivilAirportRunwayState.Complete &&
                        towerState is CivilAirportTowerState.Available or CivilAirportTowerState.NoTower
                }, runways);
            }
            else
            {
                int matched = 0;
                foreach (var row in rows)
                {
                    if (repeatedParents.Contains(row.Header.Unique) ||
                        !work.Entry.Runways.TryGetValue(row.Header.Index, out var cached) ||
                        !SameRunway(cached.Runway, row.Runway)) continue;
                    work.Entry.Runways[row.Header.Index] = cached with { Runway = Attach(cached.Runway, row, work) };
                    matched++;
                }
                work.Entry.Airport = SetRunways(prior, work.Entry.Runways);
                complete = gotRunways && matched == rows.Length;
            }
        }
        else if (work.Part == Part.Main) work.Entry.Airport = MarkUnavailable(prior);

        if (complete) slot.Failures = 0;
        else slot.Failures = Math.Min(slot.Failures + 1, 4);
        slot.Next = ms + (complete ? DetailRefresh : 5000L << (slot.Failures - 1));
        return true;
    }

    private static CivilAirport SetRunways(CivilAirport airport, Dictionary<uint, CachedRunway> runways)
    {
        var ordered = runways.OrderBy(r => r.Key).Select(r => r.Value.Runway).ToImmutableArray();
        return airport with { Runways = ordered, Runway = ordered.MaxBy(r => r.LengthMeters) };
    }

    // The same index in a different request is only a candidate, not an identity:
    // reject a changed list/order even if two rows happen to have the same designators.
    private static bool SameRunway(CivilRunway a, CivilRunway b) =>
        a.PrimaryIdent == b.PrimaryIdent && a.SecondaryIdent == b.SecondaryIdent &&
        Math.Abs(a.Latitude - b.Latitude) <= .00001 &&
        Math.Abs(Math.IEEERemainder(a.Longitude - b.Longitude, 360)) <= .00001 &&
        Math.Abs(Math.IEEERemainder(a.HeadingDegreesTrue - b.HeadingDegreesTrue, 360)) <= .01 &&
        Math.Abs(a.LengthMeters - b.LengthMeters) <= .1 && Math.Abs(a.WidthMeters - b.WidthMeters) <= .1;

    private static CivilRunway KeepKnown(CivilRunway runway, CivilRunway? prior) => prior == null ? runway : runway with
    {
        SlopeDegrees = runway.SlopeDegrees ?? prior.SlopeDegrees,
        EdgeLights = runway.EdgeLights ?? prior.EdgeLights,
        CenterLights = runway.CenterLights ?? prior.CenterLights,
        PrimaryThresholdMeters = prior.PrimaryThresholdMeters,
        SecondaryThresholdMeters = prior.SecondaryThresholdMeters,
        PrimaryApproachLights = prior.PrimaryApproachLights,
        SecondaryApproachLights = prior.SecondaryApproachLights,
        PrimaryLeftVasi = prior.PrimaryLeftVasi, PrimaryRightVasi = prior.PrimaryRightVasi,
        SecondaryLeftVasi = prior.SecondaryLeftVasi, SecondaryRightVasi = prior.SecondaryRightVasi
    };

    private static CivilRunway Attach(CivilRunway runway, RunwayRow row, Detail work)
    {
        // If a generic kind has conflicting records for the same parent, do not guess.
        ChildRow? Get(uint type)
        {
            var children = work.Children.Where(c => c.Parent == row.Header.Unique && c.Type == type).Take(2).ToArray();
            return children.Length == 1 ? children[0] : null;
        }
        var vasi = Get(VasiType)?.Vasi;
        var threshold = Get(PavementType)?.Threshold;
        if (threshold > runway.LengthMeters) threshold = null;
        return work.Part switch
        {
            Part.Main => runway with
            {
                PrimaryThresholdMeters = threshold ?? runway.PrimaryThresholdMeters,
                PrimaryApproachLights = Get(ApproachLightsType)?.Approach ?? runway.PrimaryApproachLights,
                PrimaryLeftVasi = vasi ?? runway.PrimaryLeftVasi
            },
            Part.Secondary => runway with
            {
                SecondaryThresholdMeters = threshold ?? runway.SecondaryThresholdMeters,
                SecondaryApproachLights = Get(ApproachLightsType)?.Approach ?? runway.SecondaryApproachLights,
                SecondaryLeftVasi = vasi ?? runway.SecondaryLeftVasi
            },
            Part.PrimaryRight => runway with { PrimaryRightVasi = vasi ?? runway.PrimaryRightVasi },
            _ => runway with { SecondaryRightVasi = vasi ?? runway.SecondaryRightVasi }
        };
    }

    private static bool IsChild(Header header, Root root, int? count) => header.Listed &&
        header.Parent == root.Unique && (count == null || header.Count == count) && header.Index < header.Count;

    private static IEnumerable<T> ByIndex<T>(IEnumerable<T> rows, Func<T, Header> header) =>
        rows.GroupBy(row => header(row).Index).Where(g => g.Count() == 1).Select(g => g.Single());

    private static void ReadDetail(ReadOnlySpan<byte> packet, Detail work)
    {
        uint type = U(packet, 24);
        var header = new Header(U(packet, 16), U(packet, 20), U(packet, 28) != 0, U(packet, 32), U(packet, 36));
        var data = packet[FacilityHeader..];
        switch (type)
        {
            case AirportType:
                ReadRoot(data, header, work);
                break;
            case RunwayType when work.Runways.Count < ChildLimit && ValidList(header):
                if (ReadRunway(data, header, work.Part) is { } row) work.Runways.Add(row);
                break;
            case FrequencyType when work.Part == Part.Main && work.Frequencies.Count < ChildLimit &&
                ValidList(header) && data.Length >= 8:
                if (I(data, 0) is >= 0 and <= 15)
                {
                    string? name = data.Length >= 72 ? Text(data.Slice(8, 64)) : null;
                    work.Frequencies.Add(new(header, I(data, 0), U(data, 4), name is "" ? null : name));
                }
                break;
            case PavementType or ApproachLightsType or VasiType when work.Children.Count < ChildLimit * 3 &&
                (!header.Listed || header.Index == 0 && header.Count == 1):
                if (ReadChild(data, header.Parent, type, work.Part) is { } child) work.Children.Add(child);
                break;
        }
    }

    private static void ReadRoot(ReadOnlySpan<byte> data, Header header, Detail work)
    {
        if (header.Listed || header.Parent != 0 || data.Length < 32) return;
        var airport = work.Entry.Airport;
        string? ident = Code(data.Slice(16, 8), 8), region = Code(data.Slice(24, 8), 2);
        double lat = D(data, 0), lon = D(data, 8);
        if (ident != airport.Ident || region == null || region != "" && airport.Region != "" && region != airport.Region ||
            !Valid(lat, lon) || !Near(lat, lon, airport.Latitude, airport.Longitude))
        {
            work.Ambiguous = true;
            return;
        }
        string? name = work.Part == Part.Main && data.Length >= 100 ? Text(data.Slice(36, 64)) : null;
        var root = new Root(header.Unique, Count(data, 32), name is "" ? null : name,
            work.Part == Part.Main ? Count(data, 100) : null);
        if (work.Root != null && work.Root != root) work.Ambiguous = true;
        else work.Root = root;
    }

    private static RunwayRow? ReadRunway(ReadOnlySpan<byte> data, Header header, Part part)
    {
        bool main = part == Part.Main;
        if (data.Length < (main ? 56 : 44)) return null;
        int names = main ? 40 : 0, position = main ? 0 : 16;
        string? primary = RunwayIdent(U(data, names), U(data, names + 4));
        string? secondary = RunwayIdent(U(data, names + 8), U(data, names + 12));
        double lat = D(data, position), lon = D(data, position + 8);
        if (!Valid(lat, lon)) return null;
        string ident = primary == null ? secondary ?? "" : secondary == null ? primary : primary + "/" + secondary;
        double altitude = main ? D(data, 16) : double.NaN;
        int geometry = main ? 24 : 32;
        double heading = F(data, geometry), length = F(data, geometry + 4), width = F(data, geometry + 8);
        if (main && !double.IsFinite(altitude) || heading is not (>= 0 and <= 360) ||
            !Positive(length) || !Positive(width)) return null;
        var runway = new CivilRunway(ident, heading, length)
        {
            PrimaryIdent = primary ?? "", SecondaryIdent = secondary ?? "",
            Latitude = lat, Longitude = lon, ElevationMeters = altitude, WidthMeters = width, Surface = main ? I(data, 36) : -1,
            SlopeDegrees = main && data.Length >= 60 && float.IsFinite(F(data, 56)) ? F(data, 56) : null,
            EdgeLights = main && data.Length >= 61 && data[60] <= 3 ? data[60] : null,
            CenterLights = main && data.Length >= 62 && data[61] <= 3 ? data[61] : null
        };
        return new(header, runway);
    }

    private static ChildRow? ReadChild(ReadOnlySpan<byte> data, uint parent, uint type, Part part)
    {
        if (part is Part.Main or Part.Secondary)
        {
            if (type == PavementType && data.Length >= 8 && I(data, 4) is 0 or 1)
            {
                double length = F(data, 0);
                if (I(data, 4) == 0) return new(parent, type, Threshold: 0);
                if (double.IsFinite(length) && length >= 0) return new(parent, type, Threshold: length);
            }
            if (type == ApproachLightsType && data.Length >= 40 && I(data, 0) >= 0 && I(data, 4) >= 0 &&
                I(data, 8) is 0 or 1 && I(data, 12) is 0 or 1 && I(data, 16) is 0 or 1 &&
                I(data, 20) is 0 or 1 && I(data, 24) is 0 or 1 && float.IsFinite(F(data, 28)) &&
                float.IsFinite(F(data, 32)) && float.IsFinite(F(data, 36)))
                return new(parent, type, Approach: new(I(data, 0), I(data, 4), U(data, 8) != 0,
                    U(data, 12) != 0, U(data, 16) != 0, U(data, 20) != 0, U(data, 24) != 0,
                    F(data, 28), F(data, 32), F(data, 36)));
        }
        if (type == VasiType && data.Length >= 20 && I(data, 0) >= 0 && float.IsFinite(F(data, 4)) &&
            float.IsFinite(F(data, 8)) && float.IsFinite(F(data, 12)) && float.IsFinite(F(data, 16)))
            return new(parent, type, Vasi: new(I(data, 0), F(data, 4), F(data, 8), F(data, 12), F(data, 16)));
        return null;
    }

    private static string? RunwayIdent(uint number, uint des)
    {
        string? stem = number switch
        {
            >= 1 and <= 36 => number.ToString("00", CultureInfo.InvariantCulture),
            37 => "N", 38 => "NE", 39 => "E", 40 => "SE", 41 => "S", 42 => "SW", 43 => "W", 44 => "NW",
            _ => null
        };
        return stem == null || des > 6 ? null : stem + (des switch
            { 1 => "L", 2 => "R", 3 => "C", 4 => "W", 5 => "A", 6 => "B", _ => "" });
    }

    // Cap stored records independently of the size announced by the SDK.
    private static bool ValidList(Header h) => h.Listed && h.Count is > 0 and <= int.MaxValue && h.Index < h.Count;
    private static int? Count(ReadOnlySpan<byte> data, int offset) =>
        data.Length >= offset + 4 && I(data, offset) >= 0 ? I(data, offset) : null;
    private static bool Near(double a, double o, double lat, double lon) =>
        Math.Abs(a - lat) <= .001 && Math.Abs(Math.IEEERemainder(o - lon, 360)) <= .001;
    private static bool Valid(double lat, double lon) => Math.Abs(lat) <= 90 && Math.Abs(lon) <= 180;
    private static bool Positive(double value) => double.IsFinite(value) && value > 0;
    private static double Distance(CivilAirport airport, CivilAirportDemand demand)
    {
        double lat = (airport.Latitude - demand.Latitude) * Math.PI / 360;
        double lon = Math.IEEERemainder(airport.Longitude - demand.Longitude, 360) * Math.PI / 360;
        return Math.Pow(Math.Sin(lat), 2) + Math.Cos(airport.Latitude * Math.PI / 180) *
            Math.Cos(demand.Latitude * Math.PI / 180) * Math.Pow(Math.Sin(lon), 2);
    }
    private static string? Code(ReadOnlySpan<byte> bytes, int max)
    {
        int end = bytes.IndexOf((byte)0);
        string text = Encoding.ASCII.GetString(end < 0 ? bytes : bytes[..end]).Trim(' ');
        return text.Length <= max && text.All(char.IsAsciiLetterOrDigit) ? text.ToUpperInvariant() : null;
    }
    private static string Text(ReadOnlySpan<byte> bytes)
    {
        int end = bytes.IndexOf((byte)0);
        string s = Encoding.UTF8.GetString(end < 0 ? bytes : bytes[..end]);
        return new string(s.Where(c => !char.IsControl(c)).ToArray()).Trim();
    }
    private long Ms(Reception now) => (long)clock.GetElapsedTime(0, now.Tick).TotalMilliseconds;
    private static uint U(ReadOnlySpan<byte> data, int offset) => BinaryPrimitives.ReadUInt32LittleEndian(data[offset..]);
    private static int I(ReadOnlySpan<byte> data, int offset) => BinaryPrimitives.ReadInt32LittleEndian(data[offset..]);
    private static double D(ReadOnlySpan<byte> data, int offset) => BinaryPrimitives.ReadDoubleLittleEndian(data[offset..]);
    private static float F(ReadOnlySpan<byte> data, int offset) => BinaryPrimitives.ReadSingleLittleEndian(data[offset..]);
}
