using System.Text;
using MFDConnect.Shared.Models.Telemetry;
using SimConnect.NET;

namespace MFDConnect.SimConnect;

/// <summary>
/// Pull fallback for HUD groups (016.3I / 016.3J). Used when event-driven push has not
/// delivered Realtime yet. Critical design (016.3J): the sample loop must <b>never</b> await
/// a long foundation refresh when a cache already exists — that blocked the loop for 1–3 s
/// per cycle and froze the HUD at ~0 FPS. Refresh runs in the background; callers compose
/// from the latest-wins cache immediately.
/// </summary>
internal sealed class SimConnectHudPullFallback
{
    public static readonly TimeSpan MotionPeriod = TimeSpan.FromMilliseconds(80);
    public static readonly TimeSpan SlowEnrichPeriod = TimeSpan.FromMilliseconds(500);
    public static readonly TimeSpan StructCooldown = TimeSpan.FromSeconds(30);

    private readonly object _gate = new();
    private DateTimeOffset _lastRealtimeUtc = DateTimeOffset.MinValue;
    private DateTimeOffset _lastFastUtc = DateTimeOffset.MinValue;
    private DateTimeOffset _lastEnvUtc = DateTimeOffset.MinValue;
    private DateTimeOffset _structsDisabledUntilUtc = DateTimeOffset.MinValue;
    private HudRealtimeBlock? _lastRealtime;
    private HudFastBlock? _lastFast;
    private HudEnvironmentBlock? _lastEnv;
    private bool _lastRealtimeFromFoundation;
    private DateTimeOffset _slowUtc;
    private string? _lastFault;
    private int _refreshBusy;
    private int _started;
    private CancellationTokenSource? _refreshCts;

    public string? LastFault
    {
        get { lock (_gate) { return _lastFault; } }
    }

    public bool HasCache
    {
        get { lock (_gate) { return _lastRealtime is not null; } }
    }

    public void Reset()
    {
        StopRefresh();
        lock (_gate)
        {
            _lastRealtimeUtc = DateTimeOffset.MinValue;
            _lastFastUtc = DateTimeOffset.MinValue;
            _lastEnvUtc = DateTimeOffset.MinValue;
            _structsDisabledUntilUtc = DateTimeOffset.MinValue;
            _lastRealtime = null;
            _lastFast = null;
            _lastEnv = null;
            _lastRealtimeFromFoundation = false;
            _slowUtc = default;
            _lastFault = null;
        }

        Volatile.Write(ref _refreshBusy, 0);
        Volatile.Write(ref _started, 0);
    }

    private Task _worker = Task.CompletedTask;
    public async Task DrainAsync()
    {
        StopRefresh();
        try { await _worker.ConfigureAwait(false); }
        catch (OperationCanceledException) { }
    }

    public void StopRefresh()
    {
        var cts = Interlocked.Exchange(ref _refreshCts, null);
        if (cts is null)
        {
            return;
        }

        try
        {
            cts.Cancel();
        }
        catch
        {
        }

        cts.Dispose();
        Volatile.Write(ref _started, 0);
    }

    /// <summary>
    /// Starts a background refresh loop once. Safe to call every sample — idempotent.
    /// </summary>
    public void EnsureRefreshing(
        SimConnectClient client,
        SimConnectPacketCorrelationRegistry? correlation,
        CancellationToken linkedToSession)
    {
        ArgumentNullException.ThrowIfNull(client);
        if (!_worker.IsCompleted || Interlocked.Exchange(ref _started, 1) == 1)
        {
            return;
        }

        var cts = CancellationTokenSource.CreateLinkedTokenSource(linkedToSession);
        var previous = Interlocked.Exchange(ref _refreshCts, cts);
        previous?.Dispose();

        var token = cts.Token;
        _worker = Task.Run(() => RefreshLoopAsync(client, correlation, token), token);
    }

