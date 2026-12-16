using MFDConnect.SimConnect.Acquisition;
using System.Collections.Concurrent;
using System.Diagnostics;
using MFDConnect.Shared.Contracts;
using MFDConnect.Shared.Models.SimConnectCatalog;
using SimConnect.NET;

namespace MFDConnect.SimConnect;

/// <summary>
/// Catalogue-driven multi-cadence SimConnect collector (009.5).
/// Collects due catalogue SimVars only — Aircraft API pose/speed remains on the HUD path.
/// Optional failures are isolated; <see cref="OperationCanceledException"/> always propagates.
/// </summary>
internal sealed class SimConnectMultiRateCollector
{
    private const int HelicopterEngineType = 3;

    /// <summary>
    /// Max catalogue definitions processed per sample cycle (010.2A).
    /// Prevents first-cycle storms (~190 Adds+Requests) that trigger UNRECOGNIZED_ID. Because
    /// SimConnect reads are serialized (one round-trip per definition), this cap also bounds the
    /// wall-clock cost of a cycle — enlarging it collapses the effective collection/display cadence
    /// (016.3D field regression: cap 40 → ~0 FPS). Starvation of slow cadences is instead solved by
    /// a reservation inside <see cref="SelectDueBatch"/>, which keeps reads-per-cycle constant.
    /// </summary>
    public const int MaxDefinitionsPerCycle = 20;

    private static readonly TimeSpan FaultCooldown = TimeSpan.FromSeconds(5);

    private readonly ISimVarCatalog _catalog;
    private readonly ISimVarAvailabilityTracker? _tracker;
    private readonly SimVarIndexLimits _limits;
    private readonly TimeProvider _time;
    private readonly ConcurrentDictionary<string, DateTimeOffset> _lastCollectedUtcById =
        new(StringComparer.OrdinalIgnoreCase);
    private readonly ConcurrentDictionary<string, DateTimeOffset> _faultCooldownUtcById =
        new(StringComparer.OrdinalIgnoreCase);
    private readonly SimConnectCatalogValueBag _valueBag = new();
    private readonly object _gate = new();

    private CancellationTokenSource _aircraftCts = new();
    private bool _onConnectPending;
    private bool _onAircraftChangedPending = true;
    private string? _fingerprintTitle;
    private string? _fingerprintAtcId;
    private SimConnectCollectionMetrics _metrics = SimConnectCollectionMetrics.Empty;
    private AircraftCapabilitySnapshot _lastCapabilities;
    private SimConnectPacketCorrelationRegistry? _correlation;
    private int _connectionGeneration;
    private string? _lastTransportDiagnostic;
    private uint? _lastExceptionSendId;
    private int? _lastExceptionIndex;
    private string? _lastCorrelatedOperation;
    private string? _lastExceptionIndexMeaning;
    private readonly Dictionary<SimVarFunctionalGroup, SimConnectGroupRuntimeState> _groupStates = new();

    /// <summary>Creates a multi-cadence catalogue collector.</summary>
    public SimConnectMultiRateCollector(
        ISimVarCatalog catalog,
        ISimVarAvailabilityTracker? tracker,
        SimVarIndexLimits limits,
        TimeProvider time)
    {
        ArgumentNullException.ThrowIfNull(catalog);
        ArgumentNullException.ThrowIfNull(limits);
        ArgumentNullException.ThrowIfNull(time);

        limits.Validate();
        _catalog = catalog;
        _tracker = tracker;
        _limits = limits;
        _time = time;
        _lastCapabilities = AircraftCapabilitySnapshot.Empty(time.GetUtcNow());
    }

    /// <summary>Latest bounded collection metrics for diagnostics.</summary>
    public SimConnectCollectionMetrics Metrics
    {
        get
        {
            lock (_gate)
            {
                return _metrics;
            }
        }
    }

    /// <summary>Thread-safe bag of the latest catalogue observations.</summary>
    public SimConnectCatalogValueBag ValueBag => _valueBag;

    /// <summary>Last capability snapshot rebuilt after a collection cycle.</summary>
    public AircraftCapabilitySnapshot LastCapabilities
    {
        get
        {
            lock (_gate)
            {
                return _lastCapabilities;
            }
        }
    }

    /// <summary>NUMBER OF ENGINES from the value bag, when available.</summary>
    public int? EngineCount => TryGetInt32(SimVarIds.NumberOfEngines, out var value) ? value : null;

    /// <summary>ENGINE TYPE from the value bag, when available.</summary>
    public int? EngineType => TryGetInt32(SimVarIds.EngineType, out var value) ? value : null;

    /// <summary>TITLE from the value bag, when available.</summary>
    public string? AircraftTitle => TryGetString(SimVarIds.AircraftTitle, out var value) ? value : null;

    /// <summary>ATC ID from the value bag, when available.</summary>
    public string? AtcId => TryGetString(SimVarIds.AtcId, out var value) ? value : null;

    /// <summary>CATEGORY from the value bag, when available.</summary>
    public string? Category => TryGetString(SimVarIds.AircraftCategory, out var value) ? value : null;

    /// <summary>PAYLOAD STATION COUNT from the value bag, when available.</summary>
    public int? PayloadStationCount =>
        TryGetInt32(SimVarIds.PayloadStationCount, out var value) ? value : null;

    /// <summary>Marks OnConnect catalogue entries due on the next cycle.</summary>
    public void NotifyConnected()
    {
        lock (_gate)
        {
            _onConnectPending = true;
            _onAircraftChangedPending = true;
            _faultCooldownUtcById.Clear();
            _lastTransportDiagnostic = null;
            _lastExceptionSendId = null;
            _lastExceptionIndex = null;
            _lastCorrelatedOperation = null;
            _lastExceptionIndexMeaning = null;
            SeedGroupStates_NoLock(SimConnectGroupLifecycleState.Planned);
            var groupStates = _groupStates.Values
                .OrderBy(g => g.Group.ToString(), StringComparer.OrdinalIgnoreCase)
                .ToArray();
            _metrics = _metrics with
            {
                ActiveGroupCount = 0,
                GroupStates = groupStates,
                ConnectionGeneration = _connectionGeneration,
            };
        }
    }

