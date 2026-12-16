using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using MFDConnect.Core.Aircraft;
using MFDConnect.Shared.Contracts;
using MFDConnect.Shared.Models.AircraftState;
using MFDConnect.Shared.Models.Builder;
using MFDConnect.Shared.Models.Mfd;
using MFDConnect.Shared.Models.SimConnectCatalog;
using MFDConnect.Shared.Models.Telemetry;
using MFDConnect.Shared.Presentation;

namespace MFDConnect.UI.ViewModels.Mfd;

/// <summary>
/// INFO / SIM STATUS — diagnostic page over AircraftState.Systems + collector health.
/// Non-RP observation tool; not a final domain UI.
/// TEMPORARY 016.7.1A: BagProbe section + DUMP BAG one-shot.
/// </summary>
public partial class SimStatusPageViewModel : ObservableObject, IMfdContextualActionProvider, IDisposable
{
    private static readonly SimVarFunctionalGroup[] GroupOrder =
        Enum.GetValues<SimVarFunctionalGroup>();

    private readonly IAircraftStateService _aircraft;
    private readonly ITelemetryProvider _telemetry;
    private readonly ITelemetryBagProbe? _bagProbe;
    private readonly ISimVarAvailabilityTracker _availability;
    private readonly IMfdNavigationService _navigation;
    private readonly IRuntimeDiagnosticLog? _runtimeLog;
    private readonly IUiThreadMarshaler _ui;
    private readonly IDisposable _subscription;
    private bool _disposed;
    private readonly UiFrameGate _updates = new();
    private void QueueLatest(Action apply) => _updates.Offer(_ui, () => { if (!_disposed) apply(); });
    private string? _previousTitle;
    private string? _previousAtcId;
    private bool _identitySeeded;
    private bool _bagProbeLoggedOnce;
    private string? _lastDumpPath;
    private string? _lastDumpError;

    public SimStatusPageViewModel(
        IAircraftStateService aircraft,
        ITelemetryProvider telemetry,
        ISimVarAvailabilityTracker availability,
        IMfdNavigationService navigation,
        IUiThreadMarshaler ui,
        ITelemetryBagProbe? bagProbe = null,
        IRuntimeDiagnosticLog? runtimeLog = null)
    {
        _aircraft = aircraft ?? throw new ArgumentNullException(nameof(aircraft));
        _telemetry = telemetry ?? throw new ArgumentNullException(nameof(telemetry));
        _bagProbe = bagProbe ?? telemetry as ITelemetryBagProbe;
        _availability = availability ?? throw new ArgumentNullException(nameof(availability));
        _navigation = navigation ?? throw new ArgumentNullException(nameof(navigation));
        _runtimeLog = runtimeLog;
        _ui = ui ?? throw new ArgumentNullException(nameof(ui));

        Rows = [];
        GroupRows = [];
        SelectedGroup = GroupOrder[0];

        ApplyAll();
        _subscription = _aircraft.Subscribe(_ => QueueLatest(ApplyAll));
        _telemetry.HealthChanged += OnHealthChanged;
        _availability.Changed += OnAvailabilityChanged;
        _navigation.PageActionInvoked += OnPageActionInvoked;
        _navigation.ContextualActions.Register(this);
    }

    public MfdPageKey Page => MfdPageKey.Info;

    public IReadOnlyList<MfdContextualPageAction> GetActions() =>
    (MfdContextualPageAction[])[
        // TEMPORARY 016.7.1A — overlays Right 3/4 even if persisted layout lacks them.
        new MfdContextualPageAction(
            SimStatusActionIds.BagProbe, "BAG PROBE", BuilderOsbEdge.Right, 3),
        new MfdContextualPageAction(
            SimStatusActionIds.DumpTelemetryBag, "DUMP BAG", BuilderOsbEdge.Right, 4),
    ];

    public bool TryInvoke(string actionId)
    {
        // Labels overlay sets PageActionId; InvokePageAction also raises PageActionInvoked,
        // which calls ApplyAction — avoid double dump by not handling here.
        return false;
    }

    public string PageTitle { get; } = "INFO";

    public string PageSubtitle { get; } = "SIM STATUS · global telemetry validation";

    public ObservableCollection<SimStatusRow> Rows { get; }

