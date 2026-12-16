using MFDConnect.Shared.Models.SimConnectCatalog;
using SimConnect.NET;

namespace MFDConnect.SimConnect;

/// <summary>
/// Legacy cycle throughput counters (016.3F / 016.3G polling path). Retained for the
/// historical metrics shape and unit tests; the steady-state HUD transport is now the
/// event-driven <see cref="SimConnectHudPushProvider"/> (016.3H).
/// </summary>
internal sealed class SimConnectSampleThroughputMetrics
{
    private readonly object _gate = new();
    private readonly Queue<double> _cycleMs = new();
    private long _roundTrips;
    private long _samples;
    private long _samplesWithAoa;
    private long _samplesWithWind;
    private long _samplesWithOat;
    private long _samplesWithLocal;
    private long _samplesWithZulu;
    private long _realtimeOk;
    private long _fastOk;
    private long _envOk;
    private double _lastCycleMs;
    private double _maxCycleMs;
    private DateTimeOffset _windowStartUtc = DateTimeOffset.MinValue;
    private long _windowRoundTrips;
    private long _windowSamples;

    public void Observe(
        DateTimeOffset utcNow,
        int roundTrips,
        double cycleMs,
        bool realtimeOk,
        bool fastOk,
        bool envOk,
        bool hasAoa,
        bool hasWind,
        bool hasOat,
        bool hasLocal,
        bool hasZulu)
    {
        lock (_gate)
        {
            if (_windowStartUtc == DateTimeOffset.MinValue)
            {
                _windowStartUtc = utcNow;
            }

            _roundTrips += roundTrips;
            _windowRoundTrips += roundTrips;
            _samples++;
            _windowSamples++;
            _lastCycleMs = cycleMs;
            if (cycleMs > _maxCycleMs)
            {
                _maxCycleMs = cycleMs;
            }

            _cycleMs.Enqueue(cycleMs);
            while (_cycleMs.Count > 64)
            {
                _cycleMs.Dequeue();
            }

            if (realtimeOk)
            {
                _realtimeOk++;
            }

            if (fastOk)
            {
                _fastOk++;
            }

            if (envOk)
            {
                _envOk++;
            }

            if (hasAoa)
            {
                _samplesWithAoa++;
            }

            if (hasWind)
            {
                _samplesWithWind++;
            }

            if (hasOat)
            {
                _samplesWithOat++;
            }

            if (hasLocal)
            {
                _samplesWithLocal++;
            }

            if (hasZulu)
            {
                _samplesWithZulu++;
            }
        }
    }

    public SimConnectHudThroughputSnapshot Snapshot(DateTimeOffset utcNow)
    {
        lock (_gate)
        {
            var elapsed = Math.Max(0.001, (utcNow - _windowStartUtc).TotalSeconds);
            var ordered = _cycleMs.OrderBy(x => x).ToArray();
            double p50 = 0;
            double p95 = 0;
            if (ordered.Length > 0)
            {
                p50 = ordered[ordered.Length / 2];
                p95 = ordered[Math.Min(ordered.Length - 1, (int)(ordered.Length * 0.95))];
            }

            return new SimConnectHudThroughputSnapshot(
                RoundTripsPerSecond: _windowRoundTrips / elapsed,
                SamplesPerSecond: _windowSamples / elapsed,
                LastCycleMs: _lastCycleMs,
                CycleP50Ms: p50,
                CycleP95Ms: p95,
                CycleMaxMs: _maxCycleMs,
                TotalSamples: _samples,
                RealtimeOk: _realtimeOk,
                FastOk: _fastOk,
                EnvironmentOk: _envOk,
                SamplesWithAoa: _samplesWithAoa,
                SamplesWithWind: _samplesWithWind,
                SamplesWithOat: _samplesWithOat,
                SamplesWithLocal: _samplesWithLocal,
                SamplesWithZulu: _samplesWithZulu,
                TotalRoundTrips: _roundTrips);
        }
    }

    public void Reset()
    {
        lock (_gate)
        {
            _cycleMs.Clear();
            _roundTrips = 0;
            _samples = 0;
            _samplesWithAoa = 0;
            _samplesWithWind = 0;
            _samplesWithOat = 0;
            _samplesWithLocal = 0;
            _samplesWithZulu = 0;
            _realtimeOk = 0;
            _fastOk = 0;
            _envOk = 0;
            _lastCycleMs = 0;
            _maxCycleMs = 0;
            _windowStartUtc = DateTimeOffset.MinValue;
            _windowRoundTrips = 0;
            _windowSamples = 0;
        }
    }
}

internal sealed record SimConnectHudThroughputSnapshot(
    double RoundTripsPerSecond,
    double SamplesPerSecond,
    double LastCycleMs,
    double CycleP50Ms,
    double CycleP95Ms,
    double CycleMaxMs,
    long TotalSamples,
    long RealtimeOk,
    long FastOk,
    long EnvironmentOk,
    long SamplesWithAoa,
    long SamplesWithWind,
    long SamplesWithOat,
    long SamplesWithLocal,
    long SamplesWithZulu,
    long TotalRoundTrips);

/// <summary>
/// Shared HUD-group helpers: catalogue coverage, struct contract validation and value-bag
/// projection. The transport is the event-driven <see cref="SimConnectHudPushProvider"/>
/// (016.3H); this type no longer performs any <c>GetAsync</c> polling.
/// </summary>
internal static class SimConnectHudGroupReader
{
    /// <summary>Catalogue ids covered by the FloatDouble HUD structs — never re-fetched as scalars.</summary>
    public static readonly HashSet<string> CoveredCatalogIds = new(StringComparer.OrdinalIgnoreCase)
    {
        SimVarIds.AngleOfAttack,
        SimVarIds.GForce,
        SimVarIds.Mach,
        SimVarIds.IndicatedAltitude,
        SimVarIds.RadioHeight,
        SimVarIds.PressureAltitude,
        SimVarIds.AmbientWindVelocity,
        SimVarIds.AmbientWindDirection,
        SimVarIds.AmbientTemperature,
        SimVarIds.SeaLevelPressure,
        SimVarIds.LocalTime,
        SimVarIds.ZuluTime,
    };