    /// <summary>Non-blocking latest-wins compose from the pull cache. Null until bootstrap.</summary>
    public HudGroupReadResult? TryComposeLatest(DateTimeOffset utcNow)
    {
        HudRealtimeBlock? rt;
        HudFastBlock? ft;
        HudEnvironmentBlock? ev;
        bool usedMinimal;
        DateTimeOffset rtUtc, ftUtc, evUtc;
        lock (_gate)
        {
            (rtUtc, ftUtc, evUtc) = (_lastRealtimeUtc, _lastFastUtc, _lastEnvUtc);
            rt = utcNow - rtUtc <= TimeSpan.FromMilliseconds(250) ? _lastRealtime : null;
            ft = utcNow - ftUtc <= TimeSpan.FromSeconds(2) ? _lastFast : null;
            ev = utcNow - evUtc <= TimeSpan.FromSeconds(3) ? _lastEnv : null;
            usedMinimal = _lastRealtimeFromFoundation;
        }

        if (rt is null)
        {
            return null;
        }

        return Compose(rt.Value, ft, ev, usedMinimal, roundTrips: 0, cycleMs: 0)
            with { ReceivedUtc = rtUtc, FastUtc = ftUtc, EnvironmentUtc = evUtc };
    }

    /// <summary>
    /// Blocking bootstrap for the first sample only (no prior cache). Prefer
    /// <see cref="EnsureRefreshing"/> + <see cref="TryComposeLatest"/> afterwards.
    /// </summary>
    public async Task<HudGroupReadResult?> BootstrapAsync(
        SimConnectClient client,
        DateTimeOffset utcNow,
        CancellationToken cancellationToken,
        SimConnectPacketCorrelationRegistry? correlation = null)
    {
        if (HasCache)
        {
            return TryComposeLatest(utcNow);
        }

        // Motion-first bootstrap so the HUD paints in <1 s; slow enrich follows in background.
        await RefreshOnceAsync(client, utcNow, motionOnly: true, cancellationToken, correlation)
            .ConfigureAwait(false);
        return TryComposeLatest(utcNow);
    }

    private async Task RefreshLoopAsync(
        SimConnectClient client,
        SimConnectPacketCorrelationRegistry? correlation,
        CancellationToken cancellationToken)
    {
        while (!cancellationToken.IsCancellationRequested)
        {
            try
            {
                var at = DateTimeOffset.UtcNow;
                var motionDue = true;
                var slowDue = false;
                lock (_gate)
                {
                    motionDue = _lastRealtime is null || at - _lastRealtimeUtc >= MotionPeriod;
                    slowDue = _lastRealtime is null
                        || at - _lastFastUtc >= SlowEnrichPeriod
                        || at - _lastEnvUtc >= SlowEnrichPeriod;
                }

                if (motionDue || slowDue)
                {
                    await RefreshOnceAsync(
                            client,
                            at,
                            motionOnly: motionDue && !slowDue,
                            cancellationToken,
                            correlation)
                        .ConfigureAwait(false);
                }

                await Task.Delay(MotionPeriod, cancellationToken).ConfigureAwait(false);
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex)
            {
                lock (_gate) { _lastFault = ex.ToString(); }
                try
                {
                    await Task.Delay(TimeSpan.FromMilliseconds(200), cancellationToken)
                        .ConfigureAwait(false);
                }
                catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
                {
                    break;
                }
            }
        }
    }

