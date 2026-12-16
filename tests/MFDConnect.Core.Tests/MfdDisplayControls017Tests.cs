using MFDConnect.Core.Keymap;
using MFDConnect.Core.Layout;
using MFDConnect.Core.Navigation;
using MFDConnect.Shared.Models.Hardware;
using MFDConnect.Shared.Models.Keymap;
using MFDConnect.Shared.Models.Mfd;
using static MFDConnect.Shared.Models.Mfd.MfdNavigationFunctionIds;

namespace MFDConnect.Core.Tests;

public sealed class MfdDisplayControls017Tests
{
    [Fact]
    public void All_reference_controls_resolve_globally_in_projected_layout()
    {
        var layout = DefaultMfdLayoutDefinitionFactory.Create();
        var definition = new MfdLayoutProjector().Project(layout);
        Assert.True(new KeymapDefinitionValidator().Validate(definition).IsValid);
        var resolver = new KeymapResolver();
        var defaults = MfdDisplayControlBindings.Create(layout.PhysicalInputs);
        Assert.Equal(11, defaults.Count);
        foreach (var binding in defaults)
        foreach (var page in new[] { "page.home", "page.map", "page.hud", "page.engine" })
        {
            var result = resolver.Resolve(definition, binding.PhysicalInputId, page);
            Assert.True(result.IsResolved);
            Assert.Equal(binding.FunctionId, result.FunctionId);
        }
        Assert.Equal(BrightnessUp, resolver.Resolve(definition,
            new PhysicalInputId(CarrierAceControlIds.BrightnessEncoderCw)).FunctionId);
        Assert.Equal(BrightnessDown, resolver.Resolve(definition,
            new PhysicalInputId(CarrierAceControlIds.BrightnessEncoderCcw)).FunctionId);
    }

    [Fact]
    public void Display_mode_levels_and_off_are_independent_and_bounded()
    {
        var state = new MfdDisplayState();
        Assert.True(MfdDisplayControls.TryApply(state, BrightnessDown, out state));
        Assert.Equal(95, state.Brightness);
        Assert.True(MfdDisplayControls.TryApply(state, NightMode, out state));
        Assert.Equal(40, state.Brightness);
        for (var i = 0; i < 100; i++)
            Assert.True(MfdDisplayControls.TryApply(state, BrightnessDown, out state));
        Assert.Equal(10, state.Brightness);
        Assert.True(MfdDisplayControls.TryApply(state, DayMode, out state));
        Assert.Equal(95, state.Brightness);
        Assert.True(MfdDisplayControls.TryApply(state, DisplayPower, out state));
        Assert.False(state.IsPowered);
        Assert.Equal(1.0, state.DimmerOpacity);
        Assert.True(MfdDisplayControls.TryApply(state, DisplayPower, out state));
        Assert.True(state.IsPowered);
        Assert.Equal(95, state.Brightness);
        for (var i = 0; i < 100; i++)
        {
            Assert.True(MfdDisplayControls.TryApply(state, ContrastDown, out state));
            Assert.True(MfdDisplayControls.TryApply(state, SymbolsDown, out state));
        }
        Assert.Equal(65, state.Contrast);
        Assert.Equal(25, state.SymbolIntensity);
        Assert.False(MfdDisplayControls.TryApply(state, GainUp, out var unchanged));
        Assert.Equal(state, unchanged);
    }
}
