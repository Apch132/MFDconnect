using MFDConnect.Shared.Models.Builder;
using MFDConnect.Core.Aircraft;
using MFDConnect.Core.Builder;
using MFDConnect.Core.Keymap;
using MFDConnect.Core.Layout;
using MFDConnect.Core.Navigation;
using MFDConnect.Shared.Models.AircraftState;
using MFDConnect.Shared.Models.LayoutBuilder;
using MFDConnect.Shared.Models.Mfd;
using MFDConnect.Shared.Models.Telemetry;
using static MFDConnect.Shared.Models.Mfd.MfdNavigationFunctionIds;

namespace MFDConnect.Core.Tests;

public class EngineMonitorTests
{
    static TelemetryValue<T> Now<T>(T value) => TelemetryValue<T>.Current(value, DateTimeOffset.UtcNow);
    static AircraftEngines Data(int type, AircraftEngineChannel channel) =>
        new(Now(2), [], [Now(true), Now(false)], [Now(.8), Now(.7)], EngineType: Now(type),
            Channels: [channel, AircraftEngineChannel.Empty], RotorRpmPct: Now(.95), TailRotorPitchPct: Now(-.085));

    [Theory]
    [InlineData(0, PropulsionFamily.Piston, "RPM")]
    [InlineData(1, PropulsionFamily.Jet, "N1")]
    [InlineData(3, PropulsionFamily.Helicopter, "Nr")]
    [InlineData(5, PropulsionFamily.Turboprop, "TRQ")]
    public void FamilyAndUnits(int type, PropulsionFamily family, string first)
    {
        var d = new AircraftEngineChannel(EgtRankine: Now(540d), IttRankine: Now(720d), FuelFlowPph: Now(100d),
            OilPressurePsi: Now(0d), ConditionDetent: Now(2d), PropRpm: Now(1710d), N1Percent: Now(81d))
        {
            Transmission16K = Now(45d * 16384),
            TurbineTemp16K = Now(617d * 16384),
            OilQuantity = Now(.86),
            PrimaryNozzle = Now(.32),
            BladeAngle = Now(Math.PI / 6),
            MagLeft = Now(true),
            MagRight = Now(false)
        };
        var p = EngineMonitor.Project(Data(type, d), 0)!;
        Assert.Equal(family, p.Family);
        Assert.Equal(first, p.Main[0].Label);
        Assert.Equal(4, p.Main.Length);
        Assert.Equal(6, p.Left.Length);
        Assert.Equal(6, p.Right.Length);
        Assert.Equal(9, p.Flags.Length);
        Assert.Equal(45.359237, p.Right.Single(m => m.Label == "FUEL FLOW").Value!.Value, 6);
        Assert.Equal(0, p.Right[0].Value);
        Assert.Equal("NO COMB", p.Summary[1].State);
        if (type == 3)
        {
            Assert.Equal(95, p.Main[0].Value);
            Assert.Equal(617, p.Main[2].Value);
            Assert.Equal(45, p.Right[3].Value);
            Assert.Null(p.Motion.SecondaryRotor);
        }
        else Assert.Equal(86, p.Right[2].Value);
        if (type == 1)
        {
            Assert.Equal(26.85, p.Main[2].Value!.Value, 5);
            Assert.Equal(32, p.Left[4].Value);
            Assert.Null(p.Motion.High);
        }
        if (type == 5)
        {
            Assert.Equal("HI", p.Flags[6].Value);
            Assert.Equal(30, p.Left[4].Value!.Value, 5);
            Assert.Equal(1710, p.Main[3].Value);
        }
        if (type == 0) Assert.Equal(("ON", "OFF"), (p.Flags[2].Value, p.Flags[6].Value));
    }

    [Fact]
    public void FireAndFailureAreIndependentAndVisibleAcrossEngines()
    {
        var source = Data(1, new AircraftEngineChannel(Afterburner: Now(true), EgtRankine: Now(3000d))
        { Fire = Now(true), GeneralFailed = Now(true), EngineFailed = Now(false) });
        var p = EngineMonitor.Project(source, 1)!;
        Assert.Equal(["FIRE", "FAIL"], p.Summary[0].Alerts);
        Assert.False(p.Motion.Fire);
        Assert.True(EngineMonitor.Project(source, 0)!.Motion.Fire);
        var absent = source.Channels[0] with { Fire = TelemetryValue<bool>.Stale(true, DateTimeOffset.UtcNow), GeneralFailed = default };
        p = EngineMonitor.Project(Data(1, absent), 0)!;
        Assert.False(p.Motion.Fire);
        Assert.Empty(p.Summary[0].Alerts);
        Assert.Equal("N/A", p.Flags[3].Value);
        Assert.Null(p.Right[0].Value);
        Assert.Null(p.Main[0].Value);
        Assert.Null(EngineMonitor.Project(source with { EngineCount = default }, 0));
        Assert.Null(EngineMonitor.Project(source with { EngineType = Now(9) }, 0));
        Assert.Null(EngineMonitor.Project(source with { EngineCount = Now(5) }, 0));
    }