    private async Task RefreshOnceAsync(
        SimConnectClient client,
        DateTimeOffset utcNow,
        bool motionOnly,
        CancellationToken cancellationToken,
        SimConnectPacketCorrelationRegistry? correlation)
    {
        if (Interlocked.Exchange(ref _refreshBusy, 1) == 1)
        {
            return;
        }

        try
        {
            var faults = new StringBuilder();
            var structsAllowed = utcNow >= VolatileStructsDisabledUntil();

            if (structsAllowed && !motionOnly)
            {
                var (fetchedRt, rtFault) = await TryGetStructAsync<HudRealtimeBlock>(
                        client, "Hud.Pull.Realtime", cancellationToken, correlation)
                    .ConfigureAwait(false);
                if (fetchedRt is not null)
                {
                    StoreRealtime(fetchedRt.Value, fromFoundation: false, DateTimeOffset.UtcNow);
                }
                else
                {
                    AppendFault(faults, "Hud.Pull.Realtime", rtFault);
                    var (minimal, minFault) = await TryGetStructAsync<HudRealtimeMinimalBlock>(
                            client, "Hud.Pull.Realtime.Minimal", cancellationToken, correlation)
                        .ConfigureAwait(false);
                    if (minimal is not null)
                    {
                        StoreRealtime(ExpandMinimal(minimal.Value), fromFoundation: false, DateTimeOffset.UtcNow);
                        AppendFault(faults, "Hud.Pull.Realtime", "minimal OK");
                    }
                    else
                    {
                        AppendFault(faults, "Hud.Pull.Realtime.Minimal", minFault);
                        lock (_gate)
                        {
                            _structsDisabledUntilUtc = utcNow + StructCooldown;
                        }
                    }
                }
            }

            // Motion scalars — always the hot path when structs are down / motion-only tick.
            if (!HasFreshRealtime(utcNow, MotionPeriod) || VolatileFromFoundation())
            {
                var motion = await TryReadMotionAsync(client, cancellationToken, correlation)
                    .ConfigureAwait(false);
                if (motion is not null)
                {
                    MergeMotion(motion.Value, DateTimeOffset.UtcNow);
                    AppendFault(faults, "Hud.Pull", "motion scalars OK");
                }
                else if (!HasCache)
                {
                    AppendFault(faults, "Hud.Pull.Motion", "failed");
                }
            }

            if (!motionOnly)
            {
                // Slow enrich: AGL / GS / indicated altitude extras + wind/OAT/clocks when structs OK.
                var enrich = await TryReadSlowEnrichAsync(client, cancellationToken, correlation)
                    .ConfigureAwait(false);
                if (enrich is not null)
                {
                    MergeSlow(enrich.Value, DateTimeOffset.UtcNow);
                }

                if (structsAllowed)
                {
                    var (env, envFault) = await TryGetStructAsync<HudEnvironmentBlock>(
                            client, "Hud.Pull.Environment", cancellationToken, correlation)
                        .ConfigureAwait(false);
                    if (env is not null)
                    {
                        lock (_gate)
                        {
                            _lastEnv = env;
                            _lastEnvUtc = DateTimeOffset.UtcNow;
                        }
                    }
                    else
                    {
                        AppendFault(faults, "Hud.Pull.Environment", envFault ?? "failed");
                    }
                }
            }

            lock (_gate)
            {
                if (faults.Length > 0)
                {
                    _lastFault = faults.ToString();
                }
            }
        }
        finally
        {
            Volatile.Write(ref _refreshBusy, 0);
        }
    }

    private bool HasFreshRealtime(DateTimeOffset utcNow, TimeSpan maxAge)
    {
        lock (_gate)
        {
            return _lastRealtime is not null && utcNow - _lastRealtimeUtc < maxAge;
        }
    }

    private bool VolatileFromFoundation()
    {
        lock (_gate)
        {
            return _lastRealtimeFromFoundation;
        }
    }

    private DateTimeOffset VolatileStructsDisabledUntil()
    {
        lock (_gate)
        {
            return _structsDisabledUntilUtc;
        }
    }

    private void StoreRealtime(HudRealtimeBlock value, bool fromFoundation, DateTimeOffset utcNow)
    {
        lock (_gate)
        {
            _lastRealtime = value;
            _lastRealtimeUtc = utcNow;
            _lastRealtimeFromFoundation = fromFoundation;
        }
    }

