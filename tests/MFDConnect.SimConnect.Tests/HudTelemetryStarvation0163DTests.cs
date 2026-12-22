using MFDConnect.Shared;
using MFDConnect.Shared.Models.SimConnectCatalog;
using MFDConnect.SimConnect;

namespace MFDConnect.SimConnect.Tests;

/// <summary>
/// 016.3D — regression guards for slow-cadence starvation. The per-cycle budget stays small
/// (serialized SimConnect round-trips — enlarging it collapses the display cadence), and a
/// reservation inside <c>SelectDueBatch</c> guarantees Normal (wind) and Slow (temperature,
/// Zulu/Local time, QNH) cadences are sampled instead of being permanently outranked.
/// </summary>
public sealed class HudTelemetryStarvation0163DTests
{
    [Fact]
    public void ProductInfo_Is_0_16_3_5()
    {
        Assert.Equal("2.0.0", ProductInfo.Version);
    }

    [Fact]
    public void Cap_StaysModest_ToPreserveDisplayCadence()
    {
        // Reads are serialized; a large cap collapses the effective collection/display cadence.
        Assert.InRange(SimConnectMultiRateCollector.MaxDefinitionsPerCycle, 16, 24);
    }

    [Fact]
    public void Realtime_AlwaysFullyServed_UnderSaturation()
    {
        var due = BuildSaturatedDue(realtime: 9, fast: 26, normal: 10, slow: 6);

        var (batch, _) = SimConnectMultiRateCollector.SelectDueBatch(
            due, SimConnectMultiRateCollector.MaxDefinitionsPerCycle);

        Assert.Equal(9, batch.Count(d => d.Cadence == SimVarCollectionCadence.Realtime));
    }

    [Fact]
    public void NormalCadence_NotStarved_WhenRealtimeAndFastSaturate()
    {
        var due = BuildSaturatedDue(realtime: 9, fast: 26, normal: 10, slow: 0);

        var (batch, _) = SimConnectMultiRateCollector.SelectDueBatch(
            due, SimConnectMultiRateCollector.MaxDefinitionsPerCycle);

        Assert.Contains(batch, d => d.Cadence == SimVarCollectionCadence.Normal);
    }

    [Fact]
    public void SlowCadence_NotStarved_WhenRealtimeAndFastSaturate()
    {
        var due = BuildSaturatedDue(realtime: 9, fast: 26, normal: 0, slow: 6);

        var (batch, _) = SimConnectMultiRateCollector.SelectDueBatch(
            due, SimConnectMultiRateCollector.MaxDefinitionsPerCycle);

        Assert.Contains(batch, d => d.Cadence == SimVarCollectionCadence.Slow);
    }

    [Fact]
    public void Reservation_PrefersSlowest_WhenBothNormalAndSlowDue()
    {
        var due = BuildSaturatedDue(realtime: 9, fast: 26, normal: 10, slow: 6);

        var (batch, _) = SimConnectMultiRateCollector.SelectDueBatch(
            due, SimConnectMultiRateCollector.MaxDefinitionsPerCycle);

        // Slow is the rarest refresh — it must not be crowded out by Normal in the reservation.
        Assert.Contains(batch, d => d.Cadence == SimVarCollectionCadence.Slow);
    }

    [Fact]
    public void Budget_IsNeverExceeded()
    {
        var due = BuildSaturatedDue(realtime: 9, fast: 26, normal: 40, slow: 20);

        var (batch, deferred) = SimConnectMultiRateCollector.SelectDueBatch(
            due, SimConnectMultiRateCollector.MaxDefinitionsPerCycle);

        Assert.Equal(SimConnectMultiRateCollector.MaxDefinitionsPerCycle, batch.Count);
        Assert.Equal(due.Count - batch.Count, deferred);
        Assert.Equal(batch.Count, batch.Select(d => d.Id).Distinct().Count());
    }

    [Fact]
    public void EnginesGroup_NotStarved_UnderResidualBudgetOfSix()
    {
        // 016.7.1A — residual catalogue uses maxPerCycle=6. Alphabetically earlier controls.*
        // Fast winners must not permanently exclude Engines Fast (N1 / throttle / …).
        var due = new List<SimVarDefinition>();
        foreach (var id in new[]
        {
            "controls.aileron-trim-pct",
            "controls.brake-left-pct",
            "controls.brake-right-pct",
            "controls.elevator-trim",
            "controls.rudder-trim-pct",
            "engines.combustion",
            "engines.throttle",
            "engines.turb-n1",
            "engines.turb-n2",
            "flight.accel-body-z",
            "gear.center-position",
        })
        {
            var group = id.StartsWith("engines.", StringComparison.Ordinal)
                ? SimVarFunctionalGroup.Engines
                : SimVarFunctionalGroup.FlightControls;
            due.Add(new SimVarDefinition(
                Id: id,
                SimVarName: id.ToUpperInvariant(),
                Unit: "number",
                ValueKind: SimVarValueKind.Double,
                Group: group,
                Cadence: SimVarCollectionCadence.Fast,
                IsOptional: true));
        }

        due.Add(Def("weather.wind-velocity", SimVarCollectionCadence.Normal));

        var (batch, _) = SimConnectMultiRateCollector.SelectDueBatch(due, maxPerCycle: 6);

        Assert.Equal(6, batch.Count);
        Assert.Contains(batch, d => d.Group == SimVarFunctionalGroup.Engines);
        Assert.Contains(batch, d => d.Id.StartsWith("engines.", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void WeatherAndTime_SimVars_ArePeriodicallyCollectible()
    {
        var catalog = SimVarCatalog.Default;
        foreach (var id in new[]
        {
            SimVarIds.AmbientWindVelocity,
            SimVarIds.AmbientWindDirection,
            SimVarIds.AmbientTemperature,
            SimVarIds.ZuluTime,
            SimVarIds.LocalTime,
        })
        {
            Assert.True(catalog.TryGet(id, out var def), $"{id} missing from catalog.");
            Assert.True(
                SimVarCadenceSchedule.IsPeriodic(def!.Cadence),
                $"{id} must be on a periodic cadence to surface without an explicit request.");
        }
    }

    private static List<SimVarDefinition> BuildSaturatedDue(int realtime, int fast, int normal, int slow)
    {
        var due = new List<SimVarDefinition>();
        for (var i = 0; i < realtime; i++)
        {
            due.Add(Def($"rt.{i:00}", SimVarCollectionCadence.Realtime));
        }

        for (var i = 0; i < fast; i++)
        {
            due.Add(Def($"fast.{i:00}", SimVarCollectionCadence.Fast));
        }

        for (var i = 0; i < normal; i++)
        {
            due.Add(Def($"norm.{i:00}", SimVarCollectionCadence.Normal));
        }

        for (var i = 0; i < slow; i++)
        {
            due.Add(Def($"slow.{i:00}", SimVarCollectionCadence.Slow));
        }

        return due;
    }

    private static SimVarDefinition Def(string id, SimVarCollectionCadence cadence) =>
        new(
            Id: id,
            SimVarName: id.ToUpperInvariant(),
            Unit: "number",
            ValueKind: SimVarValueKind.Double,
            Group: SimVarFunctionalGroup.WeatherEnvironment,
            Cadence: cadence,
            IsOptional: true);
}
