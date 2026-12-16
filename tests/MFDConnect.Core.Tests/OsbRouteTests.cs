using MFDConnect.Core.Builder;
using MFDConnect.Core.Keymap;
using MFDConnect.Core.Layout;
using MFDConnect.Core.Navigation;
using MFDConnect.Shared.Models.Builder;
using MFDConnect.Shared.Models.Layout;
using MFDConnect.Shared.Models.LayoutBuilder;
using MFDConnect.Shared.Models.Mfd;

namespace MFDConnect.Core.Tests;

public class OsbRouteTests
{
    private readonly BuilderRuntimeCatalog _builder = new(new BuilderRuntimeService(
        new InMemoryBuilderDefinitionSource(), new BuilderDefinitionValidator()));

    private BuilderRuntimeOsbSurface Project(MfdLayoutDefinition layout, string page,
        IReadOnlyList<MfdContextualPageAction>? menu = null)
    {
        Assert.True(_builder.TryGetOsbSurface(page, null, out var surface));
        if (menu != null) surface = MfdOsbRoutes.OverlayContextualLabels(surface, menu);
        var definition = new MfdLayoutProjector().Project(layout);
        var resolver = new KeymapResolver();
        return MfdOsbRoutes.Project(surface, _builder, id => resolver.Resolve(definition, id, page));
    }

    [Fact]
    public void Home_covers_every_destination_once_and_does_not_restore_moved_pages()
    {
        var layout = DefaultMfdLayoutDefinitionFactory.Create();
        var home = Project(layout, "page.home");
        Assert.Equal(18, home.Slots.Count);
        foreach (var page in _builder.Pages.Where(p => !p.IsEntrypoint))
            Assert.Single(home.Slots, s => s.TargetPageId == page.PageId);
        Assert.Contains(home.Slots, s => s.Edge == BuilderOsbEdge.Right && s.Index == 5 && s.Title == "AP");
        Assert.Contains(home.Slots, s => s.Edge == BuilderOsbEdge.Right && s.Index == 6 && s.Title == "RDR");
        var moved = layout with { PageAssignments = layout.PageAssignments.Select(p => p.PageId == "page.map"
            ? p with { PhysicalInputId = CarrierAceHidLayout.ToPhysicalInputId(20) } : p).ToArray() };
        var changed = Project(moved, "page.home");
        Assert.DoesNotContain(changed.Slots, s => s.Edge == BuilderOsbEdge.Left && s.Index == 7);
        Assert.Contains(changed.Slots, s => s.Edge == BuilderOsbEdge.Bottom && s.Index == 9 && s.Title == "MAP");
        Assert.Empty(Project(layout with { PageAssignments = [], NavigationSlots = [] }, "page.home").Slots);
    }

    [Theory]
    [InlineData(MapActionIds.Contexts.Main, 0, "FOLLOW", "OVRLYS", 8)]
    [InlineData(MapActionIds.Contexts.Overlays, 0, "OWNSHIP", "MORE", 7)]
    [InlineData(MapActionIds.Contexts.Overlays, 1, "NAVAID", "BACK", 7)]
    [InlineData(MapActionIds.Contexts.Theme, 0, "LIGHT", "BACK", 7)]
    [InlineData(MapActionIds.Contexts.View, 0, "TILT +", "BACK", 4)]
    public void Map_flags_follow_the_active_context(string context, int part, string first, string last, int count)
    {
        var menu = MapOsbMenus.Create(context, part);
        var surface = Project(DefaultMfdLayoutDefinitionFactory.Create(), "page.map", menu);
        Assert.Equal(count + 2, surface.Slots.Count);
        Assert.Contains(surface.Slots, s => s.Edge == BuilderOsbEdge.Left && s.Index == 1 && s.Title == first);
        Assert.Contains(surface.Slots, s => s.Edge == BuilderOsbEdge.Left && s.Index == 7 && s.Title == last);
        foreach (var a in menu)
            Assert.Single(surface.Slots, s => s.Index == a.Index && s.Edge == a.Edge && s.PageActionId == a.ActionId);
        if (context == MapActionIds.Contexts.Main)
            Assert.Contains(surface.Slots, s => s.Edge == BuilderOsbEdge.Right && s.Index == 1 && s.Title == "N UP");
        if (context == MapActionIds.Contexts.View)
            Assert.Contains(surface.Slots, s => s.Edge == BuilderOsbEdge.Left && s.Index == 3 && s.Title == "N UP");
        if (context == MapActionIds.Contexts.Theme)
            Assert.Contains(surface.Slots, s => s.Edge == BuilderOsbEdge.Left && s.Index == 6 && s.Title == "SAT");
    }

