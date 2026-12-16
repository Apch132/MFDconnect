using System.Diagnostics;
using MFDConnect.Shared.Models.Telemetry;
using SimConnect.NET;

namespace MFDConnect.SimConnect;

/// <summary>
/// Abstraction over the SimConnect.NET recurring struct subscription primitive
/// (<c>client.SimVars.Subscribe&lt;T&gt;</c>). Introduced by 016.3H so the event-driven HUD
/// provider is unit-testable with a fake event-driven SimConnect (no MSFS, no native DLL).
/// </summary>
internal interface IHudPushSubscriber
{
    /// <summary>
    /// Starts a recurring, server-pushed SimVar subscription for the aggregated struct
    /// <typeparamref name="T"/> and returns a disposable handle. Disposing the handle stops
    /// the delivery (the wrapper issues <c>PERIOD_NEVER</c> internally).
    /// </summary>
    IDisposable Subscribe<T>(SimConnectPeriod period, Action<T> onValue)
        where T : struct;
}

/// <summary>
/// Real subscriber bound to a live <see cref="SimConnectClient"/>. Each call performs, once,
/// the official push sequence (AddToDataDefinition → RegisterDataDefineStruct →
/// RequestDataOnSimObject with a recurring period) and routes every <c>SIMOBJECT_DATA</c>
/// packet to <paramref name="onValue"/> on the library dispatch thread.
/// </summary>
internal sealed class SimVarManagerPushSubscriber : IHudPushSubscriber
{
    /// <summary>SIMCONNECT_OBJECT_ID_USER — the player aircraft.</summary>
    public const uint UserObjectId = 0u;

    private readonly SimConnectClient _client;

    public SimVarManagerPushSubscriber(SimConnectClient client)
        => _client = client ?? throw new ArgumentNullException(nameof(client));

    public IDisposable Subscribe<T>(SimConnectPeriod period, Action<T> onValue)
        where T : struct
    {
        ArgumentNullException.ThrowIfNull(onValue);
        return _client.SimVars.Subscribe(period, onValue, UserObjectId, CancellationToken.None);
    }
}

/// <summary>
/// Event-driven HUD provider (016.3H). Replaces the 016.3F/G <c>GetAsync&lt;TStruct&gt;</c>
/// polling loop with three independent, latest-wins push subscriptions:
/// <list type="bullet">
///   <item>Realtime — <see cref="SimConnectPeriod.VisualFrame"/> (attitude / speed / ALT / AOA / G / lat-lon);</item>
///   <item>Fast — <see cref="SimConnectPeriod.VisualFrame"/> (GS / Mach / AGL / pressure alt);</item>
///   <item>Environment — <see cref="SimConnectPeriod.Second"/> (wind / OAT / QNH / LT / Z).</item>
/// </list>
/// Realtime can publish alone; a missing Fast or Environment frame never clears the last
/// known state, returns null, or freezes the HUD. The consumer reads the latest snapshot
/// non-blocking; each subscription overwrites its own single slot (latest-wins).
/// </summary>
internal sealed class SimConnectHudPushProvider
{
    // --- Periods (documented + asserted by the 016.3H contract tests) ---
    public const SimConnectPeriod RealtimePeriod = SimConnectPeriod.VisualFrame;
    public const SimConnectPeriod FastPeriod = SimConnectPeriod.VisualFrame;
    public const SimConnectPeriod EnvironmentPeriod = SimConnectPeriod.Second;

    /// <summary>
    /// Documented Fast throttling target. The managed <c>Subscribe&lt;T&gt;</c> overload of
    /// SimConnect.NET 0.2.1 does not expose the native <c>interval</c> argument, so Fast is
    /// delivered per visual frame and decoupled downstream by the latest-wins consumer that
    /// samples at a fixed cadence. Kept as the design intent (≈4 frames ⇒ ~15-20 Hz @ 80 FPS).
    /// </summary>
    public const uint FastIntervalFramesTarget = 4;

    /// <summary>Realtime freshness alert threshold while Connected (016.3H §10).</summary>
    public static readonly TimeSpan RealtimeStaleThreshold = TimeSpan.FromMilliseconds(250);

