using Microsoft.Extensions.DependencyInjection;
using MFDConnect.Core.DependencyInjection;
using MFDConnect.Core.Fakes;
using MFDConnect.Core.Telemetry;
using MFDConnect.Shared;
using MFDConnect.Shared.Contracts;
using MFDConnect.Shared.Models.Mfd;
using MFDConnect.Shared.Presentation;
using MFDConnect.UI.DependencyInjection;
using MFDConnect.UI.Navigation;
using MFDConnect.UI.ViewModels.Mfd;

namespace MFDConnect.UI.Tests;

public sealed class FunctionalPages0090Tests
{
    [Fact]
    public void ProductInfo_MatchesSharedVersion()
    {
        Assert.Equal("1.0.0", ProductInfo.Version);
    }

    [Fact]
    public void AddMfdUi_RegistersOperationalNavigationAndPages()
    {
        var services = new ServiceCollection();
        services.AddMfdCore();
        services.AddMfdUi();

        Assert.Contains(services, d => d.ServiceType == typeof(IMfdNavigationService));
        Assert.Contains(services, d => d.ServiceType == typeof(IMfdPageFactory));
        Assert.Contains(services, d => d.ServiceType == typeof(HudPageViewModel));
        Assert.Contains(services, d => d.ServiceType == typeof(EnginePageViewModel));
        Assert.Contains(services, d => d.ServiceType == typeof(SimStatusPageViewModel));
        Assert.Contains(services, d => d.ServiceType == typeof(FuelSystemsPageViewModel));
        Assert.Contains(services, d => d.ServiceType == typeof(ElectricalSystemsPageViewModel));
        Assert.Contains(services, d => d.ServiceType == typeof(HydraulicsSystemsPageViewModel));
        Assert.Contains(services, d => d.ServiceType == typeof(GearSystemsPageViewModel));
        Assert.Contains(services, d => d.ServiceType == typeof(RadiosSystemsPageViewModel));
        Assert.Contains(services, d => d.ServiceType == typeof(AutopilotSystemsPageViewModel));
        Assert.Contains(services, d => d.ServiceType == typeof(NavigationSystemsPageViewModel));
        Assert.Contains(services, d => d.ServiceType == typeof(EnvironmentSystemsPageViewModel));
        Assert.Contains(services, d => d.ServiceType == typeof(ChecklistPageViewModel));
        Assert.Contains(services, d => d.ServiceType == typeof(MapPageViewModel));
        Assert.Contains(services, d => d.ServiceType == typeof(SettingsPageViewModel));
        Assert.Contains(services, d => d.ServiceType == typeof(HardwareRuntimePageViewModel));
    }

    [Fact]
    public void Navigation_HomeBack_ReturnsHomeWithoutModuleStack()
    {
        var services = new ServiceCollection();
        services.AddMfdCore();
        services.AddMfdUi();
        using var provider = services.BuildServiceProvider();

        var navigation = provider.GetRequiredService<IMfdNavigationService>();
        Assert.Equal(MfdPageKey.Home, navigation.CurrentPage);
        Assert.Equal(MfdPageFamily.Action, navigation.CurrentFamily);
        Assert.False(navigation.CanGoBack);
        Assert.Equal(17, navigation.Catalog.Count);

        Assert.True(navigation.Navigate(MfdPageKey.Engine));
        Assert.Equal(MfdPageKey.Engine, navigation.CurrentPage);
        Assert.True(navigation.CanGoBack);

        // 016.4A — domain-page-to-domain-page blocked; BACK always returns HOME.
        Assert.False(navigation.Navigate(MfdPageKey.Info));
        Assert.Equal(MfdPageKey.Engine, navigation.CurrentPage);

        Assert.True(navigation.GoBack());
        Assert.Equal(MfdPageKey.Home, navigation.CurrentPage);
        Assert.False(navigation.CanGoBack);

        Assert.False(navigation.GoBack());
        Assert.Equal(MfdPageKey.Home, navigation.CurrentPage);

        navigation.GoHome();
        Assert.Equal(MfdPageKey.Home, navigation.CurrentPage);
        Assert.False(navigation.CanGoBack);
    }

