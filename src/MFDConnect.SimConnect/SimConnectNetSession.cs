using MFDConnect.Shared.Contracts;
using MFDConnect.Shared.Models.SimConnectCatalog;
using MFDConnect.Shared.Models.Telemetry;
using MFDConnect.Shared.Runtime;
using MFDConnect.SimConnect.Acquisition;

namespace MFDConnect.SimConnect;

/// <summary>Single native owner. The collector provides read-only projections and diagnostics.</summary>
internal sealed class SimConnectNetSession : ISimConnectSession
{
    private readonly SimConnectTelemetryOptions _options;
    private readonly SimConnectMultiRateCollector _collector;
    private readonly SemaphoreSlim _lifecycle = new(1, 1);
    internal Action<int, string, string, string?>? Diagnostics { get; set; }

    internal IMapTrafficFeed? Traffic { get; init; }
    internal IMapNavigationFeed? Navaids { get; init; }
    internal ICivilAirportFeed? Airports { get; init; }
    private readonly ISimVarCatalog _catalog;
    private readonly SimVarIndexLimits _limits;
    private volatile DispatchPump? _pump;
    private volatile NativeAcquisition _plan;
    private int _disposed, _generation, _projected;
    private long _lastMetrics;
    private readonly Dictionary<string,long> _seen = new();
    private TimeProvider Clock => _options.TimeProvider;
    internal Func<ISimConnectTransport> CreateTransport { get; init; } = () => new NativeTransport();
    internal Action<Field,long>? ObserveField { get; set; }
    internal int DiscoveryCompleted => _plan.DiscoveryCompleted;
    internal int Inspect(Dictionary<string,Observation> target) => _plan.CopyTo(target);
    private NativeAcquisition NewPlan() => new(_catalog, _limits, Clock,
        Diagnostics) { ObserveField = ObserveField };

    public SimConnectNetSession(
        SimConnectTelemetryOptions options,
        ISimVarCatalog? catalog = null,
        ISimVarAvailabilityTracker? tracker = null,
        SimVarIndexLimits? limits = null)
    {
        _options = options ?? throw new ArgumentNullException(nameof(options));
        _collector = new SimConnectMultiRateCollector(
            catalog ?? SimVarCatalog.Default,
            tracker,
            limits ?? SimVarIndexLimits.Default,
            options.TimeProvider);
        _catalog = catalog ?? SimVarCatalog.Default;
        _limits = limits ?? SimVarIndexLimits.Default;
        _plan = NewPlan();
    }

    public SimConnectMultiRateCollector Collector => _collector;

    public SimConnectCollectionMetrics? CollectionMetrics => _collector.Metrics;

    public SimConnectHudPushSnapshot HudThroughput =>
        Snapshot(_plan);

    private SimConnectHudPushSnapshot Snapshot(NativeAcquisition plan)
    {
        double ms = Clock.GetElapsedTime(0, Clock.GetTimestamp()).TotalMilliseconds;
        var rt = plan.Rt.Snapshot(ms);
        return new(rt, plan.Fast.Snapshot(ms), plan.Env.Snapshot(ms),
            rt.RxCount == 0 || rt.LastRxAgeMs > _options.FreshnessWindow.TotalMilliseconds, null);
    }

    internal long RealtimePushCount => _plan.Rt.Count;
    internal long DispatchCount => _pump?.Messages ?? 0;
    internal bool Paused => _pump?.Paused == true;
    internal Task<SimulatorCommandResult> TuneCom1(uint hz,CancellationToken token) =>
        _pump?.Tune(hz,token) ?? Task.FromResult(SimulatorCommandResult.Rejected("civil.com1.standby.hz","No simulator session"));
    public int ConnectionGeneration => _pump?.Generation ?? _generation;
    public bool IsConnected => _pump?.Connected == true;
    public event EventHandler? Disconnected;
    public event EventHandler<string>? TransportError;

    internal TelemetryBagProbeSnapshot? LastProbe { get; private set; }
    public TelemetryBagProbeSnapshot CaptureBagProbe() =>
        TelemetryBagProbeBuilder.Build(_collector.ValueBag.Snapshot(), Clock.GetUtcNow(),
            RealtimePushCount > 0, false, false, null, 0, null);