    private readonly object _gate = new();
    private readonly Stopwatch _clock = Stopwatch.StartNew();
    private readonly HudBlockRxMetrics _realtimeRx = new("Realtime");
    private readonly HudBlockRxMetrics _fastRx = new("Fast");
    private readonly HudBlockRxMetrics _environmentRx = new("Environment");

    private IDisposable? _realtimeSub;
    private IDisposable? _fastSub;
    private IDisposable? _environmentSub;

    private HudRealtimeBlock? _realtime;
    private HudFastBlock? _fast;
    private HudEnvironmentBlock? _environment;

    private DateTimeOffset _rtUtc, _ftUtc, _evUtc;
    private double _realtimeStampMs = -1;
    private double _fastStampMs = -1;
    private double _environmentStampMs = -1;

    private bool _realtimeDirty;
    private bool _fastDirty;
    private bool _environmentDirty;

    private string? _lastFault;
    internal Action<string, string, string?>? Trace { get; set; }
    private int _started;

    public bool IsStarted => Volatile.Read(ref _started) == 1;

    public string? LastFault
    {
        get { lock (_gate) { return _lastFault; } }
    }

    /// <summary>Total SimConnect exceptions surfaced across the three subscriptions.</summary>
    public long SimConnectExceptionCount =>
        _realtimeRx.ExceptionCount + _fastRx.ExceptionCount + _environmentRx.ExceptionCount;

    /// <summary>
    /// Starts the three push subscriptions once. Idempotent: a second call while already
    /// started is a no-op. Subscribe failures are recorded but never abort the session —
    /// the pull/foundation fallback in <see cref="SimConnectNetSession"/> keeps the HUD alive.
    /// </summary>
    public void Start(IHudPushSubscriber subscriber)
    {
        ArgumentNullException.ThrowIfNull(subscriber);
        if (Interlocked.Exchange(ref _started, 1) == 1)
        {
            return;
        }

        var observer = Trace;
        try
        {
            Trace?.Invoke("Realtime", "attempt", null);
            _realtimeSub = subscriber.Subscribe<HudRealtimeBlock>(RealtimePeriod, value => OnRealtime(value, observer));
            Trace?.Invoke("Realtime", "registered", null);
        }
        catch (Exception ex)
        {
            Trace?.Invoke("Realtime", "subscribe_error", ex.ToString());
            _realtimeRx.RecordException(TelemetryFaultFormatter.FormatException(ex, "Hud.Realtime.Subscribe"));
            RecordFault("Hud.Realtime.Subscribe", ex);
            // Keep _started=1 so we don't retry Start in a loop; pull fallback covers Realtime.
        }

        try
        {
            Trace?.Invoke("Fast", "attempt", null);
            _fastSub = subscriber.Subscribe<HudFastBlock>(FastPeriod, value => OnFast(value, observer));
            Trace?.Invoke("Fast", "registered", null);
        }
        catch (Exception ex)
        {
            Trace?.Invoke("Fast", "subscribe_error", ex.ToString());
            _fastRx.RecordException(TelemetryFaultFormatter.FormatException(ex, "Hud.Fast.Subscribe"));
            RecordFault("Hud.Fast.Subscribe", ex);
        }

        try
        {
            Trace?.Invoke("Environment", "attempt", null);
            _environmentSub = subscriber.Subscribe<HudEnvironmentBlock>(EnvironmentPeriod, value => OnEnvironment(value, observer));
            Trace?.Invoke("Environment", "registered", null);
        }
        catch (Exception ex)
        {
            Trace?.Invoke("Environment", "subscribe_error", ex.ToString());
            _environmentRx.RecordException(TelemetryFaultFormatter.FormatException(ex, "Hud.Environment.Subscribe"));
            RecordFault("Hud.Environment.Subscribe", ex);
        }
    }

    /// <summary>True once at least one acceptable Realtime push frame has been cached.</summary>
    public bool HasRealtimeCache
    {
        get { lock (_gate) { return _realtime is not null; } }
    }

    public long RealtimeRxCount => _realtimeRx.Count;