    private void MergeMotion(MotionSample motion, DateTimeOffset utcNow)
    {
        lock (_gate)
        {
            var baseRt = _lastRealtime ?? default;
            if (utcNow - _slowUtc > TimeSpan.FromSeconds(2))
            {
                baseRt.LatitudeDegrees = baseRt.LongitudeDegrees = baseRt.TrueAirspeedKnots = double.NaN;
                baseRt.AngleOfAttackDegrees = baseRt.GForce = double.NaN;
            }
            _lastRealtime = new HudRealtimeBlock
            {
                PitchDegrees = motion.PitchDegrees,
                BankDegrees = motion.BankDegrees,
                HeadingTrueDegrees = motion.HeadingTrueDegrees,
                HeadingMagneticDegrees = motion.HeadingMagneticDegrees,
                IndicatedAirspeedKnots = motion.IndicatedAirspeedKnots,
                TrueAirspeedKnots = baseRt.TrueAirspeedKnots,
                AltitudeFeet = motion.AltitudeFeet,
                IndicatedAltitudeFeet = motion.IndicatedAltitudeFeet,
                VerticalSpeedFeetPerMinute = motion.VerticalSpeedFeetPerMinute,
                AngleOfAttackDegrees = baseRt.AngleOfAttackDegrees,
                GForce = baseRt.GForce,
                LatitudeDegrees = motion.LatitudeDegrees,
                LongitudeDegrees = motion.LongitudeDegrees,
            };
            _lastRealtimeUtc = utcNow;
            _lastRealtimeFromFoundation = true;

            if (double.IsFinite(motion.AltitudeAboveGroundFeet))
            {
                var prev = _lastFast ?? default;
                if (utcNow - _slowUtc > TimeSpan.FromSeconds(2) || _lastFast is null)
                    prev.GroundSpeedKnots = prev.Mach = prev.PressureAltitudeFeet = double.NaN;
                _lastFast = new HudFastBlock
                {
                    GroundSpeedKnots = prev.GroundSpeedKnots,
                    Mach = prev.Mach,
                    RadioHeightFeet = motion.AltitudeAboveGroundFeet,
                    AltitudeAboveGroundFeet = motion.AltitudeAboveGroundFeet,
                    PressureAltitudeFeet = prev.PressureAltitudeFeet,
                };
                _lastFastUtc = utcNow;
            }
        }
    }

    private void MergeSlow(SlowEnrichSample slow, DateTimeOffset utcNow)
    {
        lock (_gate)
        {
            _slowUtc = utcNow;
            if (_lastRealtime is { } rt)
            {
                _lastRealtime = new HudRealtimeBlock
                {
                    PitchDegrees = rt.PitchDegrees,
                    BankDegrees = rt.BankDegrees,
                    HeadingTrueDegrees = rt.HeadingTrueDegrees,
                    HeadingMagneticDegrees = rt.HeadingMagneticDegrees,
                    IndicatedAirspeedKnots = rt.IndicatedAirspeedKnots,
                    TrueAirspeedKnots = Pick(slow.TrueAirspeedKnots, rt.TrueAirspeedKnots),
                    AltitudeFeet = rt.AltitudeFeet,
                    IndicatedAltitudeFeet = Pick(slow.IndicatedAltitudeFeet, rt.IndicatedAltitudeFeet),
                    VerticalSpeedFeetPerMinute = rt.VerticalSpeedFeetPerMinute,
                    AngleOfAttackDegrees = Pick(slow.AngleOfAttackDegrees, rt.AngleOfAttackDegrees),
                    GForce = Pick(slow.GForce, rt.GForce),
                    LatitudeDegrees = Pick(slow.LatitudeDegrees, rt.LatitudeDegrees),
                    LongitudeDegrees = Pick(slow.LongitudeDegrees, rt.LongitudeDegrees),
                };
            }

            var prev = _lastFast ?? default;
                if (utcNow - _slowUtc > TimeSpan.FromSeconds(2) || _lastFast is null)
                    prev.GroundSpeedKnots = prev.Mach = prev.PressureAltitudeFeet = double.NaN;
            _lastFast = new HudFastBlock
            {
                GroundSpeedKnots = Pick(slow.GroundSpeedKnots, prev.GroundSpeedKnots),
                Mach = Pick(slow.Mach, prev.Mach),
                RadioHeightFeet = Pick(slow.AltitudeAboveGroundFeet, prev.RadioHeightFeet),
                AltitudeAboveGroundFeet = Pick(slow.AltitudeAboveGroundFeet, prev.AltitudeAboveGroundFeet),
                PressureAltitudeFeet = prev.PressureAltitudeFeet,
            };
            _lastFastUtc = utcNow;

            if (double.IsFinite(slow.WindVelocityKnots)
                || double.IsFinite(slow.AmbientTemperatureCelsius)
                || double.IsFinite(slow.LocalTimeSeconds)
                || double.IsFinite(slow.ZuluTimeSeconds))
            {

                _lastEnv = new HudEnvironmentBlock
                {
                    WindVelocityKnots = slow.WindVelocityKnots,
                    WindDirectionDegreesTrue = slow.WindDirectionDegreesTrue,
                    AmbientTemperatureCelsius = slow.AmbientTemperatureCelsius,
                    SeaLevelPressureMillibars = slow.SeaLevelPressureMillibars,
                    LocalTimeSeconds = slow.LocalTimeSeconds,
                    ZuluTimeSeconds = slow.ZuluTimeSeconds,
                };
                _lastEnvUtc = DateTimeOffset.UtcNow;
            }
        }
    }

