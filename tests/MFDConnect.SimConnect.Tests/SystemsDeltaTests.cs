using MFDConnect.Core.SimConnectCatalog;
using MFDConnect.Shared.Models.SimConnectCatalog;
using MFDConnect.SimConnect.Acquisition;
namespace MFDConnect.SimConnect.Tests;

public class SystemsDeltaTests
{
    [Fact]
    public void Optional_fields_are_unique_and_indexed_engine_count_is_respected()
    {
        var catalog = SimVarCatalog.Default;
        var fields = BlockPlan.Initial(catalog).SelectMany(b => b.Fields).ToArray();
        foreach (var id in new[] {SimVarIds.Nav2StandbyMhz, SimVarIds.NavHasDme, SimVarIds.TransponderIdent,
            SimVarIds.NavToFrom, SimVarIds.Backcourse, SimVarIds.YawDamper, SimVarIds.MachTarget,
            SimVarIds.GearWarning, SimVarIds.HydraulicPumpSwitch, SimVarIds.UnlimitedFuel})
            Assert.Single(fields, f => f.Id == id && f.Cadence == SimVarCollectionCadence.Slow);
        Assert.Equal("NAV STANDBY FREQUENCY:2", fields.Single(f => f.Id == SimVarIds.Nav2StandbyMhz).Name);
        var engines = BlockPlan.Indexed(catalog,false,2).SelectMany(b=>b.Fields).Where(f=>f.Id==SimVarIds.ConditionDetent);
        Assert.Equal(new int?[] {1,2}, engines.Select(f=>f.Channel));
    }

    [Fact]
    public void Missing_timed_out_and_false_are_distinct()
    {
        var at = DateTimeOffset.UtcNow;
        var bag = new SimConnectCatalogValueBag();
        var missing = SimConnectSystemsProjector.FromBag(bag,at);
        Assert.Null(missing.UnlimitedFuel);
        Assert.True(double.IsNaN(missing.Nav2StandbyMhz));
        void Set(string id, double value, bool expired=false) =>
            bag.Set(new SimConnectCatalogCachedValue(id,id,null,value,at,expired,null));
        Set(SimVarIds.UnlimitedFuel,0);
        Set(SimVarIds.Nav2StandbyMhz,112.55);
        Set(SimVarIds.TransponderIdent,1);
        Set(SimVarIds.YawDamper,0);
        Set(SimVarIds.Backcourse,1);
        Set(SimVarIds.MachTarget,0.78);
        Set(SimVarIds.HydraulicPumpSwitch,0);
        Set(SimVarIds.GearWarning,0);
        var s = SimConnectSystemsProjector.FromBag(bag,at);
        Assert.False(s.UnlimitedFuel);
        Assert.Equal(112.55,s.Nav2StandbyMhz);
        Assert.True(s.TransponderIdent);
        Assert.False(s.YawDamper);
        Assert.True(s.Backcourse);
        Assert.Equal(0.78,s.MachTarget);
        Assert.False(s.HydraulicPumpSwitch);
        Assert.Equal(0,s.GearWarning);
        Set(SimVarIds.UnlimitedFuel,1,true);
        Assert.Null(SimConnectSystemsProjector.FromBag(bag,at).UnlimitedFuel);
    }
}
