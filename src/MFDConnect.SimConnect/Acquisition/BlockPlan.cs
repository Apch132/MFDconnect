using MFDConnect.Shared.Contracts;
using MFDConnect.Shared.Models.SimConnectCatalog;

namespace MFDConnect.SimConnect.Acquisition;

internal sealed record Field(string Id, string Name, string Unit, SimVarValueKind Kind,
    SimVarCollectionCadence Cadence, int? Channel = null)
{
    internal string Key { get; } = SimConnectCatalogValueBag.FormatKey(Id, Channel);
    internal int Size => Kind == SimVarValueKind.String ? 256 : 8;
    internal static Field From(SimVarDefinition d, int? channel = null) =>
        new(d.Id, d.ResolveSimVarName(channel), d.Unit, d.ValueKind, d.Cadence, channel);
}

internal sealed record BlockPlan(string Name, WirePeriod Period, Field[] Fields)
{
    internal int Size { get; } = Fields.Sum(f => f.Size);
    internal const string Agl = "motion.agl";

    internal static IEnumerable<BlockPlan> Initial(ISimVarCatalog catalog)
    {
        static Field Motion(string id, string name, string unit) =>
            new(id, name, unit, SimVarValueKind.Double, SimVarCollectionCadence.Realtime);
        Field From(string id) => Field.From(catalog.All.First(d => d.Id == id));
        // Preserve the wire order exercised by the Windows decision bench.
        BlockPlan[] primary =
        [
            new("Realtime", WirePeriod.Visual, [
                Motion(SimVarIds.Pitch, "PLANE PITCH DEGREES", "degrees"),
                Motion(SimVarIds.Bank, "PLANE BANK DEGREES", "degrees"),
                Motion(SimVarIds.HeadingTrue, "PLANE HEADING DEGREES TRUE", "degrees"),
                Motion(SimVarIds.HeadingMagnetic, "PLANE HEADING DEGREES MAGNETIC", "degrees"),
                Motion(SimVarIds.IndicatedAirspeed, "AIRSPEED INDICATED", "knots"),
                Motion(SimVarIds.TrueAirspeed, "AIRSPEED TRUE", "knots"),
                Motion(SimVarIds.AltitudeAglOrMsl, "PLANE ALTITUDE", "feet"),
                From(SimVarIds.IndicatedAltitude),
                Motion(SimVarIds.VerticalSpeed, "VERTICAL SPEED", "feet per minute"),
                From(SimVarIds.AngleOfAttack), From(SimVarIds.GForce),
                Motion(SimVarIds.Latitude, "PLANE LATITUDE", "degrees"),
                Motion(SimVarIds.Longitude, "PLANE LONGITUDE", "degrees")]),
            new("Fast", WirePeriod.Visual, [
                Motion(SimVarIds.GroundSpeed, "GROUND VELOCITY", "knots"),
                From(SimVarIds.Mach), From(SimVarIds.RadioHeight),
                Motion(Agl, "PLANE ALT ABOVE GROUND", "feet"), From(SimVarIds.PressureAltitude)]),
            new("Environment", WirePeriod.Second, [
                From(SimVarIds.AmbientTemperature), From(SimVarIds.SeaLevelPressure),
                From(SimVarIds.LocalTime), From(SimVarIds.ZuluTime)]),
            new("Surface", WirePeriod.Visual, [
                new(SimVarIds.OnGround,"SIM ON GROUND","bool",SimVarValueKind.Bool,SimVarCollectionCadence.Fast)])
        ];
        foreach (var b in primary) yield return b;
        var covered = primary.SelectMany(b => b.Fields).Select(f => f.Id).ToHashSet();
        // One independent one-shot per discovery item. No all-or-nothing pending flag.
        foreach (var d in catalog.All.Where(d => d.Cadence is SimVarCollectionCadence.OnConnect
                     or SimVarCollectionCadence.OnAircraftChanged))
            yield return new(d.Id, WirePeriod.Once, [Field.From(d)]);
        foreach (var b in Groups(Eligible(catalog).Where(d => !d.IsIndexed && !covered.Contains(d.Id)), null))
            yield return b;
    }

    private static IEnumerable<SimVarDefinition> Eligible(ISimVarCatalog c) =>
        c.All.Where(d => d.Group != SimVarFunctionalGroup.BalloonSpecialAircraft &&
                         SimVarCadenceSchedule.IsPeriodic(d.Cadence));

    internal static IEnumerable<BlockPlan> Indexed(ISimVarCatalog catalog, bool payload, int count)
    {
        var definitions = Eligible(catalog).Where(d => d.IsIndexed &&
            (d.Group == SimVarFunctionalGroup.WeightPayloadCg) == payload).ToArray();
        for (int channel = 1; channel <= count; channel++)
            foreach (var b in Groups(definitions, channel)) yield return b;
    }

    private static IEnumerable<BlockPlan> Groups(IEnumerable<SimVarDefinition> entries, int? channel)
    {
        foreach (var g in entries.GroupBy(d => (d.Group, d.Cadence, Text: d.ValueKind == SimVarValueKind.String)))
        {
            var period = g.Key.Cadence == SimVarCollectionCadence.Slow ? WirePeriod.Second : WirePeriod.Visual;
            foreach (var chunk in g.Chunk(8))
                yield return new($"{g.Key.Group}.{g.Key.Cadence}.{channel}.{chunk[0].Id}",
                    period, chunk.Select(d => Field.From(d, channel)).ToArray());
        }
    }
}
