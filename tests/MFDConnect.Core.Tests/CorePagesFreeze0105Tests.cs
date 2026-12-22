using MFDConnect.Core.Fakes;
using MFDConnect.Core.Hardware;
using MFDConnect.Core.Navigation;
using MFDConnect.Core.Settings;
using MFDConnect.Shared;
using MFDConnect.Shared.Models.Configuration;
using MFDConnect.Shared.Models.Hardware;
using MFDConnect.Shared.Models.Map;
using MFDConnect.Shared.Models.Mfd;

namespace MFDConnect.Core.Tests;

/// <summary>010.5 — Structural freeze guards for module 010 Core Pages.</summary>
public sealed class CorePagesFreeze0105Tests
{
    private static readonly MfdPageKey[] Module010Pages =
    [
        MfdPageKey.Environment,
        MfdPageKey.Checklist,
        MfdPageKey.Map,
        MfdPageKey.Settings,
        MfdPageKey.Hardware,
    ];

    [Fact]
    public void ProductInfo_Is_0_10_5()
    {
        Assert.Equal("2.0.0", ProductInfo.Version);
    }

    [Fact]
    public void Module010_PageKeys_AreUniqueAndContiguous()
    {
        Assert.Equal(5, Module010Pages.Distinct().Count());
        Assert.Equal(11, (int)MfdPageKey.Environment);
        Assert.Equal(15, (int)MfdPageKey.Hardware);
        Assert.Equal(16, (int)MfdPageKey.Radar);

        // V2 civil presentation keys keep the persisted Waypoints identity (NRST).
        Assert.Equal(17, (int)MfdPageKey.FlightPlan);
        Assert.Equal(18, (int)MfdPageKey.Waypoints);
        Assert.Equal(19, (int)MfdPageKey.Systems);
        Assert.Equal(20, (int)MfdPageKey.Performance);

        var values = Enum.GetValues<MfdPageKey>();
        Assert.Equal(values.Length, values.Distinct().Count());
        Assert.Equal(Enumerable.Range(0, values.Length), values.Select(k => (int)k).OrderBy(v => v));
    }

    [Fact]
    public void ActionCatalog_CoversAllModule010Pages_WithUniqueOpenFunctionIds()
    {
        var catalog = new MfdPageActionCatalog();
        foreach (var page in Module010Pages)
        {
            Assert.NotNull(catalog.ForPage(page));
        }

        var openIds = new[]
        {
            MfdNavigationFunctionIds.PageEnvironment,
            MfdNavigationFunctionIds.PageChecklist,
            MfdNavigationFunctionIds.PageMap,
            MfdNavigationFunctionIds.PageSettings,
            MfdNavigationFunctionIds.PageHardware,
        };
        Assert.Equal(openIds.Length, openIds.Distinct(StringComparer.Ordinal).Count());

        Assert.True(catalog.TryResolveFunction(MfdNavigationFunctionIds.PageEnvironment, out var env));
        Assert.Equal(MfdPageKey.Radar, env.Page);
        Assert.True(catalog.TryResolveFunction(MfdNavigationFunctionIds.PageWeather, out var weather));
        Assert.Equal(MfdPageKey.Environment, weather.Page);
        Assert.True(catalog.TryResolveFunction(MfdNavigationFunctionIds.PageChecklist, out var chk));
        Assert.Equal(MfdPageKey.Checklist, chk.Page);
        Assert.True(catalog.TryResolveFunction(MfdNavigationFunctionIds.PageMap, out var map));
        Assert.Equal(MfdPageKey.Map, map.Page);
        Assert.True(catalog.TryResolveFunction(MfdNavigationFunctionIds.PageSettings, out var set));
        Assert.Equal(MfdPageKey.Settings, set.Page);
        Assert.True(catalog.TryResolveFunction(MfdNavigationFunctionIds.PageHardware, out var hw));
        Assert.Equal(MfdPageKey.Hardware, hw.Page);
    }

    [Fact]
    public void DefaultOsb_TemporaryLeft6ToLeft9_BindChecklistMapSettingsHardware()
    {
        var bindings = MfdDefaultOsbBindings.Create();
        Assert.Contains(
            bindings,
            b => b.FunctionId == MfdNavigationFunctionIds.PageChecklist
                 && b.PhysicalCommandId == CarrierAceControlIds.Button(CarrierAceButton.Left6));
        Assert.Contains(
            bindings,
            b => b.FunctionId == MfdNavigationFunctionIds.PageMap
                 && b.PhysicalCommandId == CarrierAceControlIds.Button(CarrierAceButton.Left7));
        Assert.Contains(
            bindings,
            b => b.FunctionId == MfdNavigationFunctionIds.PageSettings
                 && b.PhysicalCommandId == CarrierAceControlIds.Button(CarrierAceButton.Left8));
        Assert.Contains(
            bindings,
            b => b.FunctionId == MfdNavigationFunctionIds.PageHardware
                 && b.PhysicalCommandId == CarrierAceControlIds.Button(CarrierAceButton.Left9));
    }