    /// <inheritdoc />
    public string? DumpTelemetryBag(string directory)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(directory);
        Directory.CreateDirectory(directory);
        var at = _options.TimeProvider.GetUtcNow();
        var bag = _collector.ValueBag.Snapshot();
        var probe = CaptureBagProbe();
        var path = Path.Combine(
            directory,
            $"telemetry-bag-{at:yyyyMMdd-HHmmss-fff}.txt");
        File.WriteAllText(path, TelemetryBagProbeBuilder.FormatDump(probe, bag));
        return path;
    }

    public async Task ConnectAsync(CancellationToken cancellationToken = default)
    {
        await _lifecycle.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            ThrowIfDisposed();
            if (IsConnected) return;
            await StopAsync().ConfigureAwait(false);
            _plan = NewPlan();
            DispatchPump? owner = null;
            owner = new(CreateTransport(), _plan, Clock, _options.ApplicationName, ++_generation, ex =>
            {
                if (_pump != owner) return;
                try { TransportError?.Invoke(this, ex.Message); }
                finally { if (_pump == owner) Disconnected?.Invoke(this, EventArgs.Empty); }
            }, Diagnostics, Traffic is { } feed
                ? new TrafficScan(Clock, () => feed.IsRequested, result =>
                    feed.PostTraffic(result.Contacts, result.Status=="DEGRADED",result.Generation,result.Sequence),
                    demandEpoch: () => feed.DemandEpoch)
                : null, Navaids is { } navigation ? new NavaidAcquisition(Clock,navigation) : null,
                Airports is { } airports ? new AirportAcquisition(Clock,airports) : null);
            _pump = owner;
            await owner.StartAsync(cancellationToken).ConfigureAwait(false);
            if (!owner.Connected) throw new IOException("SimConnect closed during startup");
        }
        finally { _lifecycle.Release(); }
    }

    private async Task StopAsync()
    {
        if (_pump is { } owner)
        {
            await owner.StopAsync().ConfigureAwait(false);
            _generation = owner.Generation;
            _pump = null;
        }
        LastProbe = null;
        _collector.NotifyStopped();
        _projected = 0;
        _seen.Clear();
    }

    public async Task DisconnectAsync(CancellationToken cancellationToken = default)
    {
        await _lifecycle.WaitAsync(cancellationToken).ConfigureAwait(false);
        try { await StopAsync().ConfigureAwait(false); }
        finally { _lifecycle.Release(); }
    }

    public async ValueTask DisposeAsync()
    {
        if (Interlocked.Exchange(ref _disposed, 1) == 0) await DisconnectAsync().ConfigureAwait(false);
    }

    public async Task<SimConnectAircraftSample?> TryReadSampleAsync(CancellationToken cancellationToken = default)
    {
        await _lifecycle.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            if (_pump is not { Connected: true, Paused: false } owner) return null;
            var sample = Project(_plan);
            return sample?.Times?.Generation == owner.Generation && owner.Connected ? sample : null;
        }
        finally { _lifecycle.Release(); }
    }

    internal SimConnectAircraftSample? Project(NativeAcquisition plan)
    {
        var values = new Dictionary<string,Observation>(256);
        int generation = plan.CopyTo(values);
        bool changed = generation != _projected;
        if (changed)
        {
            _collector.Reset();
            _collector.NotifyConnected();
            _projected = generation;
            _seen.Clear();
        }
        var bag = _collector.ValueBag;
        Reception? newest = null, lastEngine = null;
        foreach (var (key, o) in values)
        {
            if (o.Received is not { } rx) continue;
            if (newest is null || rx.Tick > newest.Value.Tick) newest = rx;
            var f = o.Field;
            if (f.Channel != null && f.Id.StartsWith("engines.", StringComparison.Ordinal)
                && (lastEngine is null || rx.Tick > lastEngine.Value.Tick)) lastEngine = rx;
            if (_seen.GetValueOrDefault(key) == o.Sequence) continue;
            _seen[key] = o.Sequence;
            object value = f.Kind switch
            {
                SimVarValueKind.Bool => o.Number != 0,
                SimVarValueKind.Int32 => (int)o.Number,
                SimVarValueKind.String => o.Text!,
                _ => o.Number
            };
            bag.Set(new(f.Id, f.Name, f.Channel, value, rx.Utc, false, null));
        }
        var times = new NativeTimes(values, Clock, generation, lastEngine?.Utc, _options.FreshnessWindow);
        if (changed || Clock.GetElapsedTime(_lastMetrics).TotalMilliseconds >= 250)
        {
            _lastMetrics = Clock.GetTimestamp();
            _collector.RefreshNative(values, times);
            LastProbe = CaptureBagProbe();
        }
        if (newest is null) return null;
        var pitch = values[SimVarIds.Pitch];
        var motion = pitch.State == ReadingState.Invalid ? null : pitch.Received;
        var at = motion?.Utc ?? newest.Value.Utc;
        var engine = ProjectEnginesFromBag(bag, _collector.EngineCount, _collector.EngineType);
        double D(string id) => _collector.TryGetDouble(id, out var n) ? n : double.NaN;
        bool? B(string id) => _collector.TryGetBool(id, out var b) ? b : null;
        RecordEngineProbe(bag, at, engine, D(SimVarIds.RotorRpmPct));
        return new SimConnectAircraftSample(
            CapturedAtUtc: at, HasMotion: motion != null, Times: times,
            Title: _collector.AircraftTitle,
            AtcId: _collector.AtcId,
            LatitudeDegrees: D(SimVarIds.Latitude),
            LongitudeDegrees: D(SimVarIds.Longitude),
            AltitudeFeet: D(SimVarIds.AltitudeAglOrMsl),
            PitchDegrees: D(SimVarIds.Pitch),
            BankDegrees: D(SimVarIds.Bank),
            HeadingTrueDegrees: D(SimVarIds.HeadingTrue),
            HeadingMagneticDegrees: D(SimVarIds.HeadingMagnetic),
            IndicatedAirspeedKnots: D(SimVarIds.IndicatedAirspeed),
            TrueAirspeedKnots: D(SimVarIds.TrueAirspeed),
            GroundSpeedKnots: D(SimVarIds.GroundSpeed),
            VerticalSpeedFeetPerMinute: D(SimVarIds.VerticalSpeed),
            IndicatedAltitudeFeet: D(SimVarIds.IndicatedAltitude),
            RadioAltitudeFeet: D(SimVarIds.RadioHeight),
            AmbientTemperatureCelsius: D(SimVarIds.AmbientTemperature),
            SeaLevelPressureMillibars: D(SimVarIds.SeaLevelPressure),
            OnGround: B(SimVarIds.OnGround) == true,
            ElevatorNormalized: D(SimVarIds.ElevatorPosition),
            AileronNormalized: D(SimVarIds.AileronPosition),
            RudderNormalized: D(SimVarIds.RudderPosition),
            ElevatorTrimNormalized: D(SimVarIds.ElevatorTrimPosition),
            WindVelocityKnots: D(SimVarIds.AmbientWindVelocity),
            WindDirectionDegreesTrue: D(SimVarIds.AmbientWindDirection),
            PressureAltitudeFeet: D(SimVarIds.PressureAltitude),
            NextWaypointIdent: _collector.TryGetString(SimVarIds.GpsWpNextId, out var wp) ? wp : null,
            DistanceToWaypointNauticalMiles: D(SimVarIds.GpsWpDistance),
            AltimeterSettingMillibars: D(SimVarIds.KohlsmanSettingMb),
            WindXKnots: D(SimVarIds.AmbientWindX),
            WindYKnots: D(SimVarIds.AmbientWindY),
            WindZKnots: D(SimVarIds.AmbientWindZ),
            VisibilityMeters: D(SimVarIds.AmbientVisibility),
            PrecipRate: D(SimVarIds.AmbientPrecipRate),
            PrecipState: D(SimVarIds.AmbientPrecipState),
            InCloud: B(SimVarIds.AmbientInCloud),
            StructuralIcePercent: 100 * D(SimVarIds.StructuralIcePct),
            AbsoluteTimeSeconds: D(SimVarIds.AbsoluteTime),
            ZuluTimeSeconds: D(SimVarIds.ZuluTime),
            LocalTimeSeconds: D(SimVarIds.LocalTime),
            ApuGeneratorSwitch: B(SimVarIds.ApuGeneratorSwitch),
            ApuGeneratorActive: B(SimVarIds.ApuGeneratorActive),
            RotorRpmPct: D(SimVarIds.RotorRpmPct),
            TailRotorPitchPct: D(SimVarIds.TailRotorBladePitchPct),
            ThrottleNormalized: engine.PrimaryThrottleNormalized,
            EngineCount: engine.EngineCount, EngineType: engine.EngineType,
            EngineGroupLabel: engine.GroupLabel, Engines: engine.Engines,
            Systems: SimConnectSystemsProjector.FromBag(bag, at));
    }

    private static EngineProjection ProjectEnginesFromBag(
        SimConnectCatalogValueBag bag,
        int? engineCount,
        int? engineType)
    {
        var groupLabel = SimConnectEngineTelemetry.ResolveGroupLabel(engineType);
        var toRead = Math.Clamp(
            engineCount ?? 1,
            0,
            SimConnectEngineTelemetry.MaxEnginesRead);

        if (toRead == 0 && engineCount is 0)
        {
            return new EngineProjection(0, engineType, groupLabel, [], double.NaN);
        }

        if (toRead == 0)
        {
            toRead = 1;
        }

        var engines = new SimConnectEngineSample[toRead];
        for (var i = 1; i <= toRead; i++)
        {
            // Additive enrichment: missing SimVars stay NaN / null — never throw, never invent.
            var rpm = ReadChannelDouble(bag, SimVarIds.GeneralEngRpm, i);
            var n1 = ReadChannelDouble(bag, SimVarIds.TurbEngN1, i);
            var n2 = ReadChannelDouble(bag, SimVarIds.TurbEngN2, i);
            var thrPercent = ReadChannelDouble(bag, SimVarIds.GeneralEngThrottle, i);
            var comb = ReadChannelDouble(bag, SimVarIds.GeneralEngCombustion, i);
            var egt = ReadChannelDouble(bag, SimVarIds.EngExhaustGasTemp, i);
            var itt = ReadChannelDouble(bag, SimVarIds.TurbEngItt, i);
            var torque = ReadChannelDouble(bag, SimVarIds.TurbEngTorque, i);
            var map = ReadChannelDouble(bag, SimVarIds.RecipEngManifoldPressure, i);
            var mixturePct = ReadChannelDouble(bag, SimVarIds.GeneralEngMixture, i);
            var oilPsi = ReadChannelDouble(bag, SimVarIds.GeneralEngOilPressure, i);
            var oilTemp = ReadChannelDouble(bag, SimVarIds.GeneralEngOilTemp, i);
            var propRpm = ReadChannelDouble(bag, SimVarIds.PropRpm, i);
            var propLeverPct = ReadChannelDouble(bag, SimVarIds.GeneralEngPropellerLever, i);
            var ab = ReadChannelDouble(bag, SimVarIds.TurbEngAfterburner, i);
            var cht = ReadChannelDouble(bag, SimVarIds.RecipEngCylinderHeadTemp, i);
            var fuelFlow = ReadChannelDouble(bag, SimVarIds.EngFuelFlowPph, i);

            var power = SimConnectEngineTelemetry.ResolvePowerNormalized(engineType, rpm, n1);
            var throttle = double.IsFinite(thrPercent) ? thrPercent / 100.0 : double.NaN;
            double? combustion = double.IsFinite(comb) ? (comb >= 0.5 ? 1.0 : 0.0) : null;
            double? afterburner = double.IsFinite(ab) ? (ab >= 0.5 ? 1.0 : 0.0) : null;
            var mixture = double.IsFinite(mixturePct) ? mixturePct / 100.0 : double.NaN;
            var propLever = double.IsFinite(propLeverPct) ? propLeverPct / 100.0 : double.NaN;

            engines[i - 1] = new SimConnectEngineSample(
                PowerNormalized: power,
                ThrottleNormalized: throttle,
                Combustion: combustion,
                N1Percent: n1,
                N2Percent: n2,
                Rpm: rpm,
                EgtRankine: egt,
                IttRankine: itt,
                TorquePercent: torque,
                ManifoldPressureInHg: map,
                MixtureNormalized: mixture,
                OilPressurePsi: oilPsi,
                OilTemperatureRankine: oilTemp,
                PropRpm: propRpm,
                PropLeverNormalized: propLever,
                Afterburner: afterburner,
                ChtRankine: cht,
                FuelFlowPph: fuelFlow,
                ConditionDetent: engineType == 5 ? ReadChannelDouble(bag, SimVarIds.ConditionDetent, i) : double.NaN)
            {
                Fire = ReadChannelDouble(bag, SimVarIds.Fire, i),
                EngineFailed = ReadChannelDouble(bag, SimVarIds.EngineFailed, i),
                GeneralFailed = ReadChannelDouble(bag, SimVarIds.GeneralFailed, i),
                Starting = ReadChannelDouble(bag, SimVarIds.Starting, i),
                Igniting = ReadChannelDouble(bag, SimVarIds.Igniting, i),
                OilQuantity = ReadChannelDouble(bag, SimVarIds.OilQuantity, i),
                OilLeaked = ReadChannelDouble(bag, SimVarIds.OilLeaked, i),
                FuelPressure = ReadChannelDouble(bag, SimVarIds.FuelPressure, i),
                Vibration = ReadChannelDouble(bag, SimVarIds.Vibration, i),
                TurbineVibration = ReadChannelDouble(bag, SimVarIds.TurbineVibration, i),
                BladeAngle = ReadChannelDouble(bag, SimVarIds.BladeAngle, i),
                Feathered = ReadChannelDouble(bag, SimVarIds.Feathered, i),
                ReverseEngaged = ReadChannelDouble(bag, SimVarIds.ReverseEngaged, i),
                PrimaryNozzle = ReadChannelDouble(bag, SimVarIds.PrimaryNozzle, i),
                MagLeft = ReadChannelDouble(bag, SimVarIds.MagLeft, i),
                MagRight = ReadChannelDouble(bag, SimVarIds.MagRight, i),
                Transmission16K = ReadChannelDouble(bag, SimVarIds.Transmission16K, i),
                TurbineTemp16K = ReadChannelDouble(bag, SimVarIds.TurbineTemp16K, i),
                RotorTemperature = ReadChannelDouble(bag, SimVarIds.RotorTemperature, null),
                MainRotorSpeed = ReadChannelDouble(bag, SimVarIds.MainRotorSpeed, null),
                SecondRotorSpeed = ReadChannelDouble(bag, SimVarIds.SecondRotorSpeed, null),
                ApuSpeed = ReadChannelDouble(bag, SimVarIds.ApuSpeed, null),
                OilWarning = ReadChannelDouble(bag, SimVarIds.OilWarning, null),
                MaxOilRankine = ReadChannelDouble(bag, SimVarIds.MaxOilRankine, null),
                Category = bag.TryGet(SimVarIds.AircraftCategory, out var category) && !category.TimedOut
                    ? category.Value as string : null,
                MaxEgtRankine = ReadChannelDouble(bag, SimVarIds.MaxEgtRankine, null),
            };
        }

        // Honesty (016.7.1A): when NUMBER OF ENGINES is unknown and every channel is empty,
        // do not publish a 1-length Absent shell (that became "ENGINE · UNKNOWN · 1").
        if (engineCount is null && engines.All(IsEmptyEngineSample))
        {
            return new EngineProjection(null, engineType, groupLabel, [], double.NaN);
        }

        var primaryThrottle = engines.Length > 0 ? engines[0].ThrottleNormalized : double.NaN;
        return new EngineProjection(engineCount, engineType, groupLabel, engines, primaryThrottle);
    }

    /// <summary>
    /// TEMPORARY (016.7.1C) — publishes the SimConnect end of the ENGINE chain to the probe so a
    /// field diagnosis can tell "no engine key in the bag" from "keys present but not projected"
    /// without inspecting the UI.
    /// </summary>
    private void RecordEngineProbe(
        SimConnectCatalogValueBag bag,
        DateTimeOffset at,
        EngineProjection engine,
        double rotorRpmPct)
    {
        var engineKeys = bag.CountByPrefix("engines.", at, out var freshest, out var oldest);
        var probe = EngineChainProbe.Current;
        probe.RecordBagState(engineKeys, bag.Count, RealtimePushCount > 0);

        var first = engine.Engines.Count > 0 ? engine.Engines[0] : null;
        probe.RecordProjection(
            at,
            engine.EngineCount,
            engine.EngineType,
            engine.Engines.Count,
            first?.N1Percent ?? double.NaN,
            first?.N2Percent ?? double.NaN,
            first?.EgtRankine ?? double.NaN,
            first?.ThrottleNormalized ?? double.NaN,
            first?.Afterburner is { } ab ? ab >= 0.5 : null,
            first?.TorquePercent ?? double.NaN,
            first?.IttRankine ?? double.NaN,
            first?.Rpm ?? double.NaN,
            first?.PropRpm ?? double.NaN,
            first?.ManifoldPressureInHg ?? double.NaN,
            rotorRpmPct,
            freshest,
            oldest);
    }

    private static bool IsEmptyEngineSample(SimConnectEngineSample eng) =>
        !double.IsFinite(eng.PowerNormalized)
        && !double.IsFinite(eng.ThrottleNormalized)
        && eng.Combustion is null
        && !double.IsFinite(eng.N1Percent)
        && !double.IsFinite(eng.N2Percent)
        && !double.IsFinite(eng.Rpm)
        && !double.IsFinite(eng.EgtRankine)
        && !double.IsFinite(eng.IttRankine)
        && !double.IsFinite(eng.TorquePercent)
        && !double.IsFinite(eng.ManifoldPressureInHg)
        && !double.IsFinite(eng.MixtureNormalized)
        && !double.IsFinite(eng.OilPressurePsi)
        && !double.IsFinite(eng.OilTemperatureRankine)
        && !double.IsFinite(eng.PropRpm)
        && !double.IsFinite(eng.PropLeverNormalized)
        && eng.Afterburner is null
        && !double.IsFinite(eng.ChtRankine)
        && !double.IsFinite(eng.FuelFlowPph);

    private static double ReadChannelDouble(SimConnectCatalogValueBag bag, string id, int? channel)
    {
        if (!bag.TryGet(id, out var cached, channel) || cached.Value is null || cached.TimedOut)
        {
            return double.NaN;
        }

        return cached.Value switch
        {
            double d => d,
            float f => f,
            int i => i,
            long l => l,
            bool b => b ? 1.0 : 0.0,
            _ => double.NaN,
        };
    }

    internal static uint? TryParseSendId(string? context)
    {
        if (string.IsNullOrWhiteSpace(context))
        {
            return null;
        }

        const string marker = "SendId=";
        var idx = context.IndexOf(marker, StringComparison.OrdinalIgnoreCase);
        if (idx < 0)
        {
            return null;
        }

        var start = idx + marker.Length;
        var end = start;
        while (end < context.Length && char.IsDigit(context[end]))
        {
            end++;
        }

        return uint.TryParse(context.AsSpan(start, end - start), out var value) ? value : null;
    }

    internal static int? TryParseIndex(string? context)
    {
        if (string.IsNullOrWhiteSpace(context))
        {
            return null;
        }

        const string marker = "Index=";
        var idx = context.IndexOf(marker, StringComparison.OrdinalIgnoreCase);
        if (idx < 0)
        {
            return null;
        }

        var start = idx + marker.Length;
        var end = start;
        while (end < context.Length && (char.IsDigit(context[end]) || context[end] == '-'))
        {
            end++;
        }

        return int.TryParse(context.AsSpan(start, end - start), out var value) ? value : null;
    }

    private void ThrowIfDisposed()
    {
        if (Volatile.Read(ref _disposed) != 0)
        {
            throw new ObjectDisposedException(nameof(SimConnectNetSession));
        }
    }

    private sealed record EngineProjection(
        int? EngineCount,
        int? EngineType,
        string GroupLabel,
        IReadOnlyList<SimConnectEngineSample> Engines,
        double PrimaryThrottleNormalized);
}

internal sealed class SimConnectNetSessionFactory : ISimConnectSessionFactory
{
    internal IMapTrafficFeed? Traffic { get; init; }
    internal IMapNavigationFeed? Navaids { get; init; }
    internal ICivilAirportFeed? Airports { get; init; }
    private readonly ISimVarCatalog _catalog;
    private readonly ISimVarAvailabilityTracker? _tracker;
    private readonly SimVarIndexLimits _limits;

    public SimConnectNetSessionFactory()
        : this(SimVarCatalog.Default, tracker: null, SimVarIndexLimits.Default)
    {
    }

    public SimConnectNetSessionFactory(
        ISimVarCatalog catalog,
        ISimVarAvailabilityTracker? tracker,
        SimVarIndexLimits? limits = null)
    {
        _catalog = catalog ?? throw new ArgumentNullException(nameof(catalog));
        _tracker = tracker;
        _limits = limits ?? SimVarIndexLimits.Default;
    }

    public ISimConnectSession Create(SimConnectTelemetryOptions options) =>
        new SimConnectNetSession(options, _catalog, _tracker, _limits) { Traffic = Traffic, Navaids = Navaids, Airports = Airports };
}
