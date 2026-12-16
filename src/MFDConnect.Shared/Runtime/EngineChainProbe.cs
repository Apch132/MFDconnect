using System.Globalization;
using System.Text;

namespace MFDConnect.Shared.Runtime;

/// <summary>
/// TEMPORARY (016.7.1C) end-to-end ENGINE chain probe. Not part of the final ENGINE UI.
/// <para>
/// Every stage of the chain writes here so a field diagnosis can distinguish
/// "no SimConnect data" from "empty bag", "empty projection", "empty presentation",
/// "view-model not refreshed" and "renderer stopped" without looking at pixels.
/// </para>
/// <para>
/// Process-wide singleton because the chain crosses SimConnect / Core / UI assemblies and
/// there is no shared per-session scope between them.
/// </para>
/// </summary>
public sealed class EngineChainProbe
{
    /// <summary>Rate windows are averaged over this span.</summary>
    private static readonly TimeSpan RateWindow = TimeSpan.FromSeconds(4);

    private readonly object _gate = new();
    private readonly RateCounter _collection = new();
    private readonly RateCounter _projection = new();
    private readonly RateCounter _presentation = new();
    private readonly RateCounter _viewModel = new();

    public static EngineChainProbe Current { get; } = new();

    // ---- Stage 1: SimConnect engine collection -------------------------------------------------

    /// <summary>Number of <c>engines.*</c> keys currently present in the value bag.</summary>
    public int BagEngineKeyCount { get; private set; }

    /// <summary>Total keys in the value bag (all functional groups).</summary>
    public int BagTotalKeyCount { get; private set; }

    /// <summary>Last time an engine collection cycle completed without fault.</summary>
    public DateTimeOffset? LastCollectionUtc { get; private set; }

    /// <summary>Last engine collection fault text, if any.</summary>
    public string? LastCollectionError { get; private set; }

    /// <summary>True when HUD push realtime is alive (full residual), false when pull-only.</summary>
    public bool? PushRealtimeAlive { get; private set; }

    /// <summary>Age of the freshest <c>engines.*</c> bag entry at the last projection.</summary>
    public TimeSpan? FreshestEngineValueAge { get; private set; }

    /// <summary>Age of the oldest <c>engines.*</c> bag entry at the last projection.</summary>
    public TimeSpan? OldestEngineValueAge { get; private set; }

    // ---- Stage 2: raw projected values (channel 1) ---------------------------------------------

    public double? RawN1 { get; private set; }

    public double? RawN2 { get; private set; }

    public double? RawEgtRankine { get; private set; }

    public double? RawThrottleNormalized { get; private set; }

    public bool? RawAfterburner { get; private set; }

    public double? RawTorquePercent { get; private set; }

    public double? RawIttRankine { get; private set; }

    public double? RawRpm { get; private set; }

    public double? RawPropRpm { get; private set; }

    public double? RawManifoldPressureInHg { get; private set; }

    public double? RawRotorRpmPct { get; private set; }

    public int? RawEngineCount { get; private set; }

    public int? RawEngineType { get; private set; }

    /// <summary>Projected channel count published to AircraftState (0 = empty projection).</summary>
    public int ProjectedChannelCount { get; private set; }

    // ---- Stage 3/4: presentation + view model --------------------------------------------------

    public string DetectedFamily { get; private set; } = "—";

    public int ActiveEngineIndex { get; private set; }

    public int PresentationPropulsiveCount { get; private set; }

    /// <summary>False when the projector produced no active engine detail.</summary>
    public bool PresentationHasActiveDetail { get; private set; }

    public string PresentationStatus { get; private set; } = "—";

    public DateTimeOffset? LastViewModelRefreshUtc { get; private set; }

    // ---- Rates --------------------------------------------------------------------------------

    /// <summary>Engine collection cycles per second (SimConnect side).</summary>
    public double CollectionHz => _collection.Hz;

    /// <summary>Engine projections per second (bag → AircraftState side).</summary>
    public double ProjectionHz => _projection.Hz;

