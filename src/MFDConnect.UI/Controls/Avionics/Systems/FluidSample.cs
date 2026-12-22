using System.Numerics;
using MFDConnect.Shared.Models.AircraftState;
using MFDConnect.Shared.Models.Telemetry;
using static System.Math;

namespace MFDConnect.UI.Controls.Avionics.Systems;

internal readonly record struct FluidTank(double? Level, double? Gallons);
internal readonly record struct FluidFeed(double? PoundsPerHour, double? Rpm);

// A read-only view over the same AircraftState as the systems projectors. All
// estimated motion is local to this presentation. Never promote stale cells.
internal sealed record FluidSample
{
    internal int Generation { get; init; }
    internal string? Aircraft { get; init; }
    internal DateTimeOffset Stamp { get; init; }
    internal double? Bank { get; init; }
    internal double? Pitch { get; init; }
    internal double? Speed { get; init; }
    internal double? Heading { get; init; }
    internal double? Load { get; init; }
    internal FluidTank Left { get; init; }
    internal FluidTank Right { get; init; }
    internal FluidTank Center { get; init; }
    internal FluidTank Total { get; init; }
    internal double? Capacity { get; init; }
    internal double? Pounds { get; init; }
    internal double? Rate { get; init; }
    internal double? Reservoir { get; init; }
    internal double? PressurePsf { get; init; }
    internal bool? Pump { get; init; }
    internal bool? HydraulicSwitch { get; init; }
    internal int? Crossfeed { get; init; }
    internal int? Engines { get; init; }
    internal FluidFeed First { get; init; }
    internal FluidFeed Second { get; init; }
    internal bool Piston { get; init; }

    internal static FluidSample? Read(AircraftState? s, DateTimeOffset now)
    {
        if (s?.Systems is not { } systems ||
            s.Meta.ConnectionState is not (SimulatorConnectionState.Connected or SimulatorConnectionState.Degraded) ||
            s.Meta.Availability is AircraftStateAvailability.None or AircraftStateAvailability.Unavailable ||
            now - (s.Metadata.SourceCapturedAtUtc ?? s.Metadata.PublishedAtUtc) > TimeSpan.FromSeconds(2))
            return null;

        static T? Current<T>(TelemetryValue<T> cell) where T : struct =>
            cell.Quality == TelemetryValueQuality.Current ? cell.Value : null;
        static double? Value(TelemetryValue<double> cell) =>
            Current(cell) is double v && double.IsFinite(v) ? v : null;
        static double? Positive(TelemetryValue<double> cell) => Value(cell) is double v && v >= 0 ? v : null;
        static double? Level(TelemetryValue<double> cell) => Positive(cell) switch
        {
            <= 1 and double v => v,
            <= 100 and double v => v / 100,
            _ => null
        };

        var f = systems.Fuel;
        var h = systems.Hydraulics;
        var qty = Positive(f.TotalQuantityGallons);
        var cap = Positive(f.TotalCapacityGallons);
        var channels = s.Engines.ChannelsOrEmpty;
        FluidFeed Feed(int i) => i >= channels.Length ? default :
            new(Positive(channels[i].FuelFlowPph), Positive(channels[i].Rpm));
        return new()
        {
            Generation = s.Metadata.AcquisitionGeneration,
            Aircraft = s.Identity.AircraftTitle.Value,
            Stamp = s.Metadata.SourceCapturedAtUtc ?? s.Metadata.PublishedAtUtc,
            Bank = -Value(s.Attitude.BankDegrees),
            Pitch = -Value(s.Attitude.PitchDegrees),
            Speed = Positive(s.Speeds.GroundSpeedKnots),
            Heading = Value(s.Attitude.HeadingTrueDegrees),
            Load = Value(systems.Dynamics.GForce),
            Left = new(Level(f.LeftMainLevel), Positive(f.LeftMainQuantity)),
            Right = new(Level(f.RightMainLevel), Positive(f.RightMainQuantity)),
            Center = new(Level(f.CenterLevel), Positive(f.CenterQuantity)),
            Total = new(cap > 0 && qty <= cap ? qty / cap : Level(f.PercentFull), qty),
            Capacity = cap, Pounds = Positive(f.TotalWeightPounds), Rate = Positive(f.TotalFlowPoundsPerHour),
            Reservoir = Level(h.HydraulicReservoirPct), PressurePsf = Positive(h.HydraulicPressure),
            Pump = Current(f.AnyFuelPumpOn), HydraulicSwitch = Current(h.HydraulicPumpSwitch),
            Crossfeed = Current(f.Crossfeed), Engines = Current(s.Engines.EngineCount),
            First = Feed(0), Second = Feed(1), Piston = Current(s.Engines.EngineType) == 0
        };
    }
}

internal sealed class FluidMotion
{
    private FluidSample? _previous;
    private double _turn, _surge;
    internal Vector3 Read(FluidSample sample, bool reset)
    {
        const double rad = PI / 180, knotsToG = .514444 / 9.80665;
        var old = _previous;
        double dt = old == null ? 0 : (sample.Stamp - old.Stamp).TotalSeconds;
        if (reset || old == null || dt < 0 || dt > .4)
        {
            _turn = _surge = 0;
            _previous = sample;
        }
        else if (dt >= .008)
        {
            double filter = 1 - Exp(-dt / .1);
            double turn = sample.Heading is double hdg && old.Heading is double prev && sample.Speed is double speed
                ? IEEERemainder(hdg - prev, 360) * rad * speed * knotsToG / dt : 0;
            double surge = (sample.Speed - old.Speed ?? 0) * knotsToG / dt;
            _turn += (Clamp(turn, -3, 3) - _turn) * filter;
            _surge += (Clamp(surge, -2, 2) - _surge) * filter;
            _previous = sample;
        }
        // In a steady coordinated turn, horizontal centripetal acceleration
        // projected onto the wing offsets the lateral component of gravity.
        double bank = (sample.Bank ?? 0) * rad, pitch = (sample.Pitch ?? 0) * rad;
        double lateral = Sin(bank) * Cos(pitch) - _turn * Cos(bank);
        double normal = sample.Load ?? (Cos(bank) * Cos(pitch) + _turn * Sin(bank));
        return new((float)Clamp(lateral, -2, 2), (float)Clamp(normal, .12, 2.45),
            (float)Clamp(Sin(pitch) + _surge, -2, 2));
    }
}