    private void OnRealtime(HudRealtimeBlock value, Action<string, string, string?>? observer)
    {
        if (!IsAcceptableRealtime(value))
        {
            _realtimeRx.RecordInvalid();
            observer?.Invoke("Realtime", "rejected", null);
            return;
        }

        var nowMs = _clock.Elapsed.TotalMilliseconds;
        lock (_gate)
        {
            if (_realtimeDirty)
            {
                _realtimeRx.RecordDropped();
            }

            _realtime = value;
            _realtimeStampMs = nowMs;
            _rtUtc = DateTimeOffset.UtcNow;
            _realtimeDirty = true;
        }

        _realtimeRx.RecordRx(nowMs);
        observer?.Invoke("Realtime", "accepted", null);
    }

    private void OnFast(HudFastBlock value, Action<string, string, string?>? observer)
    {
        var nowMs = _clock.Elapsed.TotalMilliseconds;
        lock (_gate)
        {
            if (_fastDirty)
            {
                _fastRx.RecordDropped();
            }

            _fast = value;
            _fastStampMs = nowMs;
            _ftUtc = DateTimeOffset.UtcNow;
            _fastDirty = true;
        }

        _fastRx.RecordRx(nowMs);
        observer?.Invoke("Fast", "accepted", null);
    }

    private void OnEnvironment(HudEnvironmentBlock value, Action<string, string, string?>? observer)
    {
        var nowMs = _clock.Elapsed.TotalMilliseconds;
        lock (_gate)
        {
            if (_environmentDirty)
            {
                _environmentRx.RecordDropped();
            }

            _environment = value;
            _environmentStampMs = nowMs;
            _evUtc = DateTimeOffset.UtcNow;
            _environmentDirty = true;
        }

        _environmentRx.RecordRx(nowMs);
        observer?.Invoke("Environment", "accepted", null);
    }

    /// <summary>
    /// Non-blocking latest-wins projection consumed by the sample loop. Rejects missing and expired Realtime frames. Fast / Environment are optional and
    /// nullable; their absence never suppresses Realtime.
    /// </summary>
    public HudGroupReadResult? TryComposeLatest(DateTimeOffset utcNow)
    {
        HudRealtimeBlock? rt;
        HudFastBlock? ft;
        HudEnvironmentBlock? ev;
        DateTimeOffset rtUtc, ftUtc, evUtc;
        lock (_gate)
        {
            var now = _clock.Elapsed.TotalMilliseconds;
            rt = now - _realtimeStampMs <= RealtimeStaleThreshold.TotalMilliseconds ? _realtime : null;
            ft = now - _fastStampMs <= 500 ? _fast : null;
            ev = now - _environmentStampMs <= 3000 ? _environment : null;
            (rtUtc, ftUtc, evUtc) = (_rtUtc, _ftUtc, _evUtc);
            _realtimeDirty = false;
            _fastDirty = false;
            _environmentDirty = false;
        }

        if (rt is null)
        {
            return null;
        }

        var r = rt.Value;
        var hasFast = ft is { } f0
            && (double.IsFinite(f0.GroundSpeedKnots)
                || double.IsFinite(f0.Mach)
                || double.IsFinite(f0.AltitudeAboveGroundFeet)
                || double.IsFinite(f0.RadioHeightFeet)
                || double.IsFinite(f0.PressureAltitudeFeet));
        var fast = hasFast ? ft : null;

        var hasAoa = double.IsFinite(r.AngleOfAttackDegrees);
        var hasWind = ev is { } e0
            && double.IsFinite(e0.WindVelocityKnots)
            && double.IsFinite(e0.WindDirectionDegreesTrue);
        var hasOat = ev is { AmbientTemperatureCelsius: var oat } && double.IsFinite(oat);
        var hasLocal = ev is { LocalTimeSeconds: var lt } && double.IsFinite(lt);
        var hasZulu = ev is { ZuluTimeSeconds: var zt } && double.IsFinite(zt);

        var ftv = fast ?? default;
        var agl = fast is not null && double.IsFinite(ftv.AltitudeAboveGroundFeet)
            ? ftv.AltitudeAboveGroundFeet
            : (fast is not null && double.IsFinite(ftv.RadioHeightFeet) ? ftv.RadioHeightFeet : double.NaN);
        var groundSpeed = fast is not null && double.IsFinite(ftv.GroundSpeedKnots)
            ? ftv.GroundSpeedKnots
            : double.NaN;

        var foundation = new SimConnectAircraftFoundationReader.FoundationSample(
            LatitudeDegrees: r.LatitudeDegrees,
            LongitudeDegrees: r.LongitudeDegrees,
            AltitudeFeet: r.AltitudeFeet,
            AltitudeAboveGroundFeet: agl,
            PitchDegrees: r.PitchDegrees,
            BankDegrees: r.BankDegrees,
            HeadingTrueDegrees: r.HeadingTrueDegrees,
            HeadingMagneticDegrees: r.HeadingMagneticDegrees,
            IndicatedAirspeedKnots: r.IndicatedAirspeedKnots,
            TrueAirspeedKnots: r.TrueAirspeedKnots,
            GroundSpeedKnots: groundSpeed,
            VerticalSpeedFeetPerMinute: r.VerticalSpeedFeetPerMinute,
            OnGround: null);

        return new HudGroupReadResult(
            Foundation: foundation,
            Realtime: r,
            Fast: fast,
            Environment: ev,
            RoundTrips: 0,
            CycleMilliseconds: 0,
            HasAoa: hasAoa,
            HasWind: hasWind,
            HasOat: hasOat,
            HasLocal: hasLocal,
            HasZulu: hasZulu,
            UsedMinimalRealtime: false, ReceivedUtc: rtUtc, FastUtc: ftUtc, EnvironmentUtc: evUtc);
    }