    /// <summary>
    /// Hot path: ~7 scalar Gets for attitude / speed / ALT / VS / AGL. Keeps the HUD moving
    /// without the full 13-var foundation storm.
    /// </summary>
    private static async Task<MotionSample?> TryReadMotionAsync(
        SimConnectClient client,
        CancellationToken cancellationToken,
        SimConnectPacketCorrelationRegistry? correlation)
    {
        var pitch = await ReadAsync(client, "PLANE PITCH DEGREES", "degrees", cancellationToken, correlation)
            .ConfigureAwait(false);
        var bank = await ReadAsync(client, "PLANE BANK DEGREES", "degrees", cancellationToken, correlation)
            .ConfigureAwait(false);
        var hdg = await ReadAsync(client, "PLANE HEADING DEGREES TRUE", "degrees", cancellationToken, correlation)
            .ConfigureAwait(false);
        var hdgMag = await ReadAsync(client, "PLANE HEADING DEGREES MAGNETIC", "degrees", cancellationToken, correlation)
            .ConfigureAwait(false);
        var ias = await ReadAsync(client, "AIRSPEED INDICATED", "knots", cancellationToken, correlation)
            .ConfigureAwait(false);
        var indicated = await ReadAsync(client, "INDICATED ALTITUDE", "feet", cancellationToken, correlation)
            .ConfigureAwait(false);
        var vs = await ReadAsync(client, "VERTICAL SPEED", "feet per minute", cancellationToken, correlation)
            .ConfigureAwait(false);
        var agl = await ReadAsync(client, "PLANE ALT ABOVE GROUND", "feet", cancellationToken, correlation)
            .ConfigureAwait(false);

        if (hdg is null && ias is null && indicated is null && pitch is null)
        {
            return null;
        }

        return new MotionSample(
            PitchDegrees: pitch ?? double.NaN,
            BankDegrees: bank ?? double.NaN,
            HeadingTrueDegrees: hdg ?? double.NaN,
            HeadingMagneticDegrees: hdgMag ?? hdg ?? double.NaN,
            IndicatedAirspeedKnots: ias ?? double.NaN,
            AltitudeFeet: indicated ?? double.NaN,
            IndicatedAltitudeFeet: indicated ?? double.NaN,
            VerticalSpeedFeetPerMinute: vs ?? double.NaN,
            AltitudeAboveGroundFeet: agl ?? double.NaN,
            LatitudeDegrees: double.NaN,
            LongitudeDegrees: double.NaN);
    }

    private static async Task<SlowEnrichSample?> TryReadSlowEnrichAsync(
        SimConnectClient client,
        CancellationToken cancellationToken,
        SimConnectPacketCorrelationRegistry? correlation)
    {
        var lat = await ReadAsync(client, "PLANE LATITUDE", "degrees", cancellationToken, correlation)
            .ConfigureAwait(false);
        var lon = await ReadAsync(client, "PLANE LONGITUDE", "degrees", cancellationToken, correlation)
            .ConfigureAwait(false);
        var tas = await ReadAsync(client, "AIRSPEED TRUE", "knots", cancellationToken, correlation)
            .ConfigureAwait(false);
        var gs = await ReadAsync(client, "GROUND VELOCITY", "knots", cancellationToken, correlation)
            .ConfigureAwait(false);
        var aoa = await ReadAsync(client, "INCIDENCE ALPHA", "degrees", cancellationToken, correlation)
            .ConfigureAwait(false);
        var g = await ReadAsync(client, "G FORCE", "Gforce", cancellationToken, correlation)
            .ConfigureAwait(false);
        var mach = await ReadAsync(client, "AIRSPEED MACH", "mach", cancellationToken, correlation)
            .ConfigureAwait(false);
        var windV = await ReadAsync(client, "AMBIENT WIND VELOCITY", "knots", cancellationToken, correlation)
            .ConfigureAwait(false);
        var windD = await ReadAsync(client, "AMBIENT WIND DIRECTION", "degrees", cancellationToken, correlation)
            .ConfigureAwait(false);
        var oat = await ReadAsync(client, "AMBIENT TEMPERATURE", "celsius", cancellationToken, correlation)
            .ConfigureAwait(false);
        var qnh = await ReadAsync(client, "SEA LEVEL PRESSURE", "millibars", cancellationToken, correlation)
            .ConfigureAwait(false);
        var lt = await ReadAsync(client, "LOCAL TIME", "seconds", cancellationToken, correlation)
            .ConfigureAwait(false);
        var zulu = await ReadAsync(client, "ZULU TIME", "seconds", cancellationToken, correlation)
            .ConfigureAwait(false);

        return new SlowEnrichSample(
            LatitudeDegrees: lat ?? double.NaN,
            LongitudeDegrees: lon ?? double.NaN,
            TrueAirspeedKnots: tas ?? double.NaN,
            GroundSpeedKnots: gs ?? double.NaN,
            AngleOfAttackDegrees: aoa ?? double.NaN,
            GForce: g ?? double.NaN,
            Mach: mach ?? double.NaN,
            AltitudeAboveGroundFeet: double.NaN,
            IndicatedAltitudeFeet: double.NaN,
            WindVelocityKnots: windV ?? double.NaN,
            WindDirectionDegreesTrue: windD ?? double.NaN,
            AmbientTemperatureCelsius: oat ?? double.NaN,
            SeaLevelPressureMillibars: qnh ?? double.NaN,
            LocalTimeSeconds: lt ?? double.NaN,
            ZuluTimeSeconds: zulu ?? double.NaN);
    }

