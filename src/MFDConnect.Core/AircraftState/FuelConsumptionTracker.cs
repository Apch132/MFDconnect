using MFDConnect.Shared.Contracts;
using MFDConnect.Shared.Models.AircraftState;
using MFDConnect.Shared.Models.Fuel;
using MFDConnect.Shared.Models.Telemetry;

namespace MFDConnect.Core.Aircraft;

/// <summary>
/// Sliding-window fuel flow / ground-speed tracker (009.7A).
/// Observes <see cref="IAircraftStateService"/> publishes; does not mutate AircraftState.
/// </summary>
public sealed class FuelConsumptionTracker : IFuelConsumptionTracker, IFuelRangeEstimateProvider
{
    private readonly FuelConsumptionOptions _options;
    private readonly object _gate = new();
    private readonly Queue<TimedSample> _flowSamples = new();
    private readonly Queue<TimedSample> _gsSamples = new();
    private readonly IDisposable? _subscription;

    private string? _identityKey;
    private DateTimeOffset? _windowStart;
    private FuelConsumptionSnapshot _snapshot;

    public FuelConsumptionTracker(
        IAircraftStateService aircraft,
        FuelConsumptionOptions? options = null)
    {
        ArgumentNullException.ThrowIfNull(aircraft);
        _options = options ?? new FuelConsumptionOptions();
        _snapshot = EmptySnapshot(DateTimeOffset.UtcNow);
        _subscription = aircraft.Subscribe(Observe);
    }

    /// <summary>Test / manual construction without auto-subscribe.</summary>
    public FuelConsumptionTracker(FuelConsumptionOptions? options = null)
    {
        _options = options ?? new FuelConsumptionOptions();
        _snapshot = EmptySnapshot(DateTimeOffset.UtcNow);
        _subscription = null;
    }

    public FuelConsumptionSnapshot Snapshot
    {
        get
        {
            lock (_gate)
            {
                return _snapshot;
            }
        }
    }

    public FuelRangeEstimate CurrentEstimate => Snapshot.RangeEstimate;

    FuelRangeEstimate IFuelRangeEstimateProvider.Current => CurrentEstimate;

    public event EventHandler? Changed;

    public void Observe(AircraftState state)
    {
        ArgumentNullException.ThrowIfNull(state);

        FuelConsumptionSnapshot published;
        lock (_gate)
        {
            if (ShouldResetSession(state))
            {
                ClearSamples_NoLock();
                _identityKey = null;
                _windowStart = null;
                published = EmptySnapshot(state.Metadata.PublishedAtUtc);
                _snapshot = published;
            }
            else
            {
                var identity = BuildIdentityKey(state);
                if (_identityKey is not null
                    && !string.Equals(_identityKey, identity, StringComparison.Ordinal))
                {
                    ClearSamples_NoLock();
                    _windowStart = null;
                }

                _identityKey = identity;

                var at = state.Metadata.PublishedAtUtc;
                _windowStart ??= at;

                var fuel = state.Systems?.Fuel;
                var instantFlow = TryReadFlow(fuel?.TotalFlowPoundsPerHour);
                if (instantFlow is { } flow)
                {
                    _flowSamples.Enqueue(new TimedSample(at, flow));
                }

                var gs = TryReadGroundSpeed(state.Speeds.GroundSpeedKnots);
                if (gs is { } groundSpeed)
                {
                    _gsSamples.Enqueue(new TimedSample(at, groundSpeed));
                }

                Trim_NoLock(at);
                var sampleDuration = at - (_windowStart ?? at);
                if (sampleDuration < TimeSpan.Zero)
                {
                    sampleDuration = TimeSpan.Zero;
                }

                var shortAvg = MeanInWindow_NoLock(_flowSamples, at, _options.ShortWindow);
                var stabilizedAvg = MeanInWindow_NoLock(_flowSamples, at, _options.StabilizedWindow);
                var gsAvg = MeanInWindow_NoLock(_gsSamples, at, _options.StabilizedWindow)
                            ?? MeanInWindow_NoLock(_gsSamples, at, _options.ShortWindow);

                var estimate = BuildEstimate_NoLock(
                    at,
                    sampleDuration,
                    fuel,
                    shortAvg,
                    stabilizedAvg,
                    gsAvg);

                published = new FuelConsumptionSnapshot(
                    UpdatedAt: at,
                    InstantFlowPoundsPerHour: instantFlow,
                    ShortAverageFlowPoundsPerHour: shortAvg,
                    StabilizedAverageFlowPoundsPerHour: stabilizedAvg,
                    GroundSpeedAverageKnots: gsAvg,
                    SampleDuration: sampleDuration,
                    RangeEstimate: estimate);
                _snapshot = published;
            }
        }

        Changed?.Invoke(this, EventArgs.Empty);
    }