    public ObservableCollection<SimStatusRow> GroupRows { get; }

    [ObservableProperty]
    public partial SimStatusSection CurrentSection { get; set; } = SimStatusSection.Overview;

    [ObservableProperty]
    public partial string SectionLabel { get; set; } = "OVERVIEW";

    [ObservableProperty]
    public partial string ConnectionLabel { get; set; } = "Stopped";

    [ObservableProperty]
    public partial string SystemsBagLabel { get; set; } = "Unavailable";

    [ObservableProperty]
    public partial string OverviewSummary { get; set; } = TelemetryDisplay.Placeholder;

    [ObservableProperty]
    public partial bool AircraftChangedDetected { get; set; }

    [ObservableProperty]
    public partial SimVarFunctionalGroup SelectedGroup { get; set; }

    [ObservableProperty]
    public partial string SelectedGroupLabel { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string SelectedGroupStatus { get; set; } = TelemetryDisplay.Placeholder;

    public void ApplyAction(string actionId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(actionId);

        switch (actionId)
        {
            case SimStatusActionIds.Overview:
                CurrentSection = SimStatusSection.Overview;
                break;
            case SimStatusActionIds.Session:
                CurrentSection = SimStatusSection.Session;
                break;
            case SimStatusActionIds.Aircraft:
                CurrentSection = SimStatusSection.Aircraft;
                break;
            case SimStatusActionIds.Collector:
                CurrentSection = SimStatusSection.Collector;
                break;
            case SimStatusActionIds.Systems:
                CurrentSection = SimStatusSection.Systems;
                break;
            case SimStatusActionIds.Availability:
                CurrentSection = SimStatusSection.Availability;
                break;
            case SimStatusActionIds.Capabilities:
                CurrentSection = SimStatusSection.Capabilities;
                break;
            case SimStatusActionIds.NextGroup:
                CurrentSection = SimStatusSection.GroupDetail;
                CycleGroup(+1);
                break;
            case SimStatusActionIds.PrevGroup:
                CurrentSection = SimStatusSection.GroupDetail;
                CycleGroup(-1);
                break;
            case SimStatusActionIds.BagProbe:
                CurrentSection = SimStatusSection.BagProbe;
                break;
            case SimStatusActionIds.DumpTelemetryBag:
                DumpTelemetryBagOnce();
                CurrentSection = SimStatusSection.BagProbe;
                break;
            default:
                return;
        }

        ApplyAll();
    }

    private void OnPageActionInvoked(object? sender, string actionId) =>
        _ui.Post(() => ApplyAction(actionId));

    private void OnHealthChanged(object? sender, EventArgs e) =>
        QueueLatest(ApplyAll);

    private void OnAvailabilityChanged(object? sender, EventArgs e) =>
        QueueLatest(ApplyAll);

    private void CycleGroup(int delta)
    {
        var index = Array.IndexOf(GroupOrder, SelectedGroup);
        if (index < 0)
        {
            index = 0;
        }

        index = (index + delta + GroupOrder.Length) % GroupOrder.Length;
        SelectedGroup = GroupOrder[index];
    }

    private void ApplyAll()
    {
        var state = _aircraft.Current;
        var health = _telemetry.Health;
        var capabilities = _availability.Capabilities;
        var availabilitySnapshot = _availability.Snapshot;
        var counts = SimStatusProjector.CountAvailability(availabilitySnapshot);
        var metrics = health.CollectionMetrics;

        ConnectionLabel = state?.Meta.ConnectionState.ToString()
            ?? _aircraft.ConnectionState.ToString();
        SystemsBagLabel = state?.Systems is null ? "Unavailable" : "Present";

        var title = FormatIdentity(state?.Identity.AircraftTitle, state?.Identity.Title);
        var atc = state is null
            ? TelemetryDisplay.Placeholder
            : TelemetryDisplay.Format(state.Identity.AtcId);

        TrackAircraftChange(title, atc);

        SectionLabel = CurrentSection switch
        {
            SimStatusSection.Overview => "OVERVIEW",
            SimStatusSection.Session => "SESSION",
            SimStatusSection.Aircraft => "AIRCRAFT",
            SimStatusSection.Collector => "COLLECTOR",
            SimStatusSection.Systems => "SYSTEMS",
            SimStatusSection.Availability => "AVAILABILITY",
            SimStatusSection.Capabilities => "CAPABILITIES",
            SimStatusSection.GroupDetail => "GROUP",
            SimStatusSection.BagProbe => "BAG PROBE · TEMP",
            _ => "INFO",
        };

        MaybeLogBagProbeOnce(health.BagProbe ?? _bagProbe?.CaptureBagProbe());

        OverviewSummary =
            $"{(health.SimulatorPaused ? "PAUSED" : health.GlobalStatus.ToString())} · {ConnectionLabel} · "
            + $"Avail {counts.Available}/{Math.Max(counts.Total, 1)} · "
            + $"Groups {metrics?.ActiveGroupCount ?? 0}";

        SelectedGroupLabel = SelectedGroup.ToString();
        SelectedGroupStatus = SimStatusProjector.GroupSyntheticStatus(SelectedGroup, capabilities);

        Rows.Clear();
        foreach (var row in BuildRows(state, health, capabilities, counts, metrics, title, atc))
        {
            Rows.Add(row);
        }

        GroupRows.Clear();
        foreach (var group in GroupOrder)
        {
            GroupRows.Add(new SimStatusRow(
                group.ToString(),
                SimStatusProjector.GroupSyntheticStatus(group, capabilities),
                IsAvailable: capabilities.AvailableGroups.Contains(group)
                             || capabilities.PartialGroups.Contains(group)));
        }
    }

    private IEnumerable<SimStatusRow> BuildRows(
        AircraftState? state,
        TelemetryHealthSnapshot health,
        AircraftCapabilitySnapshot capabilities,
        SimStatusAvailabilityCounts counts,
        SimConnectCollectionMetrics? metrics,
        string title,
        string atc)
    {
        return CurrentSection switch
        {
            SimStatusSection.Session => BuildSessionRows(state, health),
            SimStatusSection.Aircraft => BuildAircraftRows(state, capabilities, title, atc),
            SimStatusSection.Collector => BuildCollectorRows(metrics),
            SimStatusSection.Availability => BuildAvailabilityRows(counts),
            SimStatusSection.Capabilities => BuildCapabilityRows(capabilities),
            SimStatusSection.Systems => BuildSystemsRows(state),
            SimStatusSection.GroupDetail => BuildGroupDetailRows(SelectedGroup, metrics),
            SimStatusSection.BagProbe => BuildBagProbeRows(
                health.BagProbe ?? _bagProbe?.CaptureBagProbe()),
            _ => BuildOverviewRows(state, health, counts, metrics),
        };
    }

    private static IEnumerable<SimStatusRow> BuildGroupDetailRows(
        SimVarFunctionalGroup group,
        SimConnectCollectionMetrics? metrics)
    {
        var runtime = metrics?.GroupStates?.FirstOrDefault(g => g.Group == group);
        return
        (SimStatusRow[])[
            Row("GROUP", group.ToString(), true),
            Row("STATE", runtime?.State.ToString() ?? TelemetryDisplay.Placeholder, runtime is not null),
            Row("STATUS", runtime is null
                ? TelemetryDisplay.Placeholder
                : runtime.State.ToString(), runtime is not null),
            Row("DEFINE ID", runtime?.DefinitionId?.ToString() ?? TelemetryDisplay.Placeholder,
                runtime?.DefinitionId is not null),
            Row("REQUEST ID", runtime?.RequestId?.ToString() ?? TelemetryDisplay.Placeholder,
                runtime?.RequestId is not null),
            Row("LAST REQ", runtime?.LastRequestUtc?.ToString("HH:mm:ss") ?? TelemetryDisplay.Placeholder,
                runtime?.LastRequestUtc is not null),
            Row("LAST RESP", runtime?.LastResponseUtc?.ToString("HH:mm:ss") ?? TelemetryDisplay.Placeholder,
                runtime?.LastResponseUtc is not null),
            Row("LAST ERR", runtime?.LastError ?? TelemetryDisplay.Placeholder, runtime?.LastError is not null),
            Row("AVAILABLE N", runtime?.AvailableValueCount.ToString() ?? TelemetryDisplay.Placeholder, runtime is not null),
            Row("GEN", (runtime?.ConnectionGeneration ?? metrics?.ConnectionGeneration)?.ToString() ?? TelemetryDisplay.Placeholder, runtime is not null || metrics is not null),
            Row("CADENCE", CadenceHint(group), true),
        ];
    }

    private static IEnumerable<SimStatusRow> BuildOverviewRows(
        AircraftState? state,
        TelemetryHealthSnapshot health,
        SimStatusAvailabilityCounts counts,
        SimConnectCollectionMetrics? metrics) =>
    (SimStatusRow[])[
        Row("RUNTIME", health.GlobalStatus.ToString(), true),
        Row("SIMCONNECT", health.ConnectionState.ToString(), true),
        Row("SYSTEMS BAG", state?.Systems is null ? "Unavailable" : "Present", state?.Systems is not null),
        Row("AVAILABLE", counts.Available.ToString(), true),
        Row("PARTIAL", counts.Partial.ToString(), true),
        Row("ACTIVE GROUPS", (metrics?.ActiveGroupCount ?? 0).ToString(), metrics is not null),
        Row("LAST ERROR", metrics?.LastNamedError ?? health.LastError ?? TelemetryDisplay.Placeholder,
            metrics?.LastNamedError is not null || health.LastError is not null),
        Row("TRANSPORT", metrics?.LastTransportDiagnostic ?? TelemetryDisplay.Placeholder,
            metrics?.LastTransportDiagnostic is not null),
        Row("SENDID", metrics?.LastExceptionSendId?.ToString() ?? TelemetryDisplay.Placeholder,
            metrics?.LastExceptionSendId is not null),
        Row("CORR", metrics?.LastCorrelatedOperation ?? TelemetryDisplay.Placeholder,
            metrics?.LastCorrelatedOperation is not null),
        Row("INDEX MEANING", metrics?.LastExceptionIndexMeaning ?? TelemetryDisplay.Placeholder,
            metrics?.LastExceptionIndexMeaning is not null),
        Row("BAG TRIAGE", health.BagProbe?.TriageHint ?? TelemetryDisplay.Placeholder,
            health.BagProbe is not null),
        // TEMP 016.7.1B/C — ENGINE renderer + chain probe (not part of the final ENGINE UI).
        // Session totals survive detach, so these stay readable after leaving ENGINE.
        Row("ENGINE RENDER", MFDConnect.UI.Controls.Avionics.Systems.EngineRendererDiagnostics.Current.FormatSummary(), true),
        Row("ENGINE CHAIN", MFDConnect.Shared.Runtime.EngineChainProbe.Current.FormatSummary(), true),
        Row("DATA AGE", SimStatusProjector.FormatAge(health.LatestSnapshotAge), health.LatestSnapshotAge is not null),
    ];

    private static IEnumerable<SimStatusRow> BuildSessionRows(
        AircraftState? state,
        TelemetryHealthSnapshot health)
    {
        var systems = state?.Systems;
        return
        (SimStatusRow[])[
            Row("RUNTIME", health.GlobalStatus.ToString(), true),
            Row("SIMCONNECT", health.ConnectionState.ToString(), true),
            Row("PRESENCE", health.MsfsPresence.ToString(), true),
            Row("SIM RATE", FormatCell(systems?.Simulator.SimulationRate, "0.0"), systems?.Simulator.SimulationRate.HasValue == true),
            Row("PAUSE/DISABLED", FormatBool(systems?.Simulator.SimDisabled), systems?.Simulator.SimDisabled.HasValue == true),
            Row("SLEW", FormatBool(systems?.Simulator.SlewActive), systems?.Simulator.SlewActive.HasValue == true),
            Row("ON GROUND", state is null ? TelemetryDisplay.Placeholder : TelemetryDisplay.Format(state.FlightPhase.SurfaceState),
                state?.FlightPhase.SurfaceState.HasValue == true),
            Row("LAST UPDATE", health.LastDataReceivedUtc?.ToString("HH:mm:ss") ?? TelemetryDisplay.Placeholder,
                health.LastDataReceivedUtc is not null),
            Row("DATA AGE", SimStatusProjector.FormatAge(health.LatestSnapshotAge), health.LatestSnapshotAge is not null),
            Row("FLOW", health.SimulatorPaused ? "PAUSED" : health.GlobalStatus.ToString(), true),
            Row("NATIVE RX", health.NativeMessageCount?.ToString() ?? "—", health.NativeMessageCount.HasValue),
            Row("PUSH RT", health.RealtimePushCount?.ToString() ?? "—", health.RealtimePushCount.HasValue),
            Row("PUBLISH HZ", health.EffectivePublishHz?.ToString("0.0") ?? TelemetryDisplay.Placeholder,
                health.EffectivePublishHz is not null),
        ];
    }

    private IEnumerable<SimStatusRow> BuildAircraftRows(
        AircraftState? state,
        AircraftCapabilitySnapshot capabilities,
        string title,
        string atc) =>
    (SimStatusRow[])[
        Row("TITLE", title, title != TelemetryDisplay.Placeholder),
        Row("ATC ID", atc, atc != TelemetryDisplay.Placeholder),
        Row("ATC TYPE", TelemetryDisplay.Placeholder, false),
        Row("ATC MODEL", TelemetryDisplay.Placeholder, false),
        Row("CATEGORY", TelemetryDisplay.Placeholder, false),
        Row("MANUFACTURER", TelemetryDisplay.Placeholder, false),
        Row("ENGINES", TelemetryDisplay.Format(state?.Engines.EngineCount ?? TelemetryValue<int>.NeverReceived()),
            state?.Engines.EngineCount.HasValue == true),
        Row("ENG TYPE", SimStatusProjector.FormatEngineType(capabilities.EngineType), capabilities.EngineType is not null),
        Row("ENG GROUP", state?.Engines.EngineGroupLabel ?? TelemetryDisplay.Placeholder,
            !string.IsNullOrWhiteSpace(state?.Engines.EngineGroupLabel)),
        Row("WEIGHT", FormatCell(state?.Systems?.Weight.TotalWeightPounds, "0"),
            state?.Systems?.Weight.TotalWeightPounds.HasValue == true),
        Row("CG %", FormatCell(state?.Systems?.Weight.CgPercent, "0.0"),
            state?.Systems?.Weight.CgPercent.HasValue == true),
        Row("AC CHANGE", AircraftChangedDetected ? "YES" : "NO", true),
    ];

    private static IEnumerable<SimStatusRow> BuildCollectorRows(SimConnectCollectionMetrics? metrics)
    {
        if (metrics is null)
        {
            return
            (SimStatusRow[])[
                Row("METRICS", "Unavailable", false),
                Row("NOTE", "No live collection metrics", false),
            ];
        }

        return
        (SimStatusRow[])[
            Row("ACTIVE GROUPS", metrics.ActiveGroupCount.ToString(), true),
            Row("CATALOG DEFS", metrics.CatalogDefinitionCount.ToString(), true),
            Row("PLANNED RT", metrics.PlannedByRealtime.ToString(), true),
            Row("PLANNED FAST", metrics.PlannedByFast.ToString(), true),
            Row("PLANNED NORM", metrics.PlannedByNormal.ToString(), true),
            Row("PLANNED SLOW", metrics.PlannedBySlow.ToString(), true),
            Row("ON CONNECT", metrics.PlannedOnConnect.ToString(), true),
            Row("ON AC CHANGE", metrics.PlannedOnAircraftChanged.ToString(), true),
            Row("SUCCESS", metrics.SucceededThisCycle.ToString(), true),
            Row("TIMEOUT", metrics.TimedOutThisCycle.ToString(), true),
            Row("FAULT", metrics.FaultedThisCycle.ToString(), true),
            Row("LATE CYCLES", metrics.SkippedLateCycles.ToString(), true),
            Row("CYCLE MS", metrics.LastCycleDuration.TotalMilliseconds.ToString("0"), true),
            Row("BATCH", $"{metrics.CollectedThisCycle}/{metrics.DeferredThisCycle} deferred", true),
            Row("GEN", metrics.ConnectionGeneration.ToString(), true),
            Row("LAST ERROR", metrics.LastNamedError ?? TelemetryDisplay.Placeholder, metrics.LastNamedError is not null),
            Row("TRANSPORT", metrics.LastTransportDiagnostic ?? TelemetryDisplay.Placeholder,
                metrics.LastTransportDiagnostic is not null),
            Row("SENDID", metrics.LastExceptionSendId?.ToString() ?? TelemetryDisplay.Placeholder,
                metrics.LastExceptionSendId is not null),
            Row("INDEX", metrics.LastExceptionIndex?.ToString() ?? TelemetryDisplay.Placeholder,
                metrics.LastExceptionIndex is not null),
            Row("INDEX MEANING", metrics.LastExceptionIndexMeaning ?? TelemetryDisplay.Placeholder,
                metrics.LastExceptionIndexMeaning is not null),
            Row("CORR", metrics.LastCorrelatedOperation ?? TelemetryDisplay.Placeholder,
                metrics.LastCorrelatedOperation is not null),
        ];
    }

    private static IEnumerable<SimStatusRow> BuildAvailabilityRows(SimStatusAvailabilityCounts counts) =>
    (SimStatusRow[])[
        Row("AVAILABLE", counts.Available.ToString(), true),
        Row("PARTIAL", counts.Partial.ToString(), true),
        Row("UNSUPPORTED", counts.Unsupported.ToString(), true),
        Row("TIMED OUT", counts.TimedOut.ToString(), true),
        Row("FAULTED", counts.Faulted.ToString(), true),
        Row("STALE", counts.Stale.ToString(), true),
        Row("NEVER RECV", counts.NeverReceived.ToString(), true),
        Row("TOTAL OBS", counts.Total.ToString(), true),
    ];

    private static IEnumerable<SimStatusRow> BuildCapabilityRows(AircraftCapabilitySnapshot capabilities) =>
    (SimStatusRow[])[
        Row("TITLE", capabilities.AircraftTitle ?? TelemetryDisplay.Placeholder, capabilities.AircraftTitle is not null),
        Row("ATC ID", capabilities.AtcId ?? TelemetryDisplay.Placeholder, capabilities.AtcId is not null),
        Row("ENGINES", capabilities.EngineCount?.ToString() ?? TelemetryDisplay.Placeholder, capabilities.EngineCount is not null),
        Row("ENG TYPE", SimStatusProjector.FormatEngineType(capabilities.EngineType), capabilities.EngineType is not null),
        Row("FUEL TANKS", capabilities.FuelTankCount?.ToString() ?? TelemetryDisplay.Placeholder, capabilities.FuelTankCount is not null),
        Row("PAYLOAD STN", capabilities.PayloadStationCount?.ToString() ?? TelemetryDisplay.Placeholder, capabilities.PayloadStationCount is not null),
        Row("CIRCUITS", capabilities.ElectricalCircuitCount?.ToString() ?? TelemetryDisplay.Placeholder, capabilities.ElectricalCircuitCount is not null),
        Row("COM/NAV", $"{SimVarIndexLimits.Default.MaxComRadios}/{SimVarIndexLimits.Default.MaxNavRadios}", true),
        Row("AVAIL GROUPS", capabilities.AvailableGroups.Count.ToString(), true),
        Row("PARTIAL GROUPS", capabilities.PartialGroups.Count.ToString(), true),
    ];

    private static IEnumerable<SimStatusRow> BuildSystemsRows(AircraftState? state) =>
    (SimStatusRow[])[
        Row("FUEL", SimStatusProjector.SystemsFacetSummary(state, "Fuel"), state?.Systems is not null),
        Row("ELECTRICAL", SimStatusProjector.SystemsFacetSummary(state, "Electrical"), state?.Systems is not null),
        Row("HYDRAULICS", SimStatusProjector.SystemsFacetSummary(state, "Hydraulics"), state?.Systems is not null),
        Row("GEAR", SimStatusProjector.SystemsFacetSummary(state, "Gear"), state?.Systems is not null),
        Row("AUTOPILOT", SimStatusProjector.SystemsFacetSummary(state, "Autopilot"), state?.Systems is not null),
        Row("RADIOS", SimStatusProjector.SystemsFacetSummary(state, "Radios"), state?.Systems is not null),
        Row("LIGHTING", SimStatusProjector.SystemsFacetSummary(state, "Lighting"), state?.Systems is not null),
        Row("GROUND OPS", SimStatusProjector.SystemsFacetSummary(state, "Ground"), state?.Systems is not null),
        Row("ENVIRONMENT", SimStatusProjector.SystemsFacetSummary(state, "Environment"), true),
    ];

    private IEnumerable<SimStatusRow> BuildBagProbeRows(TelemetryBagProbeSnapshot? probe)
    {
        if (probe is null)
        {
            return
            (SimStatusRow[])[
                Row("PROBE", "Unavailable (Fake / no session)", false),
                Row("DUMP PATH", _lastDumpPath ?? TelemetryDisplay.Placeholder, _lastDumpPath is not null),
                Row("DUMP ERR", _lastDumpError ?? TelemetryDisplay.Placeholder, _lastDumpError is not null),
            ];
        }

        var rows = new List<SimStatusRow>
        {
            Row("⚠ TEMP 016.7.1A", "diagnostic probe — remove after triage", true),
            Row("HasRealtimeCache", probe.HasRealtimeCache ? "true" : "false", true),
            Row("ResidualScheduled", probe.ResidualCatalogScheduled ? "true" : "false", true),
            Row("ResidualRunning", probe.ResidualCatalogRunning ? "true" : "false", true),
            Row("LastResidualUtc", probe.LastResidualCatalogUtc?.ToString("HH:mm:ss.fff") ?? "null",
                probe.LastResidualCatalogUtc is not null),
            Row("ResidualKicks", probe.ResidualKickCount.ToString(), true),
            Row("ResidualFault", probe.LastResidualCatalogFault ?? "none",
                probe.LastResidualCatalogFault is not null),
            Row("TriageHint", probe.TriageHint, true),
            Row("BagKeys total", probe.TotalBagKeys.ToString(), true),
            Row("engines.*", probe.EnginesPrefixCount.ToString(), probe.EnginesPrefixCount > 0),
            Row("controls.*", probe.ControlsPrefixCount.ToString(), probe.ControlsPrefixCount > 0),
            Row("weather.*", probe.WeatherPrefixCount.ToString(), probe.WeatherPrefixCount > 0),
            Row("fuel.*", probe.FuelPrefixCount.ToString(), probe.FuelPrefixCount > 0),
            Row("electrical.*", probe.ElectricalPrefixCount.ToString(), probe.ElectricalPrefixCount > 0),
            Row("gear.*", probe.GearPrefixCount.ToString(), probe.GearPrefixCount > 0),
            Row("systems.*", probe.SystemsPrefixCount.ToString(), probe.SystemsPrefixCount > 0),
            Row("DUMP PATH", _lastDumpPath ?? TelemetryDisplay.Placeholder, _lastDumpPath is not null),
            Row("DUMP ERR", _lastDumpError ?? TelemetryDisplay.Placeholder, _lastDumpError is not null),
        };

        foreach (var eng in probe.EngineKeysSample.Take(16))
        {
            var age = eng.AgeSeconds is { } a
                ? a.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture) + "s"
                : "-";
            var text = $"{eng.Quality} · age={age} · {eng.ValuePreview ?? "-"}";
            if (!string.IsNullOrWhiteSpace(eng.Fault))
            {
                text += $" · {eng.Fault}";
            }

            rows.Add(Row(eng.Key, text, eng.Quality == "Present"));
        }

        return rows;
    }