    private static async Task<double?> ReadAsync(
        SimConnectClient client,
        string name,
        string unit,
        CancellationToken cancellationToken,
        SimConnectPacketCorrelationRegistry? correlation)
    {
        var (ok, value, _) = await SimConnectSimVarReader
            .TryGetAsync<double>(
                client, name, unit, cancellationToken, correlation,
                catalogId: "hud.pull." + name,
                group: "Hud.Pull",
                cadence: "Pull",
                operation: "Hud.Pull.GetAsync")
            .ConfigureAwait(false);
        return ok && double.IsFinite(value) ? value : null;
    }

    private static async Task<(T? Value, string? Fault)> TryGetStructAsync<T>(
        SimConnectClient client,
        string groupLabel,
        CancellationToken cancellationToken,
        SimConnectPacketCorrelationRegistry? correlation)
        where T : struct
    {
        await SimConnectRequestGate.Mutex.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            if (!client.IsConnected || client.Handle == IntPtr.Zero)
            {
                return (null, "NotConnected");
            }

            correlation?.BeginInFlight(
                "Hud.Pull.GetAsync",
                groupLabel,
                unit: "struct",
                catalogId: groupLabel,
                group: groupLabel,
                cadence: "Pull");

            try
            {
                // Hard timeout so a dead struct path cannot freeze the refresh loop.
                using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
                timeout.CancelAfter(TimeSpan.FromMilliseconds(800));
                var value = await client.SimVars
                    .GetAsync<T>(cancellationToken: timeout.Token)
                    .ConfigureAwait(false);
                return (value, null);
            }
            catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
            {
                return (null, "Timeout800ms");
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch (Exception ex)
            {
                return (null, TelemetryFaultFormatter.FormatException(ex, groupLabel));
            }
            finally
            {
                correlation?.EndInFlight();
            }
        }
        finally
        {
            SimConnectRequestGate.Mutex.Release();
        }
    }

    private static HudRealtimeBlock ExpandMinimal(HudRealtimeMinimalBlock m) =>
        new()
        {
            PitchDegrees = m.PitchDegrees,
            BankDegrees = m.BankDegrees,
            HeadingTrueDegrees = m.HeadingTrueDegrees,
            HeadingMagneticDegrees = m.HeadingTrueDegrees,
            IndicatedAirspeedKnots = m.IndicatedAirspeedKnots,
            TrueAirspeedKnots = double.NaN,
            AltitudeFeet = m.IndicatedAltitudeFeet,
            IndicatedAltitudeFeet = m.IndicatedAltitudeFeet,
            VerticalSpeedFeetPerMinute = double.NaN,
            AngleOfAttackDegrees = double.NaN,
            GForce = double.NaN,
            LatitudeDegrees = double.NaN,
            LongitudeDegrees = double.NaN,
        };