    public void Reset()
    {
        lock (_gate)
        {
            ClearSamples_NoLock();
            _identityKey = null;
            _windowStart = null;
            _snapshot = EmptySnapshot(DateTimeOffset.UtcNow);
        }

        Changed?.Invoke(this, EventArgs.Empty);
    }

    public void Dispose()
    {
        _subscription?.Dispose();
    }

    private bool ShouldResetSession(AircraftState state)
    {
        var connection = state.Meta.ConnectionState;
        if (connection is SimulatorConnectionState.Stopped or SimulatorConnectionState.Faulted)
        {
            return true;
        }

        if (state.Meta.Availability == AircraftStateAvailability.None)
        {
            return true;
        }

        return false;
    }

    private static string BuildIdentityKey(AircraftState state)
    {
        var title = state.Identity.AircraftTitle.HasValue
            ? state.Identity.AircraftTitle.Value
            : state.Identity.Title.HasValue
                ? state.Identity.Title.Value
                : string.Empty;
        var atc = state.Identity.AtcId.HasValue ? state.Identity.AtcId.Value : string.Empty;
        return title + "\u001f" + atc;
    }

    private double? TryReadFlow(TelemetryValue<double>? cell)
    {
        if (cell is not { } tv || !tv.HasValue)
        {
            return null;
        }

        var v = tv.Value;
        if (!double.IsFinite(v) || v < 0.0 || v > _options.MaxPlausibleFlowPph)
        {
            return null;
        }

        return v;
    }

    private static double? TryReadGroundSpeed(TelemetryValue<double> cell)
    {
        if (!cell.HasValue)
        {
            return null;
        }

        var v = cell.Value;
        if (!double.IsFinite(v) || v < 0.0)
        {
            return null;
        }

        return v;
    }

    private void Trim_NoLock(DateTimeOffset now)
    {
        var keep = _options.StabilizedWindow;
        if (keep < _options.ShortWindow)
        {
            keep = _options.ShortWindow;
        }

        TrimQueue(_flowSamples, now, keep);
        TrimQueue(_gsSamples, now, keep);
    }

    private static void TrimQueue(Queue<TimedSample> queue, DateTimeOffset now, TimeSpan keep)
    {
        while (queue.Count > 0 && now - queue.Peek().At > keep)
        {
            queue.Dequeue();
        }
    }

    private static double? MeanInWindow_NoLock(
        Queue<TimedSample> samples,
        DateTimeOffset now,
        TimeSpan window)
    {
        if (samples.Count == 0 || window <= TimeSpan.Zero)
        {
            return null;
        }

        var sum = 0.0;
        var count = 0;
        foreach (var sample in samples)
        {
            if (now - sample.At > window)
            {
                continue;
            }

            sum += sample.Value;
            count++;
        }

        return count > 0 ? sum / count : null;
    }

