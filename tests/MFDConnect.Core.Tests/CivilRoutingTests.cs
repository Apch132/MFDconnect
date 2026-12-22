using MFDConnect.Core.Keymap;
using MFDConnect.Core.Navigation;
using MFDConnect.Shared.Models.Keymap;
using MFDConnect.Shared.Models.LayoutBuilder;
using MFDConnect.Shared.Models.Mfd;

namespace MFDConnect.Core.Tests;

public sealed class CivilRoutingTests
{
    [Fact]
    public void DefaultLocationsAreReachableAndLeaveNavigationFree()
    {
        foreach (var key in Enum.GetValues<MfdPageKey>())
        {
            var routes = MfdOsbRoutes.CivilChoices(key);
            Assert.Equal(routes.Count, routes.Select(x => x.Hid).Distinct().Count());
            Assert.All(routes,x => Assert.True(CarrierAceHidLayout.IsPeripheralOsb(x.Hid) && x.Hid != 42 && x.Hid != 34));
        }
    }

    [Fact]
    public void SameButtonCanBeAssignedOrClearedIndependently()
    {
        var id = CarrierAceHidLayout.ToPhysicalInputId(1);
        var page = MfdOsbRoutes.CivilId(MfdPageKey.Home);
        var mil = new KeymapBinding(new("mil"),id,default,"mfd.page.hud",new("page.home"));
        var profile = new KeymapProfile(new("test"),"test",1,[mil]);
        var resolver = new KeymapResolver();
        string? Read(string context,KeymapProfile p) => resolver.Resolve(
            new KeymapDefinition(new("test"),"test",1,p.Id,[p],[new(id,default,"Left")]),id,context).FunctionId;
        Assert.Equal("civil.map",Read(page,profile));
        var cleared = profile with { Metadata = new Dictionary<string,string> {
            [MfdOsbRoutes.Assignment(page,null,1)] = MfdOsbRoutes.EmptyFunction } };
        Assert.Equal(MfdOsbRoutes.EmptyFunction,Read(page,cleared));
        Assert.Equal("mfd.page.hud",Read("page.home",cleared));
        Assert.Equal("civil.elec",Read(MfdOsbRoutes.CivilId(MfdPageKey.Systems),cleared));
        Assert.Equal("civil.map",Read(page,profile));
    }
}
