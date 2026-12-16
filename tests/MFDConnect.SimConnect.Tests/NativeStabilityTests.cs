using MFDConnect.Shared.Models.SimConnectCatalog;
using MFDConnect.SimConnect.Acquisition;
using static MFDConnect.SimConnect.Tests.NativePlanTests;

namespace MFDConnect.SimConnect.Tests;

public sealed class NativeStabilityTests
{
    [Theory]
    [InlineData(SimVarIds.FuelTotalWeight, "FUEL TOTAL QUANTITY WEIGHT", "pounds")]
    [InlineData(SimVarIds.GearCenterIsOnGround, "GEAR IS ON GROUND:0", "bool")]
    [InlineData(SimVarIds.GearLeftIsOnGround, "GEAR IS ON GROUND:1", "bool")]
    [InlineData(SimVarIds.GearRightIsOnGround, "GEAR IS ON GROUND:2", "bool")]
    [InlineData(SimVarIds.PushbackWaitFlag, "PUSHBACK WAIT", "bool")]
    [InlineData(SimVarIds.PressureDiff, "PRESSURIZATION PRESSURE DIFFERENTIAL", "psf")]
    public void SdkWireNames(string id, string name, string unit)
    {
        var fields = BlockPlan.Initial(SimVarCatalog.Default).SelectMany(b => b.Fields).ToArray();
        var f = Assert.Single(fields, x => x.Id == id);
        Assert.Equal(name, f.Name);
        Assert.Equal(unit, f.Unit);
        Assert.DoesNotContain(fields, x => x.Id == SimVarIds.OxygenTotalPct);
    }

    [Fact]
    public void ThreeNamedRejectionsProduceOneRepairAndNoRetryOfRejectedFields()
    {
        var events = new List<(string Kind, string? Detail)>();
        var plan = new NativeAcquisition(SimVarCatalog.Default, SimVarIndexLimits.Default, TimeProvider.System,
            (_, _, kind, detail) => events.Add((kind,detail)));
        var api = new Link();
        api.Start(plan);
        int start = api.Calls.Count;
        var bad = api.Calls.Single(c => c.Fields.Contains("GEAR IS ON GROUND:0"));
        for (int i = 0; i < 3; i++)
        {
            int offset = bad.Fields.IndexOf($"GEAR IS ON GROUND:{i}");
            Assert.True(offset >= 0);
            plan.Fault(7, bad.Send - (uint)(bad.Fields.Count - offset), 2, T);
        }
        plan.Fault(3, bad.Send, uint.MaxValue, T);
        plan.Receive(bad.Packet(1), T);
        api.Flush(plan);
        var replacement = Assert.Single(api.Calls.Skip(start));
        Assert.DoesNotContain(replacement.Fields, x => x.StartsWith("GEAR IS ON GROUND"));
        plan.Receive(replacement.Packet(.4), T);
        Dictionary<string, Observation> values = [];
        plan.CopyTo(values);
        Assert.Equal(3, values.Values.Count(o => o.State == ReadingState.Rejected));
        Assert.Equal(.4, values[SimVarIds.GearCenterPosition].Number);
        Assert.Contains(events, e => e.Kind == "late_error" && e.Detail!.Contains("operation=request"));
        Assert.Contains(events, e => e.Kind == "retired_packet");
        Assert.DoesNotContain(events, e => e.Kind == "unmatched");
    }
}