    /// <summary>
    /// Legacy bound retained for compatibility. The push transport performs 0 request/response
    /// round-trips per HUD sample (data is server-pushed).
    /// </summary>
    public const int MaxRoundTripsPerSample = 4;

    /// <summary>Writes HUD group doubles into the catalogue value bag under business ids.</summary>
    public static void WriteToBag(SimConnectCatalogValueBag bag, HudGroupReadResult result, DateTimeOffset utcNow)
    {
        ArgumentNullException.ThrowIfNull(bag);
        ArgumentNullException.ThrowIfNull(result);

        var rt = result.Realtime;
        Put(bag, SimVarIds.AngleOfAttack, "INCIDENCE ALPHA", rt.AngleOfAttackDegrees, utcNow);
        Put(bag, SimVarIds.GForce, "G FORCE", rt.GForce, utcNow);
        Put(bag, SimVarIds.IndicatedAltitude, "INDICATED ALTITUDE", rt.IndicatedAltitudeFeet, utcNow);

        if (result.Fast is { } ft)
        {
            Put(bag, SimVarIds.Mach, "AIRSPEED MACH", ft.Mach, result.FastUtc);
            Put(bag, SimVarIds.RadioHeight, "RADIO HEIGHT", ft.RadioHeightFeet, result.FastUtc);
            Put(bag, SimVarIds.PressureAltitude, "PRESSURE ALTITUDE", ft.PressureAltitudeFeet, result.FastUtc);
        }

        if (result.Environment is { } ev)
        {
            Put(bag, SimVarIds.AmbientWindVelocity, "AMBIENT WIND VELOCITY", ev.WindVelocityKnots, result.EnvironmentUtc);
            Put(bag, SimVarIds.AmbientWindDirection, "AMBIENT WIND DIRECTION", ev.WindDirectionDegreesTrue, result.EnvironmentUtc);
            Put(bag, SimVarIds.AmbientTemperature, "AMBIENT TEMPERATURE", ev.AmbientTemperatureCelsius, result.EnvironmentUtc);
            Put(bag, SimVarIds.SeaLevelPressure, "SEA LEVEL PRESSURE", ev.SeaLevelPressureMillibars, result.EnvironmentUtc);
            Put(bag, SimVarIds.LocalTime, "LOCAL TIME", ev.LocalTimeSeconds, result.EnvironmentUtc);
            Put(bag, SimVarIds.ZuluTime, "ZULU TIME", ev.ZuluTimeSeconds, result.EnvironmentUtc);
        }
    }

    /// <summary>Validates HUD structs: public double fields + [SimConnect] on every field.</summary>
    public static void AssertStructContract(Type structType)
    {
        var fields = structType.GetFields(
            System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public);
        if (fields.Length == 0)
        {
            throw new InvalidOperationException($"{structType.Name} has no public fields.");
        }

        foreach (var field in fields)
        {
            var attr = field.GetCustomAttributes(typeof(SimConnectAttribute), inherit: false)
                .OfType<SimConnectAttribute>()
                .FirstOrDefault()
                ?? throw new InvalidOperationException($"{structType.Name}.{field.Name} missing [SimConnect].");
            if (string.IsNullOrWhiteSpace(attr.Name))
            {
                throw new InvalidOperationException($"{structType.Name}.{field.Name} empty SimVar name.");
            }

            if (field.FieldType != typeof(double))
            {
                throw new InvalidOperationException(
                    $"{structType.Name}.{field.Name} must be double (FloatDouble); was {field.FieldType.Name}.");
            }

            if (string.Equals(attr.Unit, "bool", StringComparison.OrdinalIgnoreCase))
            {
                throw new InvalidOperationException(
                    $"{structType.Name}.{field.Name} must not use unit 'bool' inside a double struct.");
            }
        }
    }

    private static void Put(
        SimConnectCatalogValueBag bag,
        string id,
        string simVarName,
        double value,
        DateTimeOffset utcNow)
    {
        if (!double.IsFinite(value))
        {
            return;
        }

        bag.Set(new SimConnectCatalogCachedValue(
            Id: id,
            SimVarName: simVarName,
            ChannelIndex: null,
            Value: value,
            ReceivedAtUtc: utcNow,
            TimedOut: false,
            Fault: null));
    }
}

internal sealed record HudGroupReadResult(
    SimConnectAircraftFoundationReader.FoundationSample Foundation,
    HudRealtimeBlock Realtime,
    HudFastBlock? Fast,
    HudEnvironmentBlock? Environment,
    int RoundTrips,
    double CycleMilliseconds,
    bool HasAoa,
    bool HasWind,
    bool HasOat,
    bool HasLocal,
    bool HasZulu,
    bool UsedMinimalRealtime = false,
    DateTimeOffset ReceivedUtc = default,
    DateTimeOffset FastUtc = default,
    DateTimeOffset EnvironmentUtc = default)
{
    internal static readonly HudGroupReadResult Missing = new(
        new(double.NaN, double.NaN, double.NaN, double.NaN, double.NaN, double.NaN,
            double.NaN, double.NaN, double.NaN, double.NaN, double.NaN, double.NaN, null),
        new HudRealtimeBlock { IndicatedAltitudeFeet = double.NaN },
        null, null, 0, 0, false, false, false, false, false);
}