    [Fact]
    public void ReferenceAndOilWarningsRequireFreshSources()
    {
        var channel = new AircraftEngineChannel(EgtRankine: Now(1800d), OilTemperatureRankine: Now(720d))
        {
            MaxEgtRankine = Now(1600d),
            MaxOilRankine = Now(700d),
            OilWarning = Now(true),
            EngineFailed = Now(false)
        };
        var monitor = EngineMonitor.Project(Data(1, channel), 0)!;
        Assert.Equal(["OIL > REF", "EGT > REF"], monitor.Summary[0].Alerts);
        Assert.Equal(EngineTone.Caution, monitor.Flags[5].Tone);
        Assert.Equal("N/A", monitor.Flags[4].Value);
        channel = channel with
        {
            MaxOilRankine = default,
            MaxEgtRankine = TelemetryValue<double>.Stale(1500d, DateTimeOffset.UtcNow),
            OilWarning = default,
            GeneralFailed = Now(false)
        };
        monitor = EngineMonitor.Project(Data(1, channel), 0)!;
        Assert.Empty(monitor.Summary[0].Alerts);
        Assert.Null(monitor.OilWarning);
        Assert.Equal("CLR", monitor.Flags[4].Value);
    }

    [Fact]
    public void TwoDisplaysAndGeneration()
    {
        var a = new EngineSelection();
        var b = new EngineSelection();
        foreach (var v in new[] { a, b }) v.Observe(1, PropulsionFamily.Jet, 4);
        Assert.True(a.Invoke(Engine4)); Assert.True(a.Invoke(EngineSystems));
        Assert.Equal(3, a.Index); Assert.Equal(0, b.Index); Assert.False(b.Systems);
        Assert.Equal("MAIN", a.Actions().Last().Label);
        Assert.True(a.Invoke("engine.return-main")); Assert.Equal(3, a.Index);
        a.Observe(1, PropulsionFamily.Jet, 2);
        Assert.Equal(0, a.Index); Assert.False(a.Invoke(Engine3));
        Assert.True(a.Invoke(Engine2));
        a.Observe(2, PropulsionFamily.Jet, 2);
        Assert.Equal(0, a.Index);
        a.Observe(3, PropulsionFamily.Unknown, 0);
        Assert.Empty(a.Actions()); Assert.False(a.Invoke(Engine1));
    }

    [Theory]
    [InlineData(0, "RPM", "CHT")]
    [InlineData(5, "TRQ", "TURB T")]
    public void CategorySelectsRotorcraftEvenWithStoppedRotor(int type, string power, string thermal)
    {
        var data = Data(type, new AircraftEngineChannel { Category = Now("Helicopter") });
        var panel = EngineMonitor.Project(data, 0)!;
        Assert.Equal(PropulsionFamily.Helicopter, panel.Family);
        Assert.Equal(power, panel.Main[1].Label);
        Assert.Equal(thermal, panel.Main[2].Label);
    }

    [Fact]
    public void StoredDefinitionKeepsCustomSlotAndGainsLogicalCommandsOnce()
    {
        var source = DefaultBuilderDefinitionFactory.Create();
        var page = source.Pages.Single(p => p.RuntimePageKey == MfdPageKey.Engine);
        var custom = page.EffectiveOsbSlots.First() with { ActionId = new BuilderActionId("action.page.engine"), Title = "CUSTOM" };
        var legacy = source with
        {
            Pages = source.Pages.Select(p => p == page ? p with { OsbSlots = [custom] } : p).ToArray(),
            Actions = source.Actions.Where(a => a.FunctionId?.StartsWith("mfd.engine.") != true).ToArray()
        };
        var upgraded = EngineBindings.Upgrade(EngineBindings.Upgrade(legacy));
        var slots = upgraded.Pages.Single(p => p.RuntimePageKey == MfdPageKey.Engine).EffectiveOsbSlots;
        Assert.Contains(custom, slots);
        Assert.Equal(6, slots.Select(s => (s.Edge, s.Index)).Distinct().Count());
        Assert.Equal(5, upgraded.Actions.Count(a => a.FunctionId?.StartsWith("mfd.engine.") == true));
    }

    [Fact]
    public void ProfileMovesSelectorsAndReusesBindingsBetweenMainAndSystems()
    {
        var builder = new BuilderRuntimeCatalog(new BuilderRuntimeService(new InMemoryBuilderDefinitionSource(), new BuilderDefinitionValidator()));
        Assert.True(builder.TryGetOsbSurface("page.engine", null, out var surface));
        var selection = new EngineSelection();
        var layout = DefaultMfdLayoutDefinitionFactory.Create() with
        {
            PageAssignments = [],
            NavigationSlots = [],
            FunctionAssignments = [
                new(new("eng4"),CarrierAceHidLayout.ToPhysicalInputId(20),"page.engine",Engine4),
                new(new("sys"),CarrierAceHidLayout.ToPhysicalInputId(23),"page.engine",EngineSystems)]
        };
        var keymap = new MfdLayoutProjector().Project(layout);
        var resolver = new KeymapResolver();
        BuilderRuntimeOsbSurface Project() => MfdOsbRoutes.Project(
            MfdOsbRoutes.OverlayContextualLabels(surface, selection.Actions()), builder, id => resolver.Resolve(keymap, id, "page.engine"));
        selection.Observe(1, PropulsionFamily.Jet, 2);
        Assert.Equal("SYS", Assert.Single(Project().Slots).Title);
        selection.Observe(1, PropulsionFamily.Jet, 4);
        Assert.Contains(Project().Slots, x => x.Index == 9 && x.Title == "ENG4");
        selection.Invoke(EngineSystems);
        Assert.Contains(Project().Slots, x => x.Title == "MAIN");
        Assert.Equal(2, Project().Slots.Count);
    }
}