    private void DumpTelemetryBagOnce()
    {
        _lastDumpError = null;
        try
        {
            if (_bagProbe is null)
            {
                _lastDumpError = "ITelemetryBagProbe not registered (Fake telemetry?)";
                _runtimeLog?.Append("BagProbe", "Warning", _lastDumpError);
                return;
            }

            var path = _bagProbe.DumpTelemetryBag();
            if (string.IsNullOrWhiteSpace(path))
            {
                _lastDumpError = "Dump returned null (session not connected?)";
                _runtimeLog?.Append("BagProbe", "Warning", _lastDumpError);
                return;
            }

            _lastDumpPath = path;
            _runtimeLog?.Append("BagProbe", "Info", $"DUMP TELEMETRY BAG → {path}");
        }
        catch (Exception ex)
        {
            _lastDumpError = ex.Message;
            _runtimeLog?.Append("BagProbe", "Error", $"DUMP failed: {ex.Message}");
        }
    }

    private void MaybeLogBagProbeOnce(TelemetryBagProbeSnapshot? probe)
    {
        if (_bagProbeLoggedOnce || probe is null)
        {
            return;
        }

        if (_telemetry.ConnectionState is not SimulatorConnectionState.Connected
            and not SimulatorConnectionState.Degraded)
        {
            return;
        }

        _bagProbeLoggedOnce = true;
        var line =
            $"BAG-PROBE HasRealtimeCache={probe.HasRealtimeCache} " +
            $"ResidualScheduled={probe.ResidualCatalogScheduled} " +
            $"ResidualRunning={probe.ResidualCatalogRunning} " +
            $"LastResidualUtc={probe.LastResidualCatalogUtc?.ToString("O") ?? "null"} " +
            $"KickCount={probe.ResidualKickCount} " +
            $"BagKeys={probe.TotalBagKeys} " +
            $"engines={probe.EnginesPrefixCount} controls={probe.ControlsPrefixCount} " +
            $"weather={probe.WeatherPrefixCount} fuel={probe.FuelPrefixCount} " +
            $"electrical={probe.ElectricalPrefixCount} gear={probe.GearPrefixCount} " +
            $"systems={probe.SystemsPrefixCount} " +
            $"fault={probe.LastResidualCatalogFault ?? "none"} " +
            $"triage={probe.TriageHint}";
        _runtimeLog?.Append("BagProbe", "Info", line);
    }