    [Fact]
    public void Custom_map_bindings_cannot_hide_context_navigation()
    {
        var layout = DefaultMfdLayoutDefinitionFactory.Create() with
        {
            FunctionAssignments = [
                new(new("follow"), CarrierAceHidLayout.ToPhysicalInputId(4), "page.map", MfdNavigationFunctionIds.MapFollow),
                new(new("free"), CarrierAceHidLayout.ToPhysicalInputId(7), "page.map", MfdNavigationFunctionIds.MapFree)]
        };
        var main = Project(layout, "page.map", MapOsbMenus.Create(MapActionIds.Contexts.Main, 0));
        Assert.Contains(main.Slots, s => s.Index == 4 && s.PageActionId == MapActionIds.Follow);
        Assert.Contains(main.Slots, s => s.Index == 7 && s.PageActionId == MapActionIds.OpenOverlays);
        var more = Project(layout, "page.map", MapOsbMenus.Create(MapActionIds.Contexts.Overlays, 1));
        Assert.Contains(more.Slots, s => s.Index == 4 && s.PageActionId == MapActionIds.OpenTheme);
        Assert.Contains(more.Slots, s => s.Index == 7 && s.PageActionId == MapActionIds.ContextBack);
    }

    [Fact]
    public void Function_move_preserves_home_and_other_contexts()
    {
        var target = CarrierAceHidLayout.ToPhysicalInputId(7);
        var layout = DefaultMfdLayoutDefinitionFactory.Create() with
        {
            FunctionAssignments = [
                new(new("fuel"), target, "page.fuel", MfdNavigationFunctionIds.FuelTanks),
                new(new("ap"), target, "page.autopilot", MfdNavigationFunctionIds.ApModes),
                new(new("sub"), target, "page.fuel", MfdNavigationFunctionIds.FuelRange, "details")]
        };
        foreach (var (page, label) in new[] { ("page.home","MAP"), ("page.fuel","TANKS"), ("page.autopilot","MODES") })
        {
            var surface = Project(layout, page);
            var slot = Assert.Single(surface.Slots, s => s.Title == label);
            Assert.Equal(BuilderOsbEdge.Left, slot.Edge);
            Assert.Equal(7, slot.Index);
        }
        var result = new KeymapResolver().Resolve(new MfdLayoutProjector().Project(layout), target, "page.fuel", "details");
        Assert.Equal(MfdNavigationFunctionIds.FuelRange, result.FunctionId);
    }

    [Fact]
    public void Radar_keeps_custom_range_slot_in_both_modes_and_preserves_return()
    {
        var controls = new Radar.RadarControls();
        var layout = DefaultMfdLayoutDefinitionFactory.Create() with
        {
            FunctionAssignments = [new(new("range"), CarrierAceHidLayout.ToPhysicalInputId(20),
                "page.environment", MfdNavigationFunctionIds.RadarIncrease)]
        };
        BuilderRuntimeOsbSurface Surface() => Project(layout, "page.environment", controls.Actions());
        Assert.Contains(Surface().Slots, s => s.Title == "TERR");
        Assert.DoesNotContain(Surface().Slots, s => s.Title == "RNG+");
        foreach (var mode in new[] { MfdNavigationFunctionIds.RadarWeather, MfdNavigationFunctionIds.RadarTerrain })
        {
            Assert.True(controls.Apply(mode));
            var range = Assert.Single(Surface().Slots, s => s.Title == "RNG+");
            Assert.Equal(BuilderOsbEdge.Bottom, range.Edge);
            Assert.Equal(9, range.Index);
            Assert.Contains(Surface().Slots, s => s.Title == "RTN");
            Assert.Contains(Surface().Slots, s => s.Title == "HOME");
            Assert.True(controls.Apply(MfdNavigationFunctionIds.RadarBack));
            Assert.DoesNotContain(Surface().Slots, s => s.Title == "RNG+");
        }
    }
}