    /// <summary>Binds packet correlation + connection generation for diagnostics (010.2A).</summary>
    public void BindSession(SimConnectPacketCorrelationRegistry correlation, int connectionGeneration)
    {
        ArgumentNullException.ThrowIfNull(correlation);
        lock (_gate)
        {
            _correlation = correlation;
            _connectionGeneration = connectionGeneration;
        }
    }

    /// <summary>Records a transport-level SimConnect exception with optional packet correlation.</summary>
    public void RecordTransportException(
        string errorName,
        uint? sendId,
        int? index,
        string? rawContext)
    {
        string? correlated = null;
        string? catalogIdForCooldown = null;
        string? groupName = null;
        string? operation = null;
        if (sendId is { } resolvedSendId && _correlation?.TryFind(resolvedSendId, out var entry) == true)
        {
            correlated = FormatCorrelation(entry);
            catalogIdForCooldown = entry.CatalogId;
            groupName = entry.Group;
            operation = entry.Operation;
        }
        var indexMeaning = SimConnectExceptionIndexInterpreter.Describe(index, operation);
        var diagnostic =
            $"SimConnectError={errorName} · SendId={sendId?.ToString() ?? "—"} · Index={index?.ToString() ?? "—"} · {indexMeaning}"
            + (string.IsNullOrWhiteSpace(correlated) ? string.Empty : $" · corr=[{correlated}]")
            + (string.IsNullOrWhiteSpace(rawContext) ? string.Empty : $" · ctx={rawContext}");

        lock (_gate)
        {
            _lastTransportDiagnostic = diagnostic;
            _lastExceptionSendId = sendId;
            _lastExceptionIndex = index;
            _lastCorrelatedOperation = correlated;
            _lastExceptionIndexMeaning = indexMeaning;
            _metrics = _metrics with
            {
                LastTransportDiagnostic = diagnostic,
                LastExceptionSendId = sendId,
                LastExceptionIndex = index,
                LastCorrelatedOperation = correlated,
                LastExceptionIndexMeaning = indexMeaning,
                LastNamedError = diagnostic,
                ConnectionGeneration = _connectionGeneration,
            };

            if (!string.IsNullOrWhiteSpace(groupName)
                && Enum.TryParse<SimVarFunctionalGroup>(groupName, ignoreCase: true, out var group))
            {
                TouchGroup_NoLock(
                    group,
                    SimConnectGroupLifecycleState.CoolingDown,
                    error: diagnostic,
                    bumpRequest: false,
                    bumpResponse: false);
            }
        }

        if (!string.IsNullOrWhiteSpace(catalogIdForCooldown))
        {
            // Transport UnrecognizedId for a correlated catalogue entry → permanent isolation (010.2D).
            var permanent = string.Equals(errorName, "UnrecognizedId", StringComparison.OrdinalIgnoreCase)
                || string.Equals(errorName, "UNRECOGNIZED_ID", StringComparison.OrdinalIgnoreCase)
                || IsUnrecognizedIdFault(diagnostic);
            _faultCooldownUtcById[catalogIdForCooldown!] = permanent
                ? DateTimeOffset.MaxValue
                : _time.GetUtcNow() + FaultCooldown;
            if (permanent)
            {
                var simVarName = catalogIdForCooldown!;
                if (sendId is { } sid && _correlation?.TryFind(sid, out var found) == true
                    && !string.IsNullOrWhiteSpace(found.SimVarName))
                {
                    simVarName = found.SimVarName!;
                }
                else if (_correlation?.TryGetInFlight(out var pending) == true
                    && !string.IsNullOrWhiteSpace(pending.SimVarName))
                {
                    simVarName = pending.SimVarName!;
                }

                _tracker?.ObserveUnsupported(catalogIdForCooldown!, simVarName, _time.GetUtcNow());
            }
        }
    }

    private static string FormatCorrelation(SimConnectPacketCorrelationEntry entry) =>
        $"{entry.Operation} · simvar={entry.SimVarName ?? "—"} · catalog={entry.CatalogId ?? "—"} · group={entry.Group ?? "—"} · cadence={entry.Cadence ?? "—"} · gen={entry.ConnectionGeneration} · seq={entry.CallSequence} · def={entry.DefinitionId?.ToString() ?? "—"} · req={entry.RequestId?.ToString() ?? "—"}";


    /// <summary>
    /// Clears collection schedules, cancels aircraft-scoped work, and resets the tracker when present.
    /// </summary>
    public void NotifyStopped() => Reset();

    /// <summary>
    /// Clears schedules and cached values, cancels aircraft-scoped work, and resets the tracker when present.
    /// </summary>
    public void Reset()
    {
        var utcNow = _time.GetUtcNow();
        _lastCollectedUtcById.Clear();
        _valueBag.Clear();
        _faultCooldownUtcById.Clear();

        CancellationTokenSource previous;
        lock (_gate)
        {
            _onConnectPending = false;
            _onAircraftChangedPending = true;
            _fingerprintTitle = null;
            _fingerprintAtcId = null;
            _metrics = SimConnectCollectionMetrics.Empty;
            _reported.Clear();
            _lastCapabilities = AircraftCapabilitySnapshot.Empty(utcNow);
            _lastTransportDiagnostic = null;
            _lastExceptionSendId = null;
            _lastExceptionIndex = null;
            _lastCorrelatedOperation = null;
            _lastExceptionIndexMeaning = null;
            SeedGroupStates_NoLock(SimConnectGroupLifecycleState.Stopped);
            previous = _aircraftCts;
            _aircraftCts = new CancellationTokenSource();
        }

        CancelAndDispose(previous);
        _tracker?.Reset(utcNow);
    }

