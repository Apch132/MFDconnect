using Microsoft.Extensions.DependencyInjection;
using MFDConnect.Core.DependencyInjection;
using MFDConnect.Shared;
using MFDConnect.Shared.Contracts;
using MFDConnect.Shared.Models.Mfd;
using MFDConnect.UI.DependencyInjection;
using MFDConnect.UI.ViewModels.Mfd;

namespace MFDConnect.UI.Tests;

public sealed class EnvironmentSystems0100Tests
{
    [Fact]
    public void ProductInfo_Is_0_10_1()
    {
        Assert.Equal("2.0.0", ProductInfo.Version);
    }

    [Fact]
    public async Task Navigate_Environment_ContextualActions_HomeBack()
    {
        var services = new ServiceCollection();
        services.AddMfdCore();
        services.AddMfdUi();
        using var provider = services.BuildServiceProvider();

        var navigation = provider.GetRequiredService<IMfdNavigationService>();
        using var env = ActivatorUtilities.CreateInstance<EnvironmentSystemsPageViewModel>(provider, navigation);

        Assert.True(navigation.Navigate(MfdPageKey.Environment));
        Assert.Equal(MfdPageKey.Environment, navigation.CurrentPage);

        Assert.True(navigation.InvokePageAction(EnvironmentSystemsActionIds.Atmosphere));
        Assert.Equal(EnvironmentSystemsSection.Atmosphere, env.CurrentSection);
        Assert.True(navigation.InvokePageAction(EnvironmentSystemsActionIds.Wind));
        Assert.Equal(EnvironmentSystemsSection.Wind, env.CurrentSection);
        Assert.True(navigation.InvokePageAction(EnvironmentSystemsActionIds.Weather));
        Assert.Equal(EnvironmentSystemsSection.Weather, env.CurrentSection);
        Assert.True(navigation.InvokePageAction(EnvironmentSystemsActionIds.Time));
        Assert.Equal(EnvironmentSystemsSection.Time, env.CurrentSection);
        Assert.True(navigation.InvokePageAction(EnvironmentSystemsActionIds.Status));
        Assert.Equal(EnvironmentSystemsSection.Status, env.CurrentSection);
        Assert.True(navigation.InvokePageAction(EnvironmentSystemsActionIds.Overview));
        Assert.Equal(EnvironmentSystemsSection.Overview, env.CurrentSection);

        Assert.True(navigation.CanGoBack);
        Assert.True(navigation.GoBack());
        navigation.GoHome();
        Assert.Equal(MfdPageKey.Home, navigation.CurrentPage);
        Assert.False(navigation.CanGoBack);
    }

    [Fact]
    public async Task Environment_MissingData_ShowUnavailableNotZero()
    {
        var services = new ServiceCollection();
        services.AddMfdCore();
        services.AddMfdUi();
        using var provider = services.BuildServiceProvider();
        var navigation = provider.GetRequiredService<IMfdNavigationService>();

        using var env = ActivatorUtilities.CreateInstance<EnvironmentSystemsPageViewModel>(provider, navigation);
        Assert.Equal("Unavailable", env.StatusLabel);
        Assert.Contains(env.Rows, r => !r.IsAvailable && r.ValueText != "0");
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
        Assert.True(navigation.Navigate(MfdPageKey.Environment));
        navigation.GoHome();
        Assert.Equal(MfdPageKey.Home, navigation.CurrentPage);
    }

    [Fact]
    public void EnvironmentViewModel_HasNoSimConnectOrHidDependency()
    {
        var forbidden = new[]
        {
            "MFDConnect.SimConnect",
            "Microsoft.FlightSimulator.SimConnect",
            "HidSharp",
        };

        var refs = typeof(EnvironmentSystemsPageViewModel).Assembly.GetReferencedAssemblies()
            .Select(a => a.Name ?? "");
        foreach (var name in forbidden)
        {
            Assert.DoesNotContain(refs, r => r.Equals(name, StringComparison.OrdinalIgnoreCase));
        }

        Assert.False(MfdContextualNavigationRules.LooksLikePhysicalButtonId(EnvironmentSystemsActionIds.Atmosphere));
    }

    [Fact]
    public void Catalog_IncludesEnvironment()
    {
        var services = new ServiceCollection();
        services.AddMfdCore();
        services.AddMfdUi();
        using var provider = services.BuildServiceProvider();
        var navigation = provider.GetRequiredService<IMfdNavigationService>();

        Assert.Equal(17, navigation.Catalog.Count);
        Assert.Contains(navigation.Catalog, d => d.Key == MfdPageKey.Environment);
        Assert.Contains(navigation.Catalog, d => d.Key == MfdPageKey.Hsi);
        Assert.Contains(navigation.Catalog, d => d.Key == MfdPageKey.Radios);
    }

    [Fact]
    public void Home_OpenEnvironment_CommandExists()
    {
        var services = new ServiceCollection();
        services.AddMfdCore();
        services.AddMfdUi();
        using var provider = services.BuildServiceProvider();
        var navigation = provider.GetRequiredService<IMfdNavigationService>();

        Assert.True(navigation.Navigate(MfdPageKey.Environment));
        Assert.Equal(MfdPageKey.Environment, navigation.CurrentPage);
    }
}