    [Fact]
    public void TelemetryDisplay_DoesNotInventValues()
    {
        var missing = MFDConnect.Shared.Models.Telemetry.TelemetryValue<double>.Unsupported();
        Assert.Equal(TelemetryDisplay.Placeholder, TelemetryDisplay.Format(missing, "0.0"));
        Assert.Equal("N/S", TelemetryDisplay.QualityHint(missing));

        var now = DateTimeOffset.UtcNow;
        var current = MFDConnect.Shared.Models.Telemetry.TelemetryValue<double>.Current(123.4, now);
        Assert.Equal("123", TelemetryDisplay.Format(current, "0"));
    }

    [Fact]
    public async Task HudPageViewModel_ProjectsAircraftStateFields()
    {
        var services = new ServiceCollection();
        services.AddMfdCore();
        services.AddMfdUi();
        using var provider = services.BuildServiceProvider();

        var telemetry = provider.GetRequiredService<FakeTelemetryProvider>();
        var coordinator = provider.GetRequiredService<AircraftStateCoordinator>();
        await coordinator.StartAsync();

        using var hud = provider.GetRequiredService<HudPageViewModel>();
        telemetry.PublishNextSnapshot();

        Assert.NotEqual(TelemetryDisplay.Placeholder, hud.SequenceLabel);
        Assert.True(hud.HasAirspeed);
        Assert.True(hud.HasAltitude);
        Assert.Equal("HUD", hud.PageTitle);
    }

    [Fact]
    public async Task EnginePageViewModel_ExposesPresentationTitle()
    {
        var services = new ServiceCollection();
        services.AddMfdCore();
        services.AddMfdUi();
        using var provider = services.BuildServiceProvider();

        var telemetry = provider.GetRequiredService<FakeTelemetryProvider>();
        var coordinator = provider.GetRequiredService<AircraftStateCoordinator>();
        await coordinator.StartAsync();

        using var engine = provider.GetRequiredService<EnginePageViewModel>();
        telemetry.PublishNextSnapshot();

        Assert.Equal("ENGINE", engine.PageTitle);
        Assert.True(engine.PropulsiveEngineCount >= 0);
        Assert.False(string.IsNullOrWhiteSpace(engine.TitleText));
    }

    [Fact]
    public async Task EnginePage_BindsOnlyFromAircraftStateService_ShowsActiveAndThrottle()
    {
        var services = new ServiceCollection();
        services.AddMfdCore();
        services.AddMfdUi();
        using var provider = services.BuildServiceProvider();

        var aircraft = provider.GetRequiredService<IAircraftStateService>();
        var telemetry = provider.GetRequiredService<FakeTelemetryProvider>();
        var coordinator = provider.GetRequiredService<AircraftStateCoordinator>();
        await coordinator.StartAsync();

        using var engine = provider.GetRequiredService<EnginePageViewModel>();
        telemetry.PublishNextSnapshot();

        Assert.Same(aircraft, provider.GetRequiredService<IAircraftStateService>());
        Assert.True(engine.HasEngineCount);
        Assert.True(engine.PropulsiveEngineCount >= 1);
        Assert.Contains("ENGINE", engine.TitleText, StringComparison.Ordinal);
    }

    [Fact]
    public void Navigation_HomeKey_IsRoot()
    {
        var services = new ServiceCollection();
        services.AddMfdCore();
        services.AddMfdUi();
        using var provider = services.BuildServiceProvider();

        var navigation = provider.GetRequiredService<IMfdNavigationService>();
        Assert.Equal(MfdPageKey.Home, navigation.CurrentPage);
        Assert.Equal(17, navigation.Catalog.Count);
        Assert.Contains(navigation.Catalog, d => d.Key == MfdPageKey.Home);

        Assert.True(navigation.Navigate(MfdPageKey.Engine));
        Assert.True(navigation.Navigate(MfdPageKey.Home));
        Assert.Equal(MfdPageKey.Home, navigation.CurrentPage);

        navigation.GoHome();
        Assert.Equal(MfdPageKey.Home, navigation.CurrentPage);
        Assert.False(navigation.CanGoBack);
    }
}