    private void TrackAircraftChange(string title, string atc)
    {
        var titleKey = title == TelemetryDisplay.Placeholder ? null : title;
        var atcKey = atc == TelemetryDisplay.Placeholder ? null : atc;

        if (!_identitySeeded)
        {
            _previousTitle = titleKey;
            _previousAtcId = atcKey;
            _identitySeeded = true;
            AircraftChangedDetected = false;
            return;
        }

        if (SimStatusProjector.DetectAircraftChange(_previousTitle, _previousAtcId, titleKey, atcKey))
        {
            AircraftChangedDetected = true;
            _previousTitle = titleKey;
            _previousAtcId = atcKey;
        }
    }

    private static SimStatusRow Row(string label, string value, bool available) =>
        new(label, available ? value : TelemetryDisplay.Placeholder, available);

    private static string FormatCell(TelemetryValue<double>? cell, string format) =>
        cell is null ? TelemetryDisplay.Placeholder : TelemetryDisplay.Format(cell.Value, format);

    private static string FormatBool(TelemetryValue<bool>? cell) =>
        cell is null
            ? TelemetryDisplay.Placeholder
            : TelemetryDisplay.Format(cell.Value, "ON", "OFF");

    private static string FormatIdentity(TelemetryValue<string>? primary, TelemetryValue<string>? fallback)
    {
        if (primary is { HasValue: true })
        {
            var text = TelemetryDisplay.Format(primary.Value);
            if (text != TelemetryDisplay.Placeholder)
            {
                return text;
            }
        }

        return fallback is null
            ? TelemetryDisplay.Placeholder
            : TelemetryDisplay.Format(fallback.Value);
    }