    /// <summary>Diagnostic snapshot of per-block Rx health (016.3H §10).</summary>
    public SimConnectHudPushSnapshot Snapshot(DateTimeOffset utcNow)
    {
        var nowMs = _clock.Elapsed.TotalMilliseconds;
        var realtime = _realtimeRx.Snapshot(nowMs);
        var fast = _fastRx.Snapshot(nowMs);
        var environment = _environmentRx.Snapshot(nowMs);
        var stale = realtime.RxCount > 0 && realtime.LastRxAgeMs > RealtimeStaleThreshold.TotalMilliseconds;
        return new SimConnectHudPushSnapshot(
            Realtime: realtime,
            Fast: fast,
            Environment: environment,
            RealtimeStale: stale,
            LastFault: LastFault);
    }

    /// <summary>Stops the subscriptions (Dispose ⇒ PERIOD_NEVER) and clears the caches.</summary>
    public void Stop()
    {
        Interlocked.Exchange(ref _started, 0);
        DisposeSubscription(ref _realtimeSub);
        DisposeSubscription(ref _fastSub);
        DisposeSubscription(ref _environmentSub);

        lock (_gate)
        {
            _realtime = null;
            _fast = null;
            _environment = null;
            _realtimeStampMs = -1;
            _fastStampMs = -1;
            _environmentStampMs = -1;
            _realtimeDirty = false;
            _fastDirty = false;
            _environmentDirty = false;
        }
    }

    /// <summary>Full reset for a fresh connection generation (clears metrics + faults).</summary>
    public void Reset()
    {
        Stop();
        _realtimeRx.Reset();
        _fastRx.Reset();
        _environmentRx.Reset();
        lock (_gate)
        {
            _lastFault = null;
        }
    }

    private void DisposeSubscription(ref IDisposable? subscription)
    {
        var local = subscription;
        subscription = null;
        if (local is null)
        {
            return;
        }

        try
        {
            local.Dispose();
        }
        catch (Exception ex)
        {
            RecordFault("Hud.Subscription.Dispose", ex);
        }
    }

    private void RecordFault(string label, Exception ex)
    {
        var formatted = TelemetryFaultFormatter.FormatException(ex, label);
        lock (_gate)
        {
            _lastFault = formatted;
        }
    }

    /// <summary>
    /// Accepts a Realtime payload when at least one primary flight instrument is finite.
    /// Rejects only fully uninitialised packets (all NaN) without discarding the last good frame.
    /// Softened in 016.3I — requiring every field (incl. PLANE ALTITUDE) caused blackouts when
    /// a single SimVar marshalled as NaN.
    /// </summary>
    private static bool IsAcceptableRealtime(HudRealtimeBlock v) =>
        double.IsFinite(v.HeadingTrueDegrees)
        || double.IsFinite(v.IndicatedAirspeedKnots)
        || double.IsFinite(v.IndicatedAltitudeFeet)
        || double.IsFinite(v.AltitudeFeet)
        || double.IsFinite(v.PitchDegrees)
        || double.IsFinite(v.BankDegrees);
}

