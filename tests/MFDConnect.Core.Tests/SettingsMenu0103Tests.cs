using MFDConnect.Core.Navigation;
using MFDConnect.Core.Settings;
using MFDConnect.Shared;
using MFDConnect.Shared.Models.Configuration;
using MFDConnect.Shared.Models.Hardware;
using MFDConnect.Shared.Models.Mfd;

namespace MFDConnect.Core.Tests;

public sealed class SettingsMenu0103Tests
{
    [Fact]
    public void ProductInfo_Is_0_10_3()
    {
        Assert.Equal("2.0.0", ProductInfo.Version);
    }

    [Fact]
    public void Projector_Display_MarksUnsupportedSoftwareLevels()
    {
        var rows = SettingsPresentationProjector.ProjectDisplay(0, UxBrightnessMode.Day);
        Assert.Equal("DAY", Assert.Single(rows, r => r.Id == "display.day-night").ValueText);
        Assert.All(
            rows.Where(r => r.Id != "display.day-night"),
            r => Assert.Equal(SettingsItemCapability.NotImplemented, r.Capability));
    }

    [Fact]
    public void Projector_MapAndUnits_ArePlaceholders()
    {
        Assert.Contains(
            SettingsPresentationProjector.ProjectMap(0),
            r => r.Capability == SettingsItemCapability.NotImplemented);
        Assert.Contains(
            SettingsPresentationProjector.ProjectUnits(0),
            r => r.Capability == SettingsItemCapability.NotImplemented);
    }

    [Fact]
    public void ActionCatalog_IncludesSettingsSurfaceAndFunctions()
    {
        var catalog = new MfdPageActionCatalog();
        var surface = Assert.Single(catalog.Surfaces, s => s.Page == MfdPageKey.Settings);
        Assert.Contains(surface.Actions, a => a.FunctionId == MfdNavigationFunctionIds.SettingsValidate);
        Assert.True(catalog.TryResolveFunction(MfdNavigationFunctionIds.PageSettings, out var intent));
        Assert.Equal(MfdNavigationIntentKind.NavigatePage, intent.Kind);
        Assert.Equal(MfdPageKey.Settings, intent.Page);
        Assert.True(catalog.TryResolveFunction(MfdNavigationFunctionIds.SettingsSelect, out var select));
        Assert.Equal(MfdNavigationIntentKind.InvokePageAction, select.Kind);
        Assert.Equal(SettingsActionIds.Select, select.ActionId);
    }

    [Fact]
    public void DefaultOsbBindings_IncludeSettingsOnLeft8()
    {
        var binding = Assert.Single(
            MfdDefaultOsbBindings.Create(),
            b => b.FunctionId == MfdNavigationFunctionIds.PageSettings);
        Assert.Equal(CarrierAceControlIds.Button(CarrierAceButton.Left8), binding.PhysicalCommandId);
    }
}