    [Fact]
    public void SettingsRuntime_IsDistinctFromLauncherConfigSurface()
    {
        var root = SettingsPresentationProjector.ProjectRoot(0);
        Assert.DoesNotContain(root, r => r.Label.Contains("KEYMAP", StringComparison.OrdinalIgnoreCase));
        Assert.DoesNotContain(root, r => r.Label.Contains("BUILDER", StringComparison.OrdinalIgnoreCase));
        Assert.DoesNotContain(root, r => r.Label.Contains("PROFILE", StringComparison.OrdinalIgnoreCase));
        Assert.DoesNotContain(root, r => r.Label.Contains("ASSOCIATE", StringComparison.OrdinalIgnoreCase));
        Assert.Contains(
            SettingsPresentationProjector.ProjectDisplay(0, UxBrightnessMode.Day),
            r => r.Id != "display.day-night" && r.Capability == SettingsItemCapability.NotImplemented);
        Assert.Contains(
            SettingsPresentationProjector.ProjectMap(0),
            r => r.Capability == SettingsItemCapability.NotImplemented);
    }

    [Fact]
    public void HardwareRuntime_IsObservationOnly_DistinctFromLauncher()
    {
        var root = HardwareRuntimePresentationProjector.ProjectRoot(0);
        Assert.DoesNotContain(root, r => r.Label.Contains("KEYMAP", StringComparison.OrdinalIgnoreCase));
        Assert.DoesNotContain(root, r => r.Label.Contains("BUILDER", StringComparison.OrdinalIgnoreCase));
        Assert.DoesNotContain(root, r => r.Label.Contains("ASSOCIATE", StringComparison.OrdinalIgnoreCase));
        Assert.DoesNotContain(root, r => r.Label.Contains("PROFILE", StringComparison.OrdinalIgnoreCase));
        Assert.Contains(root, r => r.Id == "root.refresh");

        var inputs = HardwareRuntimePresentationProjector.ProjectInputs(
            0,
            "—",
            HardwareRuntimeItemCapability.Unavailable,
            "—",
            HardwareRuntimeItemCapability.Unavailable,
            "—",
            HardwareRuntimeItemCapability.Unavailable,
            "—",
            HardwareRuntimeItemCapability.Unavailable);
        Assert.All(
            inputs.Where(r => r.Id is "inputs.calibrate" or "inputs.mapping"),
            r => Assert.Equal(HardwareRuntimeItemCapability.NotImplemented, r.Capability));
    }

    [Fact]
    public void KeyboardAndMouse_AreNotSimulationHardware()
    {
        var classifier = new HardwareDeviceClassifier();
        Assert.Equal(
            HardwareClassification.IrrelevantHid,
            classifier.Classify(FakeHardwareProvider.CreateGenericHid("kb", "USB Keyboard")).Classification);
        Assert.Equal(
            HardwareClassification.IrrelevantHid,
            classifier.Classify(FakeHardwareProvider.CreateGenericHid("ms", "USB Mouse")).Classification);
    }

    [Fact]
    public void MapOverlayContracts_ExistAsStubs_NotDeliveredFeatures()
    {
        var overlayTypes = new[]
        {
            typeof(IHsiMapOverlayContract),
            typeof(IFuelRangeMapOverlayContract),
            typeof(IWeatherRadarMapOverlayContract),
            typeof(ITrafficMapOverlayContract),
            typeof(IFlightPlanMapOverlayContract),
            typeof(IWaypointMapOverlayContract),
            typeof(IAirspaceMapOverlayContract),
            typeof(IAirportMapOverlayContract),
            typeof(IUserLayerMapOverlayContract),
        };

        Assert.All(overlayTypes, t =>
        {
            Assert.True(t.IsInterface);
            Assert.True(typeof(IMapOverlayContract).IsAssignableFrom(t));
            Assert.DoesNotContain(t.GetMethods(), m => m.DeclaringType == t && !m.IsSpecialName);
        });
    }

    [Fact]
    public void HonestPlaceholderLabels_AreStable()
    {
        Assert.Equal("NOT IMPLEMENTED", SettingsPresentationProjector.NotImplementedLabel);
        Assert.Equal("NOT IMPLEMENTED", HardwareRuntimePresentationProjector.NotImplementedLabel);
        Assert.Equal("UNAVAILABLE", HardwareRuntimePresentationProjector.UnavailableLabel);
    }
}
