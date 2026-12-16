using Microsoft.Extensions.DependencyInjection;
using MFDConnect.Core.DependencyInjection;
using MFDConnect.Core.Navigation;
using MFDConnect.Shared;
using MFDConnect.Shared.Contracts;
using MFDConnect.Shared.Models.Mfd;
using MFDConnect.UI.DependencyInjection;
using MFDConnect.UI.ViewModels.Mfd;

namespace MFDConnect.UI.Tests;

public sealed class SystemsPages0098Tests
{
    [Fact]
    public void ProductInfo_Is_0_9_8()
    {
        Assert.Equal("1.0.0", ProductInfo.Version);
    }

    [Fact]
    public async Task Navigate_RadioAndAutopilot_ContextualActions_HomeBack()
    {
        var services = new ServiceCollection();
        services.AddMfdCore();
        services.AddMfdUi();
        using var provider = services.BuildServiceProvider();

        var navigation = provider.GetRequiredService<IMfdNavigationService>();
        using var radios = ActivatorUtilities.CreateInstance<RadiosSystemsPageViewModel>(provider, navigation);
        using var ap = ActivatorUtilities.CreateInstance<AutopilotSystemsPageViewModel>(provider, navigation);

        Assert.True(navigation.Navigate(MfdPageKey.Radios));
        Assert.Equal(MfdPageKey.Radios, navigation.CurrentPage);
        Assert.True(navigation.InvokePageAction(RadiosSystemsActionIds.Com));
        Assert.Equal(RadiosSystemsSection.Com, radios.CurrentSection);
        Assert.True(navigation.InvokePageAction(RadiosSystemsActionIds.Nav));
        Assert.Equal(RadiosSystemsSection.Nav, radios.CurrentSection);
        Assert.True(navigation.InvokePageAction(RadiosSystemsActionIds.Xpdr));
        Assert.Equal(RadiosSystemsSection.Xpdr, radios.CurrentSection);
        Assert.True(navigation.InvokePageAction(RadiosSystemsActionIds.Status));
        Assert.Equal(RadiosSystemsSection.Status, radios.CurrentSection);

        Assert.False(navigation.Navigate(MfdPageKey.Autopilot));
        navigation.GoHome();
        Assert.True(navigation.Navigate(MfdPageKey.Autopilot));
        Assert.True(navigation.InvokePageAction(AutopilotSystemsActionIds.Modes));
        Assert.Equal(AutopilotSystemsSection.Modes, ap.CurrentSection);
        Assert.True(navigation.InvokePageAction(AutopilotSystemsActionIds.Targets));
        Assert.Equal(AutopilotSystemsSection.Targets, ap.CurrentSection);

        Assert.True(navigation.CanGoBack);
        Assert.True(navigation.GoBack());
        navigation.GoHome();
        Assert.Equal(MfdPageKey.Home, navigation.CurrentPage);
        Assert.False(navigation.CanGoBack);
    }

    [Fact]
    public async Task RadioAutopilot_MissingData_ShowUnavailableNotZero()
    {
        var services = new ServiceCollection();
        services.AddMfdCore();
        services.AddMfdUi();
        using var provider = services.BuildServiceProvider();
        var navigation = provider.GetRequiredService<IMfdNavigationService>();

        using var radios = ActivatorUtilities.CreateInstance<RadiosSystemsPageViewModel>(provider, navigation);
        Assert.Equal("Unavailable", radios.StatusLabel);
        Assert.Contains(radios.Rows, r => !r.IsAvailable && r.ValueText != "0");

        using var ap = ActivatorUtilities.CreateInstance<AutopilotSystemsPageViewModel>(provider, navigation);
        Assert.Equal("Unavailable", ap.StatusLabel);
        Assert.Contains(ap.Rows, r => !r.IsAvailable && r.ValueText != "0");
    }

    [Fact]
    public async Task HudEngineInfoSystems_StillNavigate_NonRegression()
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
        Assert.True(navigation.Navigate(MfdPageKey.Electrical));
        navigation.GoHome();
        Assert.True(navigation.Navigate(MfdPageKey.Hydraulics));
        navigation.GoHome();
        Assert.True(navigation.Navigate(MfdPageKey.Gear));
        navigation.GoHome();
        Assert.True(navigation.Navigate(MfdPageKey.Radios));
        navigation.GoHome();
        Assert.True(navigation.Navigate(MfdPageKey.Autopilot));
        navigation.GoHome();
        Assert.True(navigation.Navigate(MfdPageKey.Hsi));
        navigation.GoHome();
        Assert.Equal(MfdPageKey.Home, navigation.CurrentPage);
    }

    [Fact]
    public void RadioAutopilotViewModels_HaveNoSimConnectOrHidDependency()
    {
        var forbidden = new[]
        {
            "MFDConnect.SimConnect",
            "Microsoft.FlightSimulator.SimConnect",
            "HidSharp",
        };

        foreach (var type in new[]
                 {
                     typeof(RadiosSystemsPageViewModel),
                     typeof(AutopilotSystemsPageViewModel),
                     typeof(NavigationSystemsPageViewModel),
                 })
        {
            var refs = type.Assembly.GetReferencedAssemblies().Select(a => a.Name ?? "");
            foreach (var name in forbidden)
            {
                Assert.DoesNotContain(refs, r => r.Equals(name, StringComparison.OrdinalIgnoreCase));
            }
        }

        Assert.False(MfdContextualNavigationRules.LooksLikePhysicalButtonId(RadiosSystemsActionIds.Com));
        Assert.False(MfdContextualNavigationRules.LooksLikePhysicalButtonId(AutopilotSystemsActionIds.Modes));
    }

    [Fact]
    public void Catalog_IncludesRadioAndAutopilot()
    {
        var services = new ServiceCollection();
        services.AddMfdCore();
        services.AddMfdUi();
        using var provider = services.BuildServiceProvider();
        var navigation = provider.GetRequiredService<IMfdNavigationService>();

        Assert.Equal(17, navigation.Catalog.Count);
        Assert.Contains(navigation.Catalog, d => d.Key == MfdPageKey.Radios);
        Assert.Contains(navigation.Catalog, d => d.Key == MfdPageKey.Autopilot);
        Assert.Contains(navigation.Catalog, d => d.Key == MfdPageKey.Hsi);
        Assert.Contains(navigation.Catalog, d => d.Key == MfdPageKey.Fuel);
        Assert.Contains(navigation.Catalog, d => d.Key == MfdPageKey.Electrical);
        Assert.Contains(navigation.Catalog, d => d.Key == MfdPageKey.Hydraulics);
        Assert.Contains(navigation.Catalog, d => d.Key == MfdPageKey.Gear);
    }
}