    private static string CadenceHint(SimVarFunctionalGroup group) =>
        group switch
        {
            SimVarFunctionalGroup.FlightDynamics or SimVarFunctionalGroup.FlightControls => "Realtime / Fast",
            SimVarFunctionalGroup.Engines or SimVarFunctionalGroup.Instruments => "Fast",
            SimVarFunctionalGroup.Fuel or SimVarFunctionalGroup.Electrical
                or SimVarFunctionalGroup.GearBrakes or SimVarFunctionalGroup.Autopilot
                or SimVarFunctionalGroup.Radios => "Normal",
            SimVarFunctionalGroup.AircraftIdentityConfiguration
                or SimVarFunctionalGroup.WeightPayloadCg => "OnAircraftChanged",
            SimVarFunctionalGroup.SimulatorStateSession => "Slow / OnAircraftChanged",
            _ => "Mixed / Slow",
        };

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _subscription.Dispose();
        _telemetry.HealthChanged -= OnHealthChanged;
        _availability.Changed -= OnAvailabilityChanged;
        _navigation.PageActionInvoked -= OnPageActionInvoked;
        _navigation.ContextualActions.Unregister(this);
    }
}

/// <summary>One INFO / SIM STATUS readout row.</summary>
public sealed record SimStatusRow(string Label, string ValueText, bool IsAvailable);