    /// <summary>
    /// Collects catalogue SimVars that are due at the current time.
    /// Does not call the Aircraft API — HUD pose/speed remain on the existing sample path.
    /// </summary>
    /// <param name="excludeIds">Optional business ids already filled by the HUD grouped reader (016.3F).</param>
    /// <param name="maxPerCycle">Optional override of <see cref="MaxDefinitionsPerCycle"/> for residual budgets.</param>
    /// <param name="includeGroups">When set, only definitions in these functional groups are collected.</param>
    public async Task CollectCatalogAsync(
        SimConnectClient client,
        CancellationToken cancellationToken,
        IReadOnlySet<string>? excludeIds = null,
        int? maxPerCycle = null,
        IReadOnlySet<SimVarFunctionalGroup>? includeGroups = null)
    {
        ArgumentNullException.ThrowIfNull(client);
        cancellationToken.ThrowIfCancellationRequested();

        var utcNow = _time.GetUtcNow();
        var stopwatch = Stopwatch.StartNew();
        var budget = maxPerCycle ?? MaxDefinitionsPerCycle;
        if (budget < 1)
        {
            throw new ArgumentOutOfRangeException(nameof(maxPerCycle));
        }

        bool onConnectPending;
        bool onAircraftChangedPending;
        CancellationToken aircraftToken;
        lock (_gate)
        {
            onConnectPending = _onConnectPending;
            onAircraftChangedPending = _onAircraftChangedPending;
            aircraftToken = _aircraftCts.Token;
        }

        using var linked = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, aircraftToken);
        var ct = linked.Token;

        var dueAll = BuildDueList(utcNow, onConnectPending, onAircraftChangedPending);
        if (excludeIds is { Count: > 0 })
        {
            dueAll = dueAll
                .Where(d => !excludeIds.Contains(d.Id))
                .ToList();
        }

        if (includeGroups is { Count: > 0 })
        {
            dueAll = dueAll
                .Where(d => includeGroups.Contains(d.Group))
                .ToList();
        }

        var (due, deferred) = SelectDueBatch(dueAll, budget);
        var plannedRealtime = 0;
        var plannedFast = 0;
        var plannedNormal = 0;
        var plannedSlow = 0;
        var plannedOnConnect = 0;
        var plannedOnAircraftChanged = 0;
        foreach (var definition in due)
        {
            switch (definition.Cadence)
            {
                case SimVarCollectionCadence.Realtime:
                    plannedRealtime++;
                    break;
                case SimVarCollectionCadence.Fast:
                    plannedFast++;
                    break;
                case SimVarCollectionCadence.Normal:
                    plannedNormal++;
                    break;
                case SimVarCollectionCadence.Slow:
                    plannedSlow++;
                    break;
                case SimVarCollectionCadence.OnConnect:
                    plannedOnConnect++;
                    break;
                case SimVarCollectionCadence.OnAircraftChanged:
                    plannedOnAircraftChanged++;
                    break;
            }
        }

        var succeeded = 0;
        var timedOut = 0;
        var faulted = 0;
        string? lastError = null;
        SimConnectPacketCorrelationRegistry? correlation;
        int connectionGeneration;
        string? transportDiagnostic;
        uint? exceptionSendId;
        int? exceptionIndex;
        string? correlatedOperation;
        string? exceptionIndexMeaning;
        lock (_gate)
        {
            correlation = _correlation;
            connectionGeneration = _connectionGeneration;
            transportDiagnostic = _lastTransportDiagnostic;
            exceptionSendId = _lastExceptionSendId;
            exceptionIndex = _lastExceptionIndex;
            correlatedOperation = _lastCorrelatedOperation;
            exceptionIndexMeaning = _lastExceptionIndexMeaning;
        }

        var engineCount = EngineCount;
        var engineType = EngineType;
        var category = Category;
        var payloadStationCount = PayloadStationCount;

        foreach (var definition in due)
        {
            ct.ThrowIfCancellationRequested();

            if (_faultCooldownUtcById.TryGetValue(definition.Id, out var cooldownUntil)
                && cooldownUntil > utcNow)
            {
                faulted++;
                lastError ??= $"cooldown:{definition.Id}";
                TouchGroup(definition.Group, SimConnectGroupLifecycleState.CoolingDown, error: lastError);
                continue;
            }

            // Permanent UnrecognizedId isolation — do not re-request until Reset/NotifyConnected (010.2D).
            if (IsTrackedUnsupported(definition.Id))
            {
                faulted++;
                lastError ??= $"unsupported:{definition.Id}";
                TouchGroup(definition.Group, SimConnectGroupLifecycleState.Unsupported, error: lastError);
                continue;
            }

            if (!PassesCapabilityGate(definition.Group, engineType, category))
            {
                _lastCollectedUtcById[definition.Id] = utcNow;
                TouchGroup(definition.Group, SimConnectGroupLifecycleState.Unsupported);
                continue;
            }

            var channels = ExpandChannels(definition, engineCount, payloadStationCount);
            if (channels is null)
            {
                _lastCollectedUtcById[definition.Id] = utcNow;
                continue;
            }

            // Atomic unit: one catalogue definition is fully requested (all channels) in this cycle.
            // Batching never splits a definition mid-definition — SelectDueBatch is definition-scoped.
            TouchGroup(definition.Group, SimConnectGroupLifecycleState.Defining, bumpRequest: true);
            TouchGroup(definition.Group, SimConnectGroupLifecycleState.Requesting, bumpRequest: false);

            foreach (var channel in channels)
            {
                ct.ThrowIfCancellationRequested();
                var outcome = await CollectOneAsync(
                        client, definition, channel, utcNow, ct, correlation)
                    .ConfigureAwait(false);
                switch (outcome)
                {
                    case CollectOutcome.Succeeded:
                        succeeded++;
                        TouchGroup(
                            definition.Group,
                            SimConnectGroupLifecycleState.Active,
                            bumpResponse: true);
                        break;
                    case CollectOutcome.TimedOut:
                        timedOut++;
                        TouchGroup(
                            definition.Group,
                            SimConnectGroupLifecycleState.Faulted,
                            error: "timeout");
                        break;
                    case CollectOutcome.Faulted:
                        faulted++;
                        break;
                }

                if (outcome is CollectOutcome.TimedOut or CollectOutcome.Faulted)
                {
                    if (_valueBag.TryGet(definition.Id, out var cached, channel)
                        && !string.IsNullOrWhiteSpace(cached.Fault))
                    {
                        lastError = cached.Fault;
                        if (IsUnrecognizedIdFault(cached.Fault))
                        {
                            // Isolate permanently for this connection — wrong/absent SimVar must not
                            // keep storming the collector (010.2D). Entry stays in catalogue.
                            _faultCooldownUtcById[definition.Id] = DateTimeOffset.MaxValue;
                            _tracker?.ObserveUnsupported(
                                definition.Id,
                                cached.SimVarName,
                                utcNow,
                                channel);
                            TouchGroup(
                                definition.Group,
                                SimConnectGroupLifecycleState.Unsupported,
                                error: cached.Fault);
                        }
                        else
                        {
                            TouchGroup(
                                definition.Group,
                                SimConnectGroupLifecycleState.Faulted,
                                error: cached.Fault);
                        }
                    }
                }
            }

            _lastCollectedUtcById[definition.Id] = utcNow;
        }

