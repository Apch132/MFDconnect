using MFDConnect.Core.Hardware;
using MFDConnect.Core.Navigation;
using MFDConnect.Shared;
using MFDConnect.Shared.Models.Hardware;
using MFDConnect.Shared.Models.Mfd;

namespace MFDConnect.Core.Tests;

public sealed class HardwareRuntime0104Tests
{
    [Fact]
    public void ProductInfo_Is_0_10_4()
    {
        Assert.Equal("1.0.0", ProductInfo.Version);
    }

    [Fact]
    public void Projector_Root_ExposesSectionsAndRefresh()
    {
        var rows = HardwareRuntimePresentationProjector.ProjectRoot(0);
        Assert.Contains(rows, r => r.Id == "root.mfd" && r.Capability == HardwareRuntimeItemCapability.Submenu);
        Assert.Contains(rows, r => r.Id == "root.display");
        Assert.Contains(rows, r => r.Id == "root.inputs");
        Assert.Contains(rows, r => r.Id == "root.diagnostics");
        Assert.Contains(
            rows,
            r => r.Id == "root.refresh" && r.Capability == HardwareRuntimeItemCapability.Action);
        Assert.DoesNotContain(rows, r => r.Label.Contains("KEYMAP", StringComparison.OrdinalIgnoreCase));
        Assert.DoesNotContain(rows, r => r.Label.Contains("BUILDER", StringComparison.OrdinalIgnoreCase));
        Assert.DoesNotContain(rows, r => r.Label.Contains("PROFILE", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void Projector_Display_MarksWindowStateNotImplemented_AndExposesViewportReference()
    {
        var rows = HardwareRuntimePresentationProjector.ProjectDisplay(
            0,
            "DETECTED (PROBABLE)",
            HardwareRuntimeItemCapability.ReadOnly,
            "768×1024",
            HardwareRuntimeItemCapability.ReadOnly,
            "PROBABLE",
            HardwareRuntimeItemCapability.ReadOnly);

        Assert.Equal(
            HardwareRuntimePresentationProjector.ViewportReferenceLabel,
            Assert.Single(rows, r => r.Id == "d1.viewport-ref").ValueText);
        Assert.Equal(
            HardwareRuntimePresentationProjector.NotImplementedLabel,
            Assert.Single(rows, r => r.Id == "d1.window").ValueText);
        Assert.Equal(
            HardwareRuntimeItemCapability.NotImplemented,
            Assert.Single(rows, r => r.Id == "d1.window").Capability);
    }

    [Fact]
    public void Projector_Inputs_MarksCalibrateAndMappingNotImplemented()
    {
        var rows = HardwareRuntimePresentationProjector.ProjectInputs(
            0,
            "2/44 pressed",
            HardwareRuntimeItemCapability.ReadOnly,
            "n=0.500",
            HardwareRuntimeItemCapability.ReadOnly,
            "POS2",
            HardwareRuntimeItemCapability.ReadOnly,
            "BTN ↓ Left1",
            HardwareRuntimeItemCapability.ReadOnly);

        Assert.All(
            rows.Where(r => r.Id is "inputs.calibrate" or "inputs.mapping"),
            r => Assert.Equal(HardwareRuntimeItemCapability.NotImplemented, r.Capability));
    }

    [Fact]
    public void Projector_DoesNotInventUnavailableValues()
    {
        var mfd = HardwareRuntimePresentationProjector.ProjectMfd(
            0,
            "DISCONNECTED",
            HardwareRuntimeItemCapability.ReadOnly,
            HardwareRuntimePresentationProjector.UnavailableLabel,
            HardwareRuntimeItemCapability.Unavailable,
            HardwareRuntimePresentationProjector.UnavailableLabel,
            HardwareRuntimeItemCapability.Unavailable,
            HardwareRuntimePresentationProjector.UnavailableLabel,
            HardwareRuntimeItemCapability.Unavailable,
            HardwareRuntimePresentationProjector.UnavailableLabel,
            HardwareRuntimeItemCapability.Unavailable,
            HardwareRuntimePresentationProjector.UnavailableLabel,
            HardwareRuntimeItemCapability.Unavailable,
            HardwareRuntimePresentationProjector.UnavailableLabel,
            HardwareRuntimeItemCapability.Unavailable);

        Assert.Contains(mfd, r => r.ValueText == HardwareRuntimePresentationProjector.UnavailableLabel);
        Assert.Equal(0, HardwareRuntimePresentationProjector.ClampIndex(-1, 4));
        Assert.Equal(3, HardwareRuntimePresentationProjector.ClampIndex(99, 4));
    }

    [Fact]
    public void ActionCatalog_IncludesHardwareSurfaceAndFunctions()
    {
        var catalog = new MfdPageActionCatalog();
        var surface = Assert.Single(catalog.Surfaces, s => s.Page == MfdPageKey.Hardware);
        Assert.Contains(surface.Actions, a => a.ActionId == HardwareRuntimeActionIds.Refresh);
        Assert.Contains(surface.Actions, a => a.FunctionId == MfdNavigationFunctionIds.HardwareSelect);
        Assert.True(catalog.TryResolveFunction(MfdNavigationFunctionIds.PageHardware, out var intent));
        Assert.Equal(MfdNavigationIntentKind.NavigatePage, intent.Kind);
        Assert.Equal(MfdPageKey.Hardware, intent.Page);
        Assert.True(catalog.TryResolveFunction(MfdNavigationFunctionIds.HardwareRefresh, out var refresh));
        Assert.Equal(MfdNavigationIntentKind.InvokePageAction, refresh.Kind);
        Assert.Equal(HardwareRuntimeActionIds.Refresh, refresh.ActionId);
    }

    [Fact]
    public void DefaultOsbBindings_IncludeHardwareOnLeft9()
    {
        var binding = Assert.Single(
            MfdDefaultOsbBindings.Create(),
            b => b.FunctionId == MfdNavigationFunctionIds.PageHardware);
        Assert.Equal(CarrierAceControlIds.Button(CarrierAceButton.Left9), binding.PhysicalCommandId);
    }
}