    /// <summary>EnginePresentation publications per second.</summary>
    public double PresentationHz => _presentation.Hz;

    /// <summary>View-model refreshes per second.</summary>
    public double ViewModelHz => _viewModel.Hz;

    /// <summary>
    /// Records a completed engine collection cycle. Called once per real collection cycle, which
    /// is what <see cref="CollectionHz"/> must report — not once per telemetry sample.
    /// </summary>
    public void RecordCollectionCycle(DateTimeOffset at, string? fault)
    {
        lock (_gate)
        {
            _collection.Record(at);
            LastCollectionError = fault;
            if (fault is null)
            {
                LastCollectionUtc = at;
            }
        }
    }

    /// <summary>
    /// Records the state of the value bag as observed on the sample path. Cheap and rate-free:
    /// it answers "are there engine keys at all, and how old are they".
    /// </summary>
    public void RecordBagState(int bagEngineKeys, int bagTotalKeys, bool pushRealtimeAlive)
    {
        lock (_gate)
        {
            BagEngineKeyCount = bagEngineKeys;
            BagTotalKeyCount = bagTotalKeys;
            PushRealtimeAlive = pushRealtimeAlive;
        }
    }

    /// <summary>
    /// Records the raw values that <c>ProjectEnginesFromBag</c> just read for channel 1.
    /// NaN is normalised to null so "absent" and "zero" stay distinguishable.
    /// </summary>
    public void RecordProjection(
        DateTimeOffset at,
        int? engineCount,
        int? engineType,
        int projectedChannels,
        double n1,
        double n2,
        double egtRankine,
        double throttleNormalized,
        bool? afterburner,
        double torquePercent,
        double ittRankine,
        double rpm,
        double propRpm,
        double manifoldPressureInHg,
        double rotorRpmPct,
        TimeSpan? freshestEngineValueAge,
        TimeSpan? oldestEngineValueAge)
    {
        lock (_gate)
        {
            _projection.Record(at);
            RawEngineCount = engineCount;
            RawEngineType = engineType;
            ProjectedChannelCount = projectedChannels;
            RawN1 = Finite(n1);
            RawN2 = Finite(n2);
            RawEgtRankine = Finite(egtRankine);
            RawThrottleNormalized = Finite(throttleNormalized);
            RawAfterburner = afterburner;
            RawTorquePercent = Finite(torquePercent);
            RawIttRankine = Finite(ittRankine);
            RawRpm = Finite(rpm);
            RawPropRpm = Finite(propRpm);
            RawManifoldPressureInHg = Finite(manifoldPressureInHg);
            RawRotorRpmPct = Finite(rotorRpmPct);
            FreshestEngineValueAge = freshestEngineValueAge;
            OldestEngineValueAge = oldestEngineValueAge;
        }
    }

    /// <summary>Records an ENGINE presentation publication (Core projector output).</summary>
    public void RecordPresentation(
        DateTimeOffset at,
        string family,
        int propulsiveCount,
        int activeEngineIndex,
        bool hasActiveDetail,
        string status)
    {
        lock (_gate)
        {
            _presentation.Record(at);
            DetectedFamily = family;
            PresentationPropulsiveCount = propulsiveCount;
            ActiveEngineIndex = activeEngineIndex;
            PresentationHasActiveDetail = hasActiveDetail;
            PresentationStatus = status;
        }
    }

    /// <summary>Records an ENGINE view-model refresh (UI thread).</summary>
    public void RecordViewModelRefresh(DateTimeOffset at)
    {
        lock (_gate)
        {
            _viewModel.Record(at);
            LastViewModelRefreshUtc = at;
        }
    }

