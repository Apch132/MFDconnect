using MFDConnect.Shared.Models.SimConnectCatalog;
using MFDConnect.Shared.Models.Telemetry.Raw;

namespace MFDConnect.SimConnect.Acquisition;

// Immutable per sample. Raw cells retain just the clock and receipt, never this map.
internal sealed class NativeTimes(Dictionary<string, Observation> values, TimeProvider clock,
    int generation, DateTimeOffset? engineUtc, TimeSpan motionWindow)
{
    internal int Generation => generation;
    internal DateTimeOffset? EngineUtc => engineUtc;
    internal long MotionSequence => values[SimVarIds.Pitch].Sequence;
    internal long? MotionTick => values[SimVarIds.Pitch].Received?.Tick;

    internal TimeSpan Window(Field field) => field.Cadence switch
    {
        SimVarCollectionCadence.OnConnect or SimVarCollectionCadence.OnAircraftChanged => TimeSpan.MaxValue,
        SimVarCollectionCadence.Realtime => motionWindow,
        _ => SimVarCadenceSchedule.StaleThresholdOf(field.Cadence)
    };

    internal RawTelemetryValue<T> Stamp<T>(RawTelemetryValue<T> cell, string id, int? channel = null)
    {
        if (!values.TryGetValue(SimConnectCatalogValueBag.FormatKey(id, channel), out var o))
            return RawTelemetryValue<T>.Absent();
        if (o.State == ReadingState.Invalid) return RawTelemetryValue<T>.Invalid(o.Received?.Utc);
        if (o.Received is not { } rx)
            return o.State switch
            {
                ReadingState.Rejected => RawTelemetryValue<T>.Unsupported(),
                ReadingState.Timeout or ReadingState.Fault => RawTelemetryValue<T>.TemporarilyUnavailable(),
                _ => RawTelemetryValue<T>.Absent()
            };
        return cell with { ReceivedAtUtc = rx.Utc, Clock = clock, Tick = rx.Tick, Window = Window(o.Field) };
    }

    internal RawTelemetryValue<T> Aggregate<T>(RawTelemetryValue<T> cell, string id)
    {
        if (!cell.HasReceivedValue) return cell;
        if (!values.TryGetValue(SimVarIds.NumberOfEngines, out var count) || count.State != ReadingState.Valid)
            return RawTelemetryValue<T>.TemporarilyUnavailable();
        RawTelemetryValue<T> oldest = default;
        for (int i = 1; i <= count.Number; i++)
        {
            var part = Stamp(cell, id, i);
            if (!part.HasReceivedValue || values[SimConnectCatalogValueBag.FormatKey(id,i)].Number < 0
                && id == SimVarIds.EngFuelFlowPph) return RawTelemetryValue<T>.TemporarilyUnavailable();
            if (i == 1 || part.Tick < oldest.Tick) oldest = part;
        }
        return count.Number == 0 ? RawTelemetryValue<T>.Absent() : oldest;
    }

    internal RawTelemetryValue<DateTimeOffset> ClockValue(RawTelemetryValue<DateTimeOffset> cell, string id)
    {
        var tod = Stamp(cell, id);
        var absolute = Stamp(cell, SimVarIds.AbsoluteTime);
        if (!tod.HasReceivedValue) return absolute;
        return absolute.HasReceivedValue && absolute.Tick < tod.Tick ? absolute : tod;
    }
}
