using MFDConnect.Core.Builder;
using MFDConnect.Core.Layout;
using MFDConnect.Core.Radar;
using MFDConnect.Shared.Models.Mfd;
using static MFDConnect.Shared.Models.Mfd.MfdNavigationFunctionIds;

namespace MFDConnect.Core.Tests;

public class RadarTests
{
    [Fact]
    public void Modes_are_local_range_is_bounded_and_back_returns_to_radar()
    {
        var a = new RadarControls();
        var b = new RadarControls();
        Assert.True(a.Apply(RadarWeather));
        Assert.True(a.Apply(RadarIncrease));
        Assert.Equal(40, a.RangeNm);
        Assert.True(a.Apply(RadarBack));
        Assert.Equal(RadarMode.Menu, a.Mode);
        Assert.True(a.Apply(RadarTerrain));
        Assert.Equal(40, a.RangeNm);
        for (int i = 0; i < 10; i++) a.Apply(RadarIncrease);
        Assert.Equal(80, a.RangeNm);
        for (int i = 0; i < 10; i++) a.Apply(RadarDecrease);
        Assert.Equal(5, a.RangeNm);
        Assert.Equal(20, b.RangeNm);
        Assert.Equal(RadarMode.Menu, b.Mode);
        Assert.True(a.Apply(RadarBack));
        Assert.Equal(RadarMode.Menu, a.Mode);
    }

    [Fact]
    public void Terrain_visual_gain_is_contextual_bounded_and_independent_per_display()
    {
        var a = new RadarControls();
        var b = new RadarControls();
        Assert.False(a.Apply(GainDown));
        Assert.True(a.Apply(RadarWeather));
        Assert.False(a.Apply(GainDown));
        Assert.Equal(100, a.TerrainVisualGain);
        Assert.True(a.Apply(RadarTerrain));
        Assert.True(a.Apply(GainDown));
        Assert.Equal(95, a.TerrainVisualGain);
        for (int i = 0; i < 30; i++) Assert.True(a.Apply(GainDown));
        Assert.Equal(25, a.TerrainVisualGain);
        Assert.Equal(20, a.RangeNm);
        Assert.Equal(100, b.TerrainVisualGain);
        Assert.DoesNotContain(a.Actions(), action => action.ActionId is GainUp or GainDown);
        Assert.True(a.Apply(RadarBack));
        Assert.False(a.Apply(GainUp));
        Assert.True(a.Apply(RadarWeather));
        Assert.False(a.Apply(GainUp));
        Assert.True(a.Apply(RadarTerrain));
        Assert.Equal(25, a.TerrainVisualGain);
        for (int i = 0; i < 30; i++) Assert.True(a.Apply(GainUp));
        Assert.Equal(100, a.TerrainVisualGain);
    }

    [Fact]
    public void Legacy_environment_moves_only_local_functions_and_preserves_conflicts()
    {
        var d = DefaultMfdLayoutDefinitionFactory.Create();
        var old = d with
        {
            Metadata = null,
            PageAssignments = d.PageAssignments.Where(p => p.PageId != "page.weather").ToArray(),
            FunctionAssignments = [new(new("wind"), d.PageAssignments[3].PhysicalInputId, "page.environment", EnvWind)]
        };
        var migrated = RadarProfiles.Upgrade(old);
        Assert.Same(old.PageAssignments, migrated.PageAssignments);
        Assert.Equal("page.weather", Assert.Single(migrated.FunctionAssignments).PageId);
        Assert.Equal("page.environment", old.FunctionAssignments.Single().PageId);
        Assert.Same(migrated, RadarProfiles.Upgrade(migrated));
        var validator = new MfdLayoutDefinitionValidator();
        Assert.True(validator.Validate(migrated).IsValid);
        var conflict = RadarProfiles.Upgrade(old with { FunctionAssignments =
            [.. old.FunctionAssignments, new(new("time"), d.PageAssignments[3].PhysicalInputId, "page.weather", EnvTime)] });
        Assert.Equal(2, conflict.FunctionAssignments.Count);
        Assert.False(validator.Validate(conflict).IsValid);
    }

    [Fact]
    public void Legacy_builder_keeps_weather_sections_and_distinct_destinations()
    {
        var d = DefaultBuilderDefinitionFactory.Create();
        var old = d with
        {
            Pages = d.Pages.Where(p => p.RuntimePageKey != MfdPageKey.Radar).Select(p =>
                p.RuntimePageKey == MfdPageKey.Environment ? p with { Id = new("page.environment") } : p).ToArray(),
            Actions = d.Actions.Where(a => a.FunctionId?.StartsWith("mfd.radar.") != true).Select(a =>
                a.FunctionId == PageWeather ? a with { TargetPageId = new MFDConnect.Shared.Models.Builder.BuilderPageId("page.environment") } : a).ToArray()
        };
        var current = RadarProfiles.Upgrade(old);
        Assert.True(new BuilderDefinitionValidator().Validate(current).IsValid);
        Assert.Equal("page.weather", current.Actions.Single(a => a.FunctionId == PageWeather).TargetPageId?.Value);
        Assert.Single(current.Pages, p => p.RuntimePageKey == MfdPageKey.Radar);
        Assert.Equal(8, current.Pages.Single(p => p.RuntimePageKey == MfdPageKey.Environment).EffectiveOsbSlots.Count);
    }
}