        RefreshPendingCadenceFlags();
        RefreshStaleAvailability(utcNow);

        var title = AircraftTitle;
        var atcId = AtcId;
        engineCount = EngineCount;
        engineType = EngineType;
        payloadStationCount = PayloadStationCount;

        var availability = _tracker?.Snapshot
            ?? (IReadOnlyDictionary<string, SimVarAvailabilityState>)
                new Dictionary<string, SimVarAvailabilityState>(StringComparer.OrdinalIgnoreCase);

        var capabilities = BuildCapabilities(
            _catalog,
            availability,
            title,
            atcId,
            engineCount,
            engineType,
            utcNow,
            fuelTankCount: null,
            electricalCircuitCount: null,
            payloadStationCount: payloadStationCount);

        _tracker?.UpdateCapabilities(capabilities);

        DetectAircraftChange(title, atcId);

        stopwatch.Stop();
        IReadOnlyList<SimConnectGroupRuntimeState> groupStates;
        int activeGroups;
        lock (_gate)
        {
            RefreshGroupAvailableCounts_NoLock();
            groupStates = _groupStates.Values
                .OrderBy(g => g.Group.ToString(), StringComparer.OrdinalIgnoreCase)
                .ToArray();
            // ActiveGroups counts only groups that have received at least one successful sample.
            activeGroups = groupStates.Count(g => g.State == SimConnectGroupLifecycleState.Active);
        }

        var metrics = new SimConnectCollectionMetrics(
            PlannedByRealtime: plannedRealtime,
            PlannedByFast: plannedFast,
            PlannedByNormal: plannedNormal,
            PlannedBySlow: plannedSlow,
            PlannedOnConnect: plannedOnConnect,
            PlannedOnAircraftChanged: plannedOnAircraftChanged,
            SucceededThisCycle: succeeded,
            TimedOutThisCycle: timedOut,
            FaultedThisCycle: faulted,
            SkippedLateCycles: 0,
            LastCycleDuration: stopwatch.Elapsed,
            LastCycleUtc: utcNow,
            LastNamedError: lastError ?? transportDiagnostic,
            CatalogDefinitionCount: _catalog.All.Count,
            ActiveGroupCount: activeGroups,
            AircraftTitle: title,
            AtcId: atcId,
            EngineCount: engineCount,
            FuelTankCount: capabilities.FuelTankCount,
            PayloadStationCount: payloadStationCount,
            ConnectionGeneration: connectionGeneration,
            CollectedThisCycle: due.Count,
            DeferredThisCycle: deferred,
            LastTransportDiagnostic: transportDiagnostic,
            LastExceptionSendId: exceptionSendId,
            LastExceptionIndex: exceptionIndex,
            LastCorrelatedOperation: correlatedOperation,
            LastExceptionIndexMeaning: exceptionIndexMeaning,
            GroupStates: groupStates);

