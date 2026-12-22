using Microsoft.Extensions.DependencyInjection;
using MFDConnect.Core.DependencyInjection;
using MFDConnect.Shared;
using MFDConnect.Shared.Contracts;
using MFDConnect.Shared.Models.Mfd;
using MFDConnect.UI.DependencyInjection;
using MFDConnect.UI.ViewModels.Mfd;

namespace MFDConnect.UI.Tests;

public sealed class SystemsPages0097Tests
{
    [Fact]
    public void ProductInfo_Is_0_9_7()
    {
        Assert.Equal("2.0.0", ProductInfo.Version);
    }

    [Fact]
    public async Task Navigate_FourSystemsPages_AndContextualActions()
    {
        var services = new ServiceCollection();
        services.AddMfdCore();
        services.AddMfdUi();
        using var provider = services.BuildServiceProvider();

        var navigation = provider.GetRequiredService<IMfdNavigationService>();
        using var fuel = ActivatorUtilities.CreateInstance<FuelSystemsPageViewModel>(provider, navigation);
        using var elec = ActivatorUtilities.CreateInstance<ElectricalSystemsPageViewModel>(provider, navigation);
        using var hyd = ActivatorUtilities.CreateInstance<HydraulicsSystemsPageViewModel>(provider, navigation);
        using var gear = ActivatorUtilities.CreateInstance<GearSystemsPageViewModel>(provider, navigation);

        Assert.True(navigation.Navigate(MfdPageKey.Fuel));
        Assert.Equal(MfdPageKey.Fuel, navigation.CurrentPage);
        Assert.True(navigation.InvokePageAction(FuelSystemsActionIds.Tanks));
        Assert.Equal(FuelSystemsSection.Tanks, fuel.CurrentSection);
        Assert.True(navigation.InvokePageAction(FuelSystemsActionIds.Range));
        Assert.Equal(FuelSystemsSection.Range, fuel.CurrentSection);

        Assert.False(navigation.Navigate(MfdPageKey.Electrical));
        navigation.GoHome();
        Assert.True(navigation.Navigate(MfdPageKey.Electrical));
        Assert.True(navigation.InvokePageAction(ElectricalSystemsActionIds.Sources));
        Assert.Equal(ElectricalSystemsSection.Sources, elec.CurrentSection);

        Assert.False(navigation.Navigate(MfdPageKey.Hydraulics));
        navigation.GoHome();
        Assert.True(navigation.Navigate(MfdPageKey.Hydraulics));
        Assert.True(navigation.InvokePageAction(HydraulicsSystemsActionIds.Circuits));
        Assert.Equal(HydraulicsSystemsSection.Circuits, hyd.CurrentSection);

        Assert.False(navigation.Navigate(MfdPageKey.Gear));
        navigation.GoHome();
        Assert.True(navigation.Navigate(MfdPageKey.Gear));
        Assert.True(navigation.InvokePageAction(GearSystemsActionIds.Brakes));
        Assert.Equal(GearSystemsSection.Brakes, gear.CurrentSection);

        Assert.True(navigation.CanGoBack);
        Assert.True(navigation.GoBack());
        navigation.GoHome();
        Assert.Equal(MfdPageKey.Home, navigation.CurrentPage);
        Assert.False(navigation.CanGoBack);
    }

    [Fact]
    public async Task SystemsPages_MissingData_ShowPlaceholderNotZero()
    {
        var services = new ServiceCollection();
        services.AddMfdCore();
        services.AddMfdUi();
        using var provider = services.BuildServiceProvider();
        var navigation = provider.GetRequiredService<IMfdNavigationService>();

        using var fuel = ActivatorUtilities.CreateInstance<FuelSystemsPageViewModel>(provider, navigation);
        Assert.Equal("Unavailable", fuel.StatusLabel);
        Assert.Contains(fuel.Rows, r => !r.IsAvailable && r.ValueText != "0");

        using var hyd = ActivatorUtilities.CreateInstance<HydraulicsSystemsPageViewModel>(provider, navigation);
        Assert.Equal("Unavailable", hyd.StatusLabel);
    }

    [Fact]
    public async Task HudEngineInfo_StillNavigate_NonRegression()
    {
        var services = new ServiceCollection();
        services.AddMfdCore();
        services.AddMfdUi();
        using var provider = services.BuildServiceProvider();
        var navigation = provider.GetRequiredService<IMfdNavigationService>();

        Assert.True(navigation.Navigate(MfdPageKey.Hud));
        navigation.GoHome();
        Assert.True(navigation.Navigate(MfdPageKey.Engine));
        navigation.GoHome();
        Assert.True(navigation.Navigate(MfdPageKey.Info));
        navigation.GoHome();
        Assert.True(navigation.Navigate(MfdPageKey.Fuel));
        navigation.GoHome();
        Assert.Equal(MfdPageKey.Home, navigation.CurrentPage);
    }

    [Fact]
    public void SystemsPageViewModels_HaveNoSimConnectOrHidDependency()
    {
        var forbidden = new[]
        {
            "MFDConnect.SimConnect",
            "Microsoft.FlightSimulator.SimConnect",
            "HidSharp",
        };

        foreach (var type in new[]
                 {
                     typeof(FuelSystemsPageViewModel),
                     typeof(ElectricalSystemsPageViewModel),
                     typeof(HydraulicsSystemsPageViewModel),
                     typeof(GearSystemsPageViewModel),
                 })
        {
            var refs = type.Assembly.GetReferencedAssemblies().Select(a => a.Name ?? "");
            foreach (var name in forbidden)
            {
                Assert.DoesNotContain(refs, r => r.Equals(name, StringComparison.OrdinalIgnoreCase));
            }

            var source = type.FullName ?? type.Name;
            Assert.DoesNotContain("CarrierAceButton", source);
            Assert.DoesNotContain("SimConnect", source);
        }

        // Soft check: page action ids are domain strings, not physical buttons.
        Assert.False(MfdContextualNavigationRules.LooksLikePhysicalButtonId(FuelSystemsActionIds.Overview));
        Assert.False(MfdContextualNavigationRules.LooksLikePhysicalButtonId(ElectricalSystemsActionIds.Buses));
        Assert.False(MfdContextualNavigationRules.LooksLikePhysicalButtonId(HydraulicsSystemsActionIds.Circuits));
        Assert.False(MfdContextualNavigationRules.LooksLikePhysicalButtonId(GearSystemsActionIds.Brakes));
    }

    [Fact]
    public void Catalog_IncludesSystemsPages()
    {
        var services = new ServiceCollection();
        services.AddMfdCore();
        services.AddMfdUi();
        using var provider = services.BuildServiceProvider();
        var navigation = provider.GetRequiredService<IMfdNavigationService>();

        Assert.Equal(17, navigation.Catalog.Count);
        Assert.Contains(navigation.Catalog, d => d.Key == MfdPageKey.Fuel);
        Assert.Contains(navigation.Catalog, d => d.Key == MfdPageKey.Electrical);
        Assert.Contains(navigation.Catalog, d => d.Key == MfdPageKey.Hydraulics);
        Assert.Contains(navigation.Catalog, d => d.Key == MfdPageKey.Gear);
        Assert.Contains(navigation.Catalog, d => d.Key == MfdPageKey.Radios);
        Assert.Contains(navigation.Catalog, d => d.Key == MfdPageKey.Autopilot);
        Assert.Contains(navigation.Catalog, d => d.Key == MfdPageKey.Info);
        Assert.Contains(navigation.Catalog, d => d.Key == MfdPageKey.Hud);
        Assert.Contains(navigation.Catalog, d => d.Key == MfdPageKey.Engine);
    }
}