    private static HudGroupReadResult Compose(
        HudRealtimeBlock rt,
        HudFastBlock? fast,
        HudEnvironmentBlock? env,
        bool usedMinimal,
        int roundTrips,
        double cycleMs)
    {
        var hasAoa = double.IsFinite(rt.AngleOfAttackDegrees);
        var hasWind = env is { } e0
            && double.IsFinite(e0.WindVelocityKnots)
            && double.IsFinite(e0.WindDirectionDegreesTrue);
        var hasOat = env is { AmbientTemperatureCelsius: var oat } && double.IsFinite(oat);
        var hasLocal = env is { LocalTimeSeconds: var lt } && double.IsFinite(lt);
        var hasZulu = env is { ZuluTimeSeconds: var zt } && double.IsFinite(zt);

        var ft = fast ?? default;
        var agl = fast is not null && double.IsFinite(ft.AltitudeAboveGroundFeet)
            ? ft.AltitudeAboveGroundFeet
            : (fast is not null && double.IsFinite(ft.RadioHeightFeet) ? ft.RadioHeightFeet : double.NaN);
        var groundSpeed = fast is not null && double.IsFinite(ft.GroundSpeedKnots)
            ? ft.GroundSpeedKnots
            : double.NaN;

        var foundationSample = new SimConnectAircraftFoundationReader.FoundationSample(
            LatitudeDegrees: rt.LatitudeDegrees,
            LongitudeDegrees: rt.LongitudeDegrees,
            AltitudeFeet: double.IsFinite(rt.AltitudeFeet) ? rt.AltitudeFeet : rt.IndicatedAltitudeFeet,
            AltitudeAboveGroundFeet: agl,
            PitchDegrees: rt.PitchDegrees,
            BankDegrees: rt.BankDegrees,
            HeadingTrueDegrees: rt.HeadingTrueDegrees,
            HeadingMagneticDegrees: rt.HeadingMagneticDegrees,
            IndicatedAirspeedKnots: rt.IndicatedAirspeedKnots,
            TrueAirspeedKnots: rt.TrueAirspeedKnots,
            GroundSpeedKnots: groundSpeed,
            VerticalSpeedFeetPerMinute: rt.VerticalSpeedFeetPerMinute,
            OnGround: null);

        return new HudGroupReadResult(
            Foundation: foundationSample,
            Realtime: rt,
            Fast: fast,
            Environment: env,
            RoundTrips: roundTrips,
            CycleMilliseconds: cycleMs,
            HasAoa: hasAoa,
            HasWind: hasWind,
            HasOat: hasOat,
            HasLocal: hasLocal,
            HasZulu: hasZulu,
            UsedMinimalRealtime: usedMinimal);
    }

    private static double Pick(double preferred, double fallback) =>
        double.IsFinite(preferred) ? preferred : fallback;

    private static void AppendFault(StringBuilder sb, string label, string? detail)
    {
        if (sb.Length > 0)
        {
            sb.Append(" · ");
        }

        sb.Append(label);
        if (!string.IsNullOrWhiteSpace(detail))
        {
            sb.Append('=');
            var trimmed = detail.Trim();
            sb.Append(trimmed.Length <= 100 ? trimmed : trimmed[..100]);
        }
    }

    private readonly record struct MotionSample(
        double PitchDegrees,
        double BankDegrees,
        double HeadingTrueDegrees,
        double HeadingMagneticDegrees,
        double IndicatedAirspeedKnots,
        double AltitudeFeet,
        double IndicatedAltitudeFeet,
        double VerticalSpeedFeetPerMinute,
        double AltitudeAboveGroundFeet,
        double LatitudeDegrees,
        double LongitudeDegrees);

    private readonly record struct SlowEnrichSample(
        double LatitudeDegrees,
        double LongitudeDegrees,
        double TrueAirspeedKnots,
        double GroundSpeedKnots,
        double AngleOfAttackDegrees,
        double GForce,
        double Mach,
        double AltitudeAboveGroundFeet,
        double IndicatedAltitudeFeet,
        double WindVelocityKnots,
        double WindDirectionDegreesTrue,
        double AmbientTemperatureCelsius,
        double SeaLevelPressureMillibars,
        double LocalTimeSeconds,
        double ZuluTimeSeconds);
}