    private FuelRangeEstimate BuildEstimate_NoLock(
        DateTimeOffset at,
        TimeSpan sampleDuration,
        AircraftFuel? fuel,
        double? shortAvg,
        double? stabilizedAvg,
        double? gsAvg)
    {
        var unlimitedKnowledge = fuel?.UnlimitedFuelMode switch
        {
            { Quality: TelemetryValueQuality.Current, Value: true } => UnlimitedFuelKnowledge.Unlimited,
            { Quality: TelemetryValueQuality.Current, Value: false } => UnlimitedFuelKnowledge.Limited,
            _ => UnlimitedFuelKnowledge.Unknown
        };

        if (unlimitedKnowledge == UnlimitedFuelKnowledge.Unlimited)
        {
            return FuelRangeEstimate.Unlimited(at, sampleDuration);
        }

        if (sampleDuration < _options.MinObservationForEndurance)
        {
            return FuelRangeEstimate.Unavailable(at, sampleDuration, unlimitedKnowledge);
        }

        var usableGallons = fuel is not null && fuel.SelectedQuantityGallons.HasValue
            ? fuel.SelectedQuantityGallons.Value
            : (double?)null;

        if (usableGallons is null || usableGallons.Value < 0.0 || !double.IsFinite(usableGallons.Value))
        {
            return FuelRangeEstimate.Unavailable(at, sampleDuration, unlimitedKnowledge);
        }

        var density = TryDensityLbPerGal(fuel);
        if (density is null || density.Value <= 0.0)
        {
            // Cannot mix gallons usable with lb/h flow without density.
            return FuelRangeEstimate.Unavailable(at, sampleDuration, unlimitedKnowledge);
        }

        string basis;
        double? avgFlowPph;
        if (stabilizedAvg is { } stab && stab > 0.0)
        {
            avgFlowPph = stab;
            basis = FuelRangeEstimateBasis.AvgStabilized;
        }
        else if (shortAvg is { } shortFlow && shortFlow > 0.0)
        {
            avgFlowPph = shortFlow;
            basis = FuelRangeEstimateBasis.AvgShort;
        }
        else
        {
            return FuelRangeEstimate.Unavailable(at, sampleDuration, unlimitedKnowledge);
        }

        var flowGalPerHour = avgFlowPph.Value / density.Value;
        if (!double.IsFinite(flowGalPerHour) || flowGalPerHour <= 0.0)
        {
            return FuelRangeEstimate.Unavailable(at, sampleDuration, unlimitedKnowledge);
        }

        var enduranceHours = usableGallons.Value / flowGalPerHour;
        if (!double.IsFinite(enduranceHours) || enduranceHours < 0.0)
        {
            return FuelRangeEstimate.Unavailable(at, sampleDuration, unlimitedKnowledge);
        }

        // Never emit infinity.
        if (double.IsInfinity(enduranceHours))
        {
            return FuelRangeEstimate.Unavailable(at, sampleDuration, unlimitedKnowledge);
        }

        var endurance = TimeSpan.FromHours(enduranceHours);
        double? rangeNm = null;
        if (gsAvg is { } gs
            && double.IsFinite(gs)
            && gs >= _options.MinGroundSpeedKnotsForRange)
        {
            rangeNm = enduranceHours * gs;
            if (!double.IsFinite(rangeNm.Value) || rangeNm.Value < 0.0)
            {
                rangeNm = null;
            }
        }

        return new FuelRangeEstimate(
            IsAvailable: true,
            Endurance: endurance,
            RangeNauticalMiles: rangeNm,
            Basis: basis,
            Confidence: FuelRangeEstimateConfidence.Estimated,
            SampleDuration: sampleDuration,
            IsUnlimitedFuel: false,
            UpdatedAt: at,
            UnlimitedKnowledge: unlimitedKnowledge);
    }

    private static double? TryDensityLbPerGal(AircraftFuel? fuel)
    {
        if (fuel is null
            || !fuel.TotalWeightPounds.HasValue
            || !fuel.TotalQuantityGallons.HasValue)
        {
            return null;
        }

        var weight = fuel.TotalWeightPounds.Value;
        var qty = fuel.TotalQuantityGallons.Value;
        if (!double.IsFinite(weight) || !double.IsFinite(qty) || qty <= 0.0 || weight < 0.0)
        {
            return null;
        }

        var density = weight / qty;
        return double.IsFinite(density) && density > 0.0 ? density : null;
    }

    private void ClearSamples_NoLock()
    {
        _flowSamples.Clear();
        _gsSamples.Clear();
    }

    private static FuelConsumptionSnapshot EmptySnapshot(DateTimeOffset at) =>
        new(
            UpdatedAt: at,
            InstantFlowPoundsPerHour: null,
            ShortAverageFlowPoundsPerHour: null,
            StabilizedAverageFlowPoundsPerHour: null,
            GroundSpeedAverageKnots: null,
            SampleDuration: TimeSpan.Zero,
            RangeEstimate: FuelRangeEstimate.Unavailable(at));

    private readonly record struct TimedSample(DateTimeOffset At, double Value);
}