    /// <summary>
    /// Single classification of where the chain is broken, so the diagnosis never
    /// depends on the appearance of the UI.
    /// </summary>
    public EngineChainStage BreakStage
    {
        get
        {
            lock (_gate)
            {
                if (_collection.Hz <= 0 && LastCollectionUtc is null)
                {
                    return EngineChainStage.NoSimConnectData;
                }

                if (BagEngineKeyCount <= 0)
                {
                    return EngineChainStage.EmptyBag;
                }

                if (ProjectedChannelCount <= 0)
                {
                    return EngineChainStage.EmptyProjection;
                }

                if (!PresentationHasActiveDetail)
                {
                    return EngineChainStage.EmptyPresentation;
                }

                // Staleness is reported through LastViewModelRefreshUtc, not through the rate:
                // the rate window needs several seconds before it reads anything but zero.
                if (LastViewModelRefreshUtc is null)
                {
                    return EngineChainStage.ViewModelNotRefreshed;
                }

                return EngineChainStage.Healthy;
            }
        }
    }

    /// <summary>Compact one-line summary for logs.</summary>
    public string FormatSummary()
    {
        lock (_gate)
        {
            return string.Create(
                CultureInfo.InvariantCulture,
                $"ENGINE CHAIN · stage={BreakStage} · collect={_collection.Hz:0.0}Hz · proj={_projection.Hz:0.0}Hz · " +
                $"pres={_presentation.Hz:0.0}Hz · vm={_viewModel.Hz:0.0}Hz · engineKeys={BagEngineKeyCount}/{BagTotalKeyCount} · " +
                $"family={DetectedFamily} · channels={ProjectedChannelCount}");
        }
    }

    /// <summary>Multi-line report for the temporary on-page probe overlay and SIM STATUS.</summary>
    public IReadOnlyList<KeyValuePair<string, string>> FormatRows()
    {
        lock (_gate)
        {
            return
            [
                Row("STAGE", BreakStage.ToString()),
                Row("COLLECT", $"{_collection.Hz.ToString("0.0", CultureInfo.InvariantCulture)} Hz · last {Clock(LastCollectionUtc)}"),
                Row("BAG engines.*", $"{BagEngineKeyCount} / {BagTotalKeyCount} keys · push={Flag(PushRealtimeAlive)}"),
                Row("VALUE AGE", $"min {Age(FreshestEngineValueAge)} · max {Age(OldestEngineValueAge)}"),
                Row("PROJECTION", $"{_projection.Hz.ToString("0.0", CultureInfo.InvariantCulture)} Hz · channels={ProjectedChannelCount} · count={Num(RawEngineCount)} · type={Num(RawEngineType)}"),
                Row("RAW N1/N2", $"{Num(RawN1)} / {Num(RawN2)}"),
                Row("RAW EGT/ITT", $"{Num(RawEgtRankine)} / {Num(RawIttRankine)} °R"),
                Row("RAW THR/AB", $"{Num(RawThrottleNormalized)} / {Flag(RawAfterburner)}"),
                Row("RAW TRQ/RPM", $"{Num(RawTorquePercent)} / {Num(RawRpm)}"),
                Row("RAW PROP/MAP", $"{Num(RawPropRpm)} / {Num(RawManifoldPressureInHg)}"),
                Row("RAW ROTOR", Num(RawRotorRpmPct)),
                Row("PRESENTATION", $"{_presentation.Hz.ToString("0.0", CultureInfo.InvariantCulture)} Hz · {DetectedFamily} · n={PresentationPropulsiveCount} · active={ActiveEngineIndex} · detail={PresentationHasActiveDetail}"),
                Row("VIEW MODEL", $"{_viewModel.Hz.ToString("0.0", CultureInfo.InvariantCulture)} Hz · last {Clock(LastViewModelRefreshUtc)}"),
                Row("LAST ERROR", LastCollectionError ?? "none"),
            ];
        }
    }

    /// <summary>Full text dump (diagnostic probe result file).</summary>
    public string FormatDump()
    {
        var sb = new StringBuilder();
        sb.AppendLine("ENGINE CHAIN PROBE (016.7.1C, temporary)");
        sb.AppendLine(CultureInfo.InvariantCulture, $"captured: {DateTimeOffset.UtcNow:O}");
        foreach (var row in FormatRows())
        {
            sb.AppendLine(CultureInfo.InvariantCulture, $"{row.Key,-16} {row.Value}");
        }

        return sb.ToString();
    }