        lock (_gate)
        {
            _lastCapabilities = capabilities;
            _metrics = metrics;
        }
    }

    /// <summary>
    /// Orders due definitions (OnConnect → OnAircraftChanged → Realtime → …) and caps batch size.
    /// </summary>
    internal static (List<SimVarDefinition> Batch, int Deferred) SelectDueBatch(
        IReadOnlyList<SimVarDefinition> due,
        int maxPerCycle)
    {
        ArgumentNullException.ThrowIfNull(due);
        if (maxPerCycle < 1)
        {
            throw new ArgumentOutOfRangeException(nameof(maxPerCycle));
        }

        var ordered = due
            .OrderBy(d => CadencePriority(d.Cadence))
            .ThenBy(d => d.Id, StringComparer.OrdinalIgnoreCase)
            .ToList();

        if (ordered.Count <= maxPerCycle)
        {
            return (ordered, 0);
        }

        // Anti-starvation reservation (016.3D): the sustained Realtime + Fast demand (9 + 26 = 35
        // definitions) exceeds the per-cycle budget, so strict cadence priority alone would
        // permanently starve the Normal (AMBIENT WIND) and Slow (AMBIENT TEMPERATURE, ZULU/LOCAL
        // TIME, SEA LEVEL PRESSURE) cadences — they would never be sampled. Reserve a fraction of
        // the budget for the slowest due cadences WITHOUT enlarging it: keeping the number of
        // serialized SimConnect round-trips per cycle constant preserves the display cadence.
        var reserve = maxPerCycle / 5; // 0 when maxPerCycle < 5 → strict priority at small caps
        var slowReserved = reserve == 0
            ? new List<SimVarDefinition>()
            : ordered
                .Where(d => d.Cadence is SimVarCollectionCadence.Normal
                    or SimVarCollectionCadence.Slow)
                .OrderByDescending(d => CadencePriority(d.Cadence)) // Slow before Normal
                .ThenBy(d => d.Id, StringComparer.OrdinalIgnoreCase)
                .Take(reserve)
                .ToList();

        // Anti-starvation (016.7.1A): residual budgets (often 6) permanently starved Engines Fast
        // behind alphabetically earlier controls.* winners. Reserve Engines slots without
        // enlarging the budget — ENGINE TYPE / N1 / throttle must reach the ValueBag.
        var engineReserve = Math.Max(1, maxPerCycle / 3);
        var slowSet = new HashSet<SimVarDefinition>(slowReserved);
        var engineReserved = ordered
            .Where(d => d.Group == SimVarFunctionalGroup.Engines && !slowSet.Contains(d))
            .Take(engineReserve)
            .ToList();

        var reservedSet = new HashSet<SimVarDefinition>(slowReserved);
        foreach (var eng in engineReserved)
        {
            reservedSet.Add(eng);
        }

        var primaryBudget = maxPerCycle - reservedSet.Count;
        var batch = new List<SimVarDefinition>(maxPerCycle);
        foreach (var definition in ordered)
        {
            if (batch.Count >= primaryBudget)
            {
                break;
            }

            if (reservedSet.Contains(definition))
            {
                continue;
            }

            batch.Add(definition);
        }

        batch.AddRange(engineReserved);
        batch.AddRange(slowReserved);
        return (batch, ordered.Count - batch.Count);
    }

    internal static int CadencePriority(SimVarCollectionCadence cadence) =>
        cadence switch
        {
            SimVarCollectionCadence.OnConnect => 0,
            SimVarCollectionCadence.OnAircraftChanged => 1,
            SimVarCollectionCadence.Realtime => 2,
            SimVarCollectionCadence.Fast => 3,
            SimVarCollectionCadence.Normal => 4,
            SimVarCollectionCadence.Slow => 5,
            _ => 9,
        };

    internal static bool IsUnrecognizedIdFault(string? fault) =>
        !string.IsNullOrWhiteSpace(fault)
        && fault.Contains("UnrecognizedId", StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// Marks Available observations Stale only after the cadence-aware threshold (010.2C).
    /// Slow @ 1 Hz uses ~3 s — never the global 250 ms snapshot freshness window.
    /// </summary>
    internal void ExpireValues(DateTimeOffset now) =>
        _valueBag.Expire(now, _catalog);

    private readonly Dictionary<string,(long Sequence, ReadingState State, bool Stale)> _reported = new();

    internal void RefreshNative(Dictionary<string,Observation> values, NativeTimes times)
    {
        var now = _time.GetUtcNow();
        var stamp = _time.GetTimestamp();
        var groups = new Dictionary<SimVarFunctionalGroup,SimConnectGroupRuntimeState>(_groupStates);
        int valid = 0, faults = 0, timeouts = 0;
        string? error = null;
        foreach (var (key, o) in values)
        {
            var f = o.Field;
            if (!_catalog.TryGet(f.Id, out var d)) continue;
            bool stale = o.Received is { } rx && _time.GetElapsedTime(rx.Tick, stamp) > times.Window(f);
            if (o.State == ReadingState.Valid && !stale) valid++;
            else if (o.State == ReadingState.Timeout) timeouts++;
            else if (o.State != ReadingState.Pending && !stale) faults++;
            if (o.Error != null) error = key + ": " + o.Error;
            var state = groups[d.Group];
            if (o.State == ReadingState.Valid && !stale)
                state = state with { State = SimConnectGroupLifecycleState.Active,
                    AvailableValueCount = state.AvailableValueCount + 1,
                    LastResponseUtc = state.LastResponseUtc > o.Received?.Utc ? state.LastResponseUtc : o.Received?.Utc };
            else if (o.Error != null || stale)
                state = state with { LastError = key + ": " + (o.Error ?? "stale") };
            groups[d.Group] = state with { ConnectionGeneration = times.Generation };
            var status = (o.Sequence, o.State, stale);
            if (_tracker == null || _reported.GetValueOrDefault(key) == status) continue;
            _reported[key] = status;
            if (stale) _tracker.ObserveStale(f.Id, f.Name, now, f.Channel);
            else if (o.State == ReadingState.Valid) _tracker.ObserveReceived(f.Id, f.Name, o.Received!.Value.Utc, f.Channel);
            else if (o.State == ReadingState.Rejected) _tracker.ObserveUnsupported(f.Id, f.Name, now, f.Channel);
            else if (o.State == ReadingState.Timeout) _tracker.ObserveTimedOut(f.Id, f.Name, now, o.Error, f.Channel);
            else if (o.State != ReadingState.Pending) _tracker.ObserveFaulted(f.Id, f.Name, now, o.Error ?? o.State.ToString(), f.Channel);
        }
        foreach (var (id, g) in groups)
            if (g.AvailableValueCount == 0 && g.LastError != null)
                groups[id] = g with { State = SimConnectGroupLifecycleState.Faulted };
        var capabilities = BuildCapabilities(_catalog, _tracker?.Snapshot ?? new Dictionary<string,SimVarAvailabilityState>(),
            AircraftTitle, AtcId, EngineCount, EngineType, now, null, null, PayloadStationCount);
        _tracker?.UpdateCapabilities(capabilities);
        lock (_gate)
        {
            _lastCapabilities = capabilities;
            _metrics = _metrics with
            {
                CatalogDefinitionCount = _catalog.All.Count, ConnectionGeneration = times.Generation,
                AircraftTitle = AircraftTitle, AtcId = AtcId, EngineCount = EngineCount,
                PayloadStationCount = PayloadStationCount, CollectedThisCycle = values.Count,
                SucceededThisCycle = valid, FaultedThisCycle = faults, TimedOutThisCycle = timeouts,
                LastNamedError = error, LastCycleUtc = now, LastCycleDuration = _time.GetElapsedTime(stamp),
                ActiveGroupCount = groups.Values.Count(g => g.AvailableValueCount > 0),
                GroupStates = groups.Values.ToArray()
            };
        }
    }

    private void RefreshStaleAvailability(DateTimeOffset utcNow)
    {
        if (_tracker is null)
        {
            return;
        }

        foreach (var state in _tracker.Snapshot.Values)
        {
            if (state.Status is not SimVarAvailabilityStatus.Available)
            {
                continue;
            }

            if (!_catalog.TryGet(state.Id, out var definition))
            {
                continue;
            }

            var threshold = SimVarCadenceSchedule.StaleThresholdOf(definition.Cadence);
            if (utcNow - (state.LastChangedUtc ?? utcNow) <= threshold)
            {
                continue;
            }

            _tracker.ObserveStale(state.Id, state.SimVarName, utcNow, state.ChannelIndex);
        }
    }

    private void SeedGroupStates_NoLock(SimConnectGroupLifecycleState state)
    {
        _groupStates.Clear();
        foreach (var group in _catalog.Groups)
        {
            _groupStates[group] = new SimConnectGroupRuntimeState(
                Group: group,
                State: state,
                DefinitionId: null,
                RequestId: null,
                LastRequestUtc: null,
                LastResponseUtc: null,
                LastError: null,
                AvailableValueCount: 0,
                ConnectionGeneration: _connectionGeneration);
        }
    }

    private void TouchGroup(
        SimVarFunctionalGroup group,
        SimConnectGroupLifecycleState state,
        string? error = null,
        bool bumpRequest = false,
        bool bumpResponse = false)
    {
        lock (_gate)
        {
            TouchGroup_NoLock(group, state, error, bumpRequest, bumpResponse);
        }
    }

    private void TouchGroup_NoLock(
        SimVarFunctionalGroup group,
        SimConnectGroupLifecycleState state,
        string? error = null,
        bool bumpRequest = false,
        bool bumpResponse = false)
    {
        var utcNow = _time.GetUtcNow();
        _groupStates.TryGetValue(group, out var existing);

        // Never demote Active → Faulted/Requesting from a single channel fault; keep Active.
        // CoolingDown / Unsupported / Stopped are explicit transitions.
        if (existing is { State: SimConnectGroupLifecycleState.Active }
            && state is SimConnectGroupLifecycleState.Faulted
                or SimConnectGroupLifecycleState.Defining
                or SimConnectGroupLifecycleState.Defined
                or SimConnectGroupLifecycleState.Requesting
                or SimConnectGroupLifecycleState.Planned)
        {
            state = SimConnectGroupLifecycleState.Active;
        }

        _groupStates[group] = new SimConnectGroupRuntimeState(
            Group: group,
            State: state,
            DefinitionId: existing?.DefinitionId,
            RequestId: existing?.RequestId,
            LastRequestUtc: bumpRequest ? utcNow : existing?.LastRequestUtc,
            LastResponseUtc: bumpResponse ? utcNow : existing?.LastResponseUtc,
            LastError: error ?? existing?.LastError,
            AvailableValueCount: existing?.AvailableValueCount ?? 0,
            ConnectionGeneration: _connectionGeneration);
    }

    private void RefreshGroupAvailableCounts_NoLock()
    {
        var availability = _tracker?.Snapshot;
        foreach (var group in _groupStates.Keys.ToArray())
        {
            var current = _groupStates[group];
            var count = 0;
            if (availability is not null)
            {
                foreach (var def in _catalog.ByGroup(group))
                {
                    foreach (var state in availability.Values)
                    {
                        if (!string.Equals(state.Id, def.Id, StringComparison.OrdinalIgnoreCase))
                        {
                            continue;
                        }

                        if (state.Status is SimVarAvailabilityStatus.Available or SimVarAvailabilityStatus.Stale)
                        {
                            count++;
                        }
                    }
                }
            }

            _groupStates[group] = current with { AvailableValueCount = count };
        }
    }

    /// <summary>Test seam — forces a group lifecycle transition and refreshes ActiveGroupCount.</summary>
    internal void ForceGroupLifecycleForTests(
        SimVarFunctionalGroup group,
        SimConnectGroupLifecycleState state)
    {
        TouchGroup(
            group,
            state,
            bumpRequest: state is SimConnectGroupLifecycleState.Requesting
                or SimConnectGroupLifecycleState.Defining,
            bumpResponse: state is SimConnectGroupLifecycleState.Active);

        lock (_gate)
        {
            RefreshGroupAvailableCounts_NoLock();
            var groupStates = _groupStates.Values
                .OrderBy(g => g.Group.ToString(), StringComparer.OrdinalIgnoreCase)
                .ToArray();
            var activeGroups = groupStates.Count(g => g.State == SimConnectGroupLifecycleState.Active);
            _metrics = _metrics with
            {
                ActiveGroupCount = activeGroups,
                GroupStates = groupStates,
                ConnectionGeneration = _connectionGeneration,
            };
        }
    }

    private void RefreshPendingCadenceFlags()
    {
        lock (_gate)
        {
            if (_onConnectPending
                && _catalog.ByCadence(SimVarCollectionCadence.OnConnect)
                    .All(d => _lastCollectedUtcById.ContainsKey(d.Id)))
            {
                _onConnectPending = false;
            }

            if (_onAircraftChangedPending
                && _catalog.ByCadence(SimVarCollectionCadence.OnAircraftChanged)
                    .All(d => _lastCollectedUtcById.ContainsKey(d.Id)))
            {
                _onAircraftChangedPending = false;
            }
        }
    }

    /// <summary>Reads a finite double from the value bag.</summary>
    public bool TryGetDouble(string id, out double value, int? channel = null)
    {
        value = default;
        if (!_valueBag.TryGet(id, out var cached, channel)
            || cached.TimedOut
            || cached.Value is null)
        {
            return false;
        }

        switch (cached.Value)
        {
            case double d when double.IsFinite(d):
                value = d;
                return true;
            case float f when double.IsFinite(f):
                value = f;
                return true;
            case int i:
                value = i;
                return true;
            case long l:
                value = l;
                return true;
            case bool b:
                value = b ? 1.0 : 0.0;
                return true;
            default:
                return false;
        }
    }

    /// <summary>Reads a non-empty string from the value bag.</summary>
    public bool TryGetString(string id, out string value)
    {
        value = string.Empty;
        if (!_valueBag.TryGet(id, out var cached)
            || cached.TimedOut
            || cached.Value is not string s
            || string.IsNullOrWhiteSpace(s))
        {
            return false;
        }

        value = s;
        return true;
    }

    /// <summary>Reads a bool from the value bag (supports numeric encodings).</summary>
    public bool TryGetBool(string id, out bool value)
    {
        value = default;
        if (!_valueBag.TryGet(id, out var cached) || cached.TimedOut || cached.Value is null)
        {
            return false;
        }

        switch (cached.Value)
        {
            case bool b:
                value = b;
                return true;
            case double d when double.IsFinite(d):
                value = d >= 0.5;
                return true;
            case float f when double.IsFinite(f):
                value = f >= 0.5f;
                return true;
            case int i:
                value = i != 0;
                return true;
            default:
                return false;
        }
    }

    private bool TryGetInt32(string id, out int value)
    {
        value = default;
        if (!TryGetDouble(id, out var d))
        {
            return false;
        }

        value = (int)Math.Round(d);
        return true;
    }

    /// <summary>
    /// Marks catalogue ids as freshly collected so DuePeriodic does not re-schedule them
    /// until their cadence elapses (used after HUD grouped struct ingestion — 016.3F).
    /// </summary>
    public void MarkCollected(IEnumerable<string> ids, DateTimeOffset utcNow)
    {
        ArgumentNullException.ThrowIfNull(ids);
        lock (_gate)
        {
            foreach (var id in ids)
            {
                if (!string.IsNullOrWhiteSpace(id))
                {
                    _lastCollectedUtcById[id] = utcNow;
                }
            }
        }
    }

    private List<SimVarDefinition> BuildDueList(
        DateTimeOffset utcNow,
        bool onConnectPending,
        bool onAircraftChangedPending)
    {
        var due = new List<SimVarDefinition>(_catalog.DuePeriodic(utcNow, _lastCollectedUtcById));

        if (onConnectPending)
        {
            foreach (var definition in _catalog.ByCadence(SimVarCollectionCadence.OnConnect))
            {
                due.Add(definition);
            }
        }

        if (onAircraftChangedPending)
        {
            foreach (var definition in _catalog.ByCadence(SimVarCollectionCadence.OnAircraftChanged))
            {
                due.Add(definition);
            }
        }

        // OnDemand is never included in automatic collection.
        return due;
    }

    private static bool PassesCapabilityGate(
        SimVarFunctionalGroup group,
        int? engineType,
        string? category)
    {
        switch (group)
        {
            case SimVarFunctionalGroup.Helicopter:
                if (engineType == HelicopterEngineType)
                {
                    return true;
                }

                return category is not null
                    && category.Contains("HELICOPTER", StringComparison.OrdinalIgnoreCase);

            case SimVarFunctionalGroup.Glider:
                return category is not null
                    && category.Contains("GLIDER", StringComparison.OrdinalIgnoreCase);

            case SimVarFunctionalGroup.BalloonSpecialAircraft:
                return category is not null
                    && category.Contains("BALLOON", StringComparison.OrdinalIgnoreCase);

            default:
                return true;
        }
    }

    /// <summary>
    /// Returns channel indices to read, an empty list for a single non-indexed read (sentinel null channel),
    /// or <c>null</c> when the definition should be skipped entirely (e.g. zero payload stations).
    /// </summary>
    private List<int?>? ExpandChannels(
        SimVarDefinition definition,
        int? engineCount,
        int? payloadStationCount)
    {
        if (!definition.IsIndexed)
        {
            return [null];
        }

        var slot = definition.IndexSlotName;
        if (string.Equals(slot, "engine", StringComparison.OrdinalIgnoreCase))
        {
            var count = Math.Clamp(engineCount ?? 1, 1, _limits.MaxEngines);
            return Enumerable.Range(1, count).Select(i => (int?)i).ToList();
        }

        if (string.Equals(slot, "payload", StringComparison.OrdinalIgnoreCase))
        {
            var stations = Math.Min(payloadStationCount ?? 0, _limits.MaxPayloadStations);
            if (stations <= 0)
            {
                return null;
            }

            return Enumerable.Range(1, stations).Select(i => (int?)i).ToList();
        }

        // Unknown slot — single channel using declared Index when present, else channel 1.
        return [definition.Index ?? 1];
    }

    private async Task<CollectOutcome> CollectOneAsync(
        SimConnectClient client,
        SimVarDefinition definition,
        int? channel,
        DateTimeOffset utcNow,
        CancellationToken cancellationToken,
        SimConnectPacketCorrelationRegistry? correlation)
    {
        var simVarName = definition.ResolveSimVarName(channel);
        object? value = null;
        string? fault = null;
        var ok = false;
        var group = definition.Group.ToString();
        var cadence = definition.Cadence.ToString();

        try
        {
            switch (definition.ValueKind)
            {
                case SimVarValueKind.String:
                {
                    var (success, raw, err) = await SimConnectSimVarReader
                        .TryGetAsync<string>(
                            client, simVarName, definition.Unit, cancellationToken,
                            correlation, definition.Id, group, cadence)
                        .ConfigureAwait(false);
                    ok = success;
                    value = raw;
                    fault = err;
                    break;
                }
                case SimVarValueKind.Bool:
                {
                    var (success, raw, err) = await SimConnectSimVarReader
                        .TryGetAsync<double>(
                            client, simVarName, definition.Unit, cancellationToken,
                            correlation, definition.Id, group, cadence)
                        .ConfigureAwait(false);
                    if (success && double.IsFinite(raw))
                    {
                        ok = true;
                        value = raw >= 0.5;
                    }
                    else
                    {
                        var (boolOk, boolRaw, boolErr) = await SimConnectSimVarReader
                            .TryGetAsync<bool>(
                                client, simVarName, definition.Unit, cancellationToken,
                                correlation, definition.Id, group, cadence)
                            .ConfigureAwait(false);
                        ok = boolOk;
                        value = boolRaw;
                        fault = boolOk ? null : (boolErr ?? err);
                    }

                    break;
                }
                case SimVarValueKind.Double:
                {
                    var (success, raw, err) = await SimConnectSimVarReader
                        .TryGetAsync<double>(
                            client, simVarName, definition.Unit, cancellationToken,
                            correlation, definition.Id, group, cadence)
                        .ConfigureAwait(false);
                    ok = success;
                    value = raw;
                    fault = err;
                    break;
                }
                case SimVarValueKind.Int32:
                {
                    var (success, raw, err) = await SimConnectSimVarReader
                        .TryGetAsync<double>(
                            client, simVarName, definition.Unit, cancellationToken,
                            correlation, definition.Id, group, cadence)
                        .ConfigureAwait(false);
                    if (success && double.IsFinite(raw))
                    {
                        ok = true;
                        value = (int)Math.Round(raw);
                    }
                    else
                    {
                        ok = false;
                        fault = err;
                    }

                    break;
                }
                default:
                    fault = $"Unsupported value kind '{definition.ValueKind}' for '{definition.Id}'.";
                    break;
            }
        }
        catch (OperationCanceledException)
        {
            throw;
        }

        var timedOut = !ok && IsTimeoutFault(fault);
        _valueBag.Set(new SimConnectCatalogCachedValue(
            Id: definition.Id,
            SimVarName: simVarName,
            ChannelIndex: channel,
            Value: ok ? value : null,
            ReceivedAtUtc: _time.GetUtcNow(),
            TimedOut: timedOut,
            Fault: ok ? null : fault));

        if (ok)
        {
            _tracker?.ObserveReceived(definition.Id, simVarName, utcNow, channel);
            return CollectOutcome.Succeeded;
        }

        if (timedOut)
        {
            _tracker?.ObserveTimedOut(definition.Id, simVarName, utcNow, fault, channel);
            return CollectOutcome.TimedOut;
        }

        var detail = string.IsNullOrWhiteSpace(fault) ? $"SimVar '{simVarName}' failed." : fault;
        if (IsUnrecognizedIdFault(detail))
        {
            _tracker?.ObserveUnsupported(definition.Id, simVarName, utcNow, channel);
        }
        else
        {
            _tracker?.ObserveFaulted(definition.Id, simVarName, utcNow, detail, channel);
        }

        return CollectOutcome.Faulted;
    }

    private bool IsTrackedUnsupported(string catalogId)
    {
        if (_tracker is null)
        {
            return false;
        }

        foreach (var state in _tracker.Snapshot.Values)
        {
            if (string.Equals(state.Id, catalogId, StringComparison.OrdinalIgnoreCase)
                && state.Status == SimVarAvailabilityStatus.Unsupported)
            {
                return true;
            }
        }

        return false;
    }

    private void DetectAircraftChange(string? title, string? atcId)
    {
        string? previousTitle;
        string? previousAtcId;
        lock (_gate)
        {
            previousTitle = _fingerprintTitle;
            previousAtcId = _fingerprintAtcId;
            _fingerprintTitle = title;
            _fingerprintAtcId = atcId;
        }

        var hadFingerprint = previousTitle is not null || previousAtcId is not null;
        if (!hadFingerprint)
        {
            return;
        }

        var changed = !string.Equals(previousTitle, title, StringComparison.Ordinal)
            || !string.Equals(previousAtcId, atcId, StringComparison.Ordinal);
        if (!changed)
        {
            return;
        }

        foreach (var definition in _catalog.All)
        {
            if (definition.IsIndexed
                && string.Equals(definition.IndexSlotName, "engine", StringComparison.OrdinalIgnoreCase))
            {
                _valueBag.ClearChannels(definition.Id);
            }
        }

        CancellationTokenSource previous;
        lock (_gate)
        {
            _onAircraftChangedPending = true;
            previous = _aircraftCts;
            _aircraftCts = new CancellationTokenSource();
        }

        CancelAndDispose(previous);
    }

    /// <summary>
    /// Mirrors <c>SimVarAvailabilityTracker.BuildCapabilities</c> so the SimConnect project
    /// can rebuild capabilities without taking a Core project reference.
    /// </summary>
    private static AircraftCapabilitySnapshot BuildCapabilities(
        ISimVarCatalog catalog,
        IReadOnlyDictionary<string, SimVarAvailabilityState> states,
        string? aircraftTitle,
        string? atcId,
        int? engineCount,
        int? engineType,
        DateTimeOffset utcNow,
        int? fuelTankCount,
        int? electricalCircuitCount,
        int? payloadStationCount)
    {
        var available = new HashSet<SimVarFunctionalGroup>();
        var partial = new HashSet<SimVarFunctionalGroup>();

        foreach (var group in catalog.Groups)
        {
            var defs = catalog.ByGroup(group);
            if (defs.Count == 0)
            {
                continue;
            }

            var anyAvailable = false;
            var anyProblem = false;
            var anyObserved = false;

            foreach (var def in defs)
            {
                foreach (var state in states.Values)
                {
                    if (!string.Equals(state.Id, def.Id, StringComparison.OrdinalIgnoreCase))
                    {
                        continue;
                    }

                    anyObserved = true;
                    switch (state.Status)
                    {
                        case SimVarAvailabilityStatus.Available:
                        case SimVarAvailabilityStatus.Stale:
                            anyAvailable = true;
                            break;
                        case SimVarAvailabilityStatus.Unsupported:
                        case SimVarAvailabilityStatus.TimedOut:
                        case SimVarAvailabilityStatus.Faulted:
                            anyProblem = true;
                            break;
                    }
                }
            }

            if (!anyObserved)
            {
                continue;
            }

            if (anyAvailable && anyProblem)
            {
                partial.Add(group);
            }
            else if (anyAvailable)
            {
                available.Add(group);
            }
            else if (anyProblem)
            {
                partial.Add(group);
            }
        }

        return new AircraftCapabilitySnapshot(
            AircraftTitle: aircraftTitle,
            AtcId: atcId,
            EngineCount: engineCount,
            EngineType: engineType,
            FuelTankCount: fuelTankCount,
            ElectricalCircuitCount: electricalCircuitCount,
            PayloadStationCount: payloadStationCount,
            AvailableGroups: available,
            PartialGroups: partial,
            ObservedAtUtc: utcNow);
    }

    private static bool IsTimeoutFault(string? fault) =>
        !string.IsNullOrWhiteSpace(fault)
        && fault.Contains("timed out", StringComparison.OrdinalIgnoreCase);

    private static void CancelAndDispose(CancellationTokenSource cts)
    {
        try
        {
            cts.Cancel();
        }
        catch (ObjectDisposedException)
        {
            // Already disposed.
        }

        cts.Dispose();
    }

    private enum CollectOutcome
    {
        Succeeded,
        TimedOut,
        Faulted,
    }
}