/// <summary>Per-block Rx counters for the event-driven HUD provider (016.3H §10).</summary>
internal sealed class HudBlockRxMetrics
{
    private readonly object _gate = new();
    private readonly Queue<double> _interArrivalMs = new();
    private readonly string _name;
    private long _rxCount;
    private long _invalidPayloadCount;
    private long _droppedByMailbox;
    private long _exceptionCount;
    private double _firstRxMs = -1;
    private double _lastRxMs = -1;
    private double _prevRxMs = -1;
    private double _maxInterArrivalMs;
    private string? _lastFault;

    public HudBlockRxMetrics(string name) => _name = name;

    public long Count { get { lock (_gate) { return _rxCount; } } }
    public long ExceptionCount { get { lock (_gate) { return _exceptionCount; } } }

    public void RecordRx(double nowMs)
    {
        lock (_gate)
        {
            _rxCount++;
            if (_firstRxMs < 0)
            {
                _firstRxMs = nowMs;
            }

            if (_prevRxMs >= 0)
            {
                var gap = nowMs - _prevRxMs;
                _interArrivalMs.Enqueue(gap);
                while (_interArrivalMs.Count > 128)
                {
                    _interArrivalMs.Dequeue();
                }

                if (gap > _maxInterArrivalMs)
                {
                    _maxInterArrivalMs = gap;
                }
            }

            _prevRxMs = nowMs;
            _lastRxMs = nowMs;
        }
    }

    public void RecordInvalid()
    {
        lock (_gate)
        {
            _invalidPayloadCount++;
        }
    }

    public void RecordDropped()
    {
        lock (_gate)
        {
            _droppedByMailbox++;
        }
    }

    public void RecordException(string fault)
    {
        lock (_gate)
        {
            _exceptionCount++;
            _lastFault = fault;
        }
    }

    public HudBlockRxSnapshot Snapshot(double nowMs)
    {
        lock (_gate)
        {
            var ordered = _interArrivalMs.OrderBy(x => x).ToArray();
            double p50 = 0;
            double p95 = 0;
            if (ordered.Length > 0)
            {
                p50 = ordered[ordered.Length / 2];
                p95 = ordered[Math.Min(ordered.Length - 1, (int)(ordered.Length * 0.95))];
            }

            var ageMs = _lastRxMs < 0 ? double.PositiveInfinity : Math.Max(0, nowMs - _lastRxMs);
            double perSecond = 0;
            if (_rxCount > 1 && _firstRxMs >= 0 && _lastRxMs > _firstRxMs)
            {
                perSecond = (_rxCount - 1) / ((_lastRxMs - _firstRxMs) / 1000.0);
            }

            return new HudBlockRxSnapshot(
                Name: _name,
                RxCount: _rxCount,
                RxPerSecond: perSecond,
                LastRxAgeMs: ageMs,
                InterArrivalP50Ms: p50,
                InterArrivalP95Ms: p95,
                InterArrivalMaxMs: _maxInterArrivalMs,
                DroppedByMailbox: _droppedByMailbox,
                InvalidPayloadCount: _invalidPayloadCount,
                SimConnectExceptionCount: _exceptionCount,
                LastFault: _lastFault);
        }
    }

    public void Reset()
    {
        lock (_gate)
        {
            _interArrivalMs.Clear();
            _rxCount = 0;
            _invalidPayloadCount = 0;
            _droppedByMailbox = 0;
            _exceptionCount = 0;
            _firstRxMs = -1;
            _lastRxMs = -1;
            _prevRxMs = -1;
            _maxInterArrivalMs = 0;
            _lastFault = null;
        }
    }
}

internal sealed record HudBlockRxSnapshot(
    string Name,
    long RxCount,
    double RxPerSecond,
    double LastRxAgeMs,
    double InterArrivalP50Ms,
    double InterArrivalP95Ms,
    double InterArrivalMaxMs,
    long DroppedByMailbox,
    long InvalidPayloadCount,
    long SimConnectExceptionCount,
    string? LastFault);

internal sealed record SimConnectHudPushSnapshot(
    HudBlockRxSnapshot Realtime,
    HudBlockRxSnapshot Fast,
    HudBlockRxSnapshot Environment,
    bool RealtimeStale,
    string? LastFault);