    /// <summary>Test seam — clears all recorded state.</summary>
    public void Reset()
    {
        lock (_gate)
        {
            _collection.Reset();
            _projection.Reset();
            _presentation.Reset();
            _viewModel.Reset();
            BagEngineKeyCount = 0;
            BagTotalKeyCount = 0;
            LastCollectionUtc = null;
            LastCollectionError = null;
            PushRealtimeAlive = null;
            FreshestEngineValueAge = null;
            OldestEngineValueAge = null;
            RawN1 = RawN2 = RawEgtRankine = RawThrottleNormalized = null;
            RawTorquePercent = RawIttRankine = RawRpm = RawPropRpm = null;
            RawManifoldPressureInHg = RawRotorRpmPct = null;
            RawAfterburner = null;
            RawEngineCount = RawEngineType = null;
            ProjectedChannelCount = 0;
            DetectedFamily = "—";
            ActiveEngineIndex = 0;
            PresentationPropulsiveCount = 0;
            PresentationHasActiveDetail = false;
            PresentationStatus = "—";
            LastViewModelRefreshUtc = null;
        }
    }

    private static KeyValuePair<string, string> Row(string key, string value) => new(key, value);

    private static double? Finite(double value) => double.IsFinite(value) ? value : null;

    private static string Num(double? value) =>
        value is { } v ? v.ToString("0.##", CultureInfo.InvariantCulture) : "—";

    private static string Num(int? value) =>
        value is { } v ? v.ToString(CultureInfo.InvariantCulture) : "—";

    private static string Flag(bool? value) => value is { } v ? (v ? "YES" : "NO") : "—";

    private static string Clock(DateTimeOffset? at) => at?.ToString("HH:mm:ss.fff") ?? "—";

    private static string Age(TimeSpan? age) =>
        age is { } a ? $"{a.TotalMilliseconds.ToString("0", CultureInfo.InvariantCulture)}ms" : "—";

    /// <summary>Sliding-window rate counter (no allocation per record).</summary>
    private sealed class RateCounter
    {
        private DateTimeOffset _windowStart;
        private int _count;
        private double _hz;

        public double Hz
        {
            get
            {
                // A stale window means the stage stopped producing — report 0, not the last rate.
                if (_windowStart != default
                    && DateTimeOffset.UtcNow - _windowStart > RateWindow + RateWindow)
                {
                    return 0;
                }

                return _hz;
            }
        }

        public void Record(DateTimeOffset at)
        {
            if (_windowStart == default)
            {
                _windowStart = at;
            }

            _count++;
            var elapsed = at - _windowStart;
            if (elapsed < RateWindow)
            {
                return;
            }

            _hz = _count / Math.Max(0.001, elapsed.TotalSeconds);
            _windowStart = at;
            _count = 0;
        }

        public void Reset()
        {
            _windowStart = default;
            _count = 0;
            _hz = 0;
        }
    }
}

/// <summary>Where the ENGINE chain currently stops (016.7.1C probe).</summary>
public enum EngineChainStage
{
    /// <summary>No SimConnect engine collection has ever completed.</summary>
    NoSimConnectData = 0,

    /// <summary>Collection runs but no <c>engines.*</c> key reached the value bag.</summary>
    EmptyBag = 1,

    /// <summary>Bag has engine keys but the projection published zero channels.</summary>
    EmptyProjection = 2,

    /// <summary>Channels exist but the presentation projector produced no active detail.</summary>
    EmptyPresentation = 3,

    /// <summary>Presentation exists but the view model never refreshed.</summary>
    ViewModelNotRefreshed = 4,

    /// <summary>Chain complete up to the view model.</summary>
    Healthy = 5,
}
