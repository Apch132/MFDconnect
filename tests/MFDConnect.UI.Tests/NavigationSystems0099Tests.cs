using Microsoft.Extensions.DependencyInjection;
using MFDConnect.Core.DependencyInjection;
using MFDConnect.Shared;
using MFDConnect.Shared.Contracts;
using MFDConnect.Shared.Models.Mfd;
using MFDConnect.UI.DependencyInjection;
using MFDConnect.UI.ViewModels.Mfd;

namespace MFDConnect.UI.Tests;

public sealed class NavigationSystems0099Tests
{
    [Fact]
    public void ProductInfo_Is_0_9_9()
    {
        Assert.Equal("1.0.0", ProductInfo.Version);
    }

    [Fact]
    public async Task Navigate_Hsi_ContextualActions_HomeBack()
    {
        var services = new ServiceCollection();
        services.AddMfdCore();
        services.AddMfdUi();
        using var provider = services.BuildServiceProvider();

        var navigation = provider.GetRequiredService<IMfdNavigationService>();
        using var hsi = ActivatorUtilities.CreateInstance<NavigationSystemsPageViewModel>(provider, navigation);

        Assert.True(navigation.Navigate(MfdPageKey.Hsi));
        Assert.Equal(MfdPageKey.Hsi, navigation.CurrentPage);

        Assert.True(navigation.InvokePageAction(NavigationSystemsActionIds.Hsi));
        Assert.Equal(NavigationSystemsSection.Hsi, hsi.CurrentSection);
        Assert.True(navigation.InvokePageAction(NavigationSystemsActionIds.Navigation));
        Assert.Equal(NavigationSystemsSection.Navigation, hsi.CurrentSection);
        Assert.True(navigation.InvokePageAction(NavigationSystemsActionIds.Cdi));
        Assert.Equal(NavigationSystemsSection.Cdi, hsi.CurrentSection);
        Assert.True(navigation.InvokePageAction(NavigationSystemsActionIds.Waypoint));
        Assert.Equal(NavigationSystemsSection.Waypoint, hsi.CurrentSection);
        Assert.True(navigation.InvokePageAction(NavigationSystemsActionIds.Wind));
        Assert.Equal(NavigationSystemsSection.Wind, hsi.CurrentSection);
        Assert.True(navigation.InvokePageAction(NavigationSystemsActionIds.Status));
        Assert.Equal(NavigationSystemsSection.Status, hsi.CurrentSection);

        Assert.True(navigation.CanGoBack);
        Assert.True(navigation.GoBack());
        navigation.GoHome();
        Assert.Equal(MfdPageKey.Home, navigation.CurrentPage);
        Assert.False(navigation.CanGoBack);
    }

    [Fact]
    public async Task Hsi_MissingData_ShowUnavailableNotZero()
    {
        var services = new ServiceCollection();
        services.AddMfdCore();
        services.AddMfdUi();
        using var provider = services.BuildServiceProvider();
        var navigation = provider.GetRequiredService<IMfdNavigationService>();

        using var hsi = ActivatorUtilities.CreateInstance<NavigationSystemsPageViewModel>(provider, navigation);
        Assert.Equal("Unavailable", hsi.StatusLabel);
        Assert.Contains(hsi.Rows, r => !r.IsAvailable && r.ValueText != "0");
    }

    [Fact]
    public async Task ExistingPages_StillNavigate_NonRegression()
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
    public void HsiViewModel_HasNoSimConnectOrHidDependency()
    {
        var forbidden = new[]
        {
            "MFDConnect.SimConnect",
            "Microsoft.FlightSimulator.SimConnect",
            "HidSharp",
        };

        var refs = typeof(NavigationSystemsPageViewModel).Assembly.GetReferencedAssemblies()
            .Select(a => a.Name ?? "");
        foreach (var name in forbidden)
        {
            Assert.DoesNotContain(refs, r => r.Equals(name, StringComparison.OrdinalIgnoreCase));
        }

        Assert.False(MfdContextualNavigationRules.LooksLikePhysicalButtonId(NavigationSystemsActionIds.Cdi));
    }

    [Fact]
    public void Catalog_IncludesHsi()
    {
        var services = new ServiceCollection();
        services.AddMfdCore();
        services.AddMfdUi();
        using var provider = services.BuildServiceProvider();
        var navigation = provider.GetRequiredService<IMfdNavigationService>();

        Assert.Equal(17, navigation.Catalog.Count);
        Assert.Contains(navigation.Catalog, d => d.Key == MfdPageKey.Hsi);
        Assert.Contains(navigation.Catalog, d => d.Key == MfdPageKey.Radios);
        Assert.Contains(navigation.Catalog, d => d.Key == MfdPageKey.Autopilot);
    }
}
