using Microsoft.Extensions.DependencyInjection;
using MFDConnect.Core.Configuration;
using MFDConnect.Core.DependencyInjection;
using MFDConnect.Core.Fakes;
using MFDConnect.Shared;
using MFDConnect.Shared.Contracts;
using MFDConnect.Shared.Models;
using MFDConnect.Shared.Models.Configuration;
using MFDConnect.Shared.Models.Session;
using MFDConnect.UI.DependencyInjection;
using MFDConnect.UI.ViewModels.Launcher;

namespace MFDConnect.UI.Tests;

public sealed class LauncherCompositionTests
{
    [Fact]
    public void AddMfdUi_RegistersLauncherShellAndPages()
    {
        var services = new ServiceCollection();
        services.AddMfdCore();
        services.AddMfdUi();

        Assert.Contains(services, d => d.ServiceType == typeof(LauncherViewModel));
        Assert.Contains(services, d => d.ServiceType == typeof(ILauncherNavigationService));
        Assert.Contains(services, d => d.ServiceType == typeof(HomePageViewModel));
        Assert.Contains(services, d => d.ServiceType == typeof(AboutPageViewModel));
        Assert.DoesNotContain(services, d => d.ServiceType.Name is
            "UxProfilePage" or "UxProfilePageViewModel" or "ProfilesPage" or "ProfilesPageViewModel");
    }

    [Fact]
    public void BuildServiceProvider_ResolvesLauncherViewModel()
    {
        var services = new ServiceCollection();
        services.AddMfdCore();
        services.AddMfdUi();

        using var provider = services.BuildServiceProvider(new ServiceProviderOptions
        {
            ValidateOnBuild = true,
            ValidateScopes = true,
        });

        var viewModel = provider.GetRequiredService<LauncherViewModel>();
        Assert.Equal(ProductInfo.Name, viewModel.ProductName);
        Assert.Equal(ProductInfo.Version, viewModel.ProductVersion);
        Assert.Equal(new[]
        {
            LauncherPageKey.Home, LauncherPageKey.Displays, LauncherPageKey.Hardware,
            LauncherPageKey.MfdLayout, LauncherPageKey.Settings, LauncherPageKey.Diagnostics, LauncherPageKey.About,
        }, viewModel.NavItems.Select(item => item.Key).ToArray());
        Assert.Equal(LauncherPageKey.Home, viewModel.SelectedPage);
        Assert.False(viewModel.IsSessionRunning);
        Assert.True(viewModel.CanStart);
        Assert.False(viewModel.CanStop);
    }

    [Fact]
    public async Task SessionOrchestrator_StartStop_TogglesState_WhenLaunchable()
    {
        var configuration = new InMemoryLauncherConfigurationService(LauncherConfigurationFactory.CreateEmpty());
        var instanceId = configuration.AddInstance("Ready");
        var displayId = configuration.AddDisplayTarget(new DisplayTargetConfiguration(
            DisplayTargetId.CreateNew(), "D1", AssociationMode.Manual, "d", 1, 768, 1024, D1CalibrationConfiguration.Nominal));
        var hardwareId = configuration.AddHardwareTarget(new HardwareTargetConfiguration(
            HardwareTargetId.CreateNew(), "MFD", "MFD", AssociationMode.Manual, "h"));
        configuration.AssociateDisplay(instanceId, displayId);
        configuration.AssociateHardware(instanceId, hardwareId);

        var session = CreateOrchestrator(configuration);
        Assert.Equal(SessionState.Idle, session.State);

        await session.StartAsync();
        Assert.Equal(SessionState.Running, session.State);
        Assert.Equal("Running", session.StatusLabel);

        await session.StopAsync();
        Assert.Equal(SessionState.Stopped, session.State);
        Assert.Equal("Stopped", session.StatusLabel);
    }

    [Fact]
    public void FakeProviders_ExposeSimulatedCatalogue()
    {
        var displays = new FakeDisplayProvider();
        var hardware = new FakeHardwareProvider();
        var profiles = new FakeProfileService();
        var diagnostics = new FakeDiagnosticService();

        Assert.Equal(2, displays.DisplayCount);
        Assert.Equal(1, displays.MfdCandidateCount);
        Assert.Single(hardware.GetDevices());
        Assert.NotNull(profiles.ActiveProfile);
        Assert.Equal(3, profiles.GetProfiles().Count);
        Assert.Contains("disconnected", diagnostics.ConnectionStatusLabel, StringComparison.OrdinalIgnoreCase);
        Assert.NotEmpty(diagnostics.GetRecentLogs());
    }

    [Fact]
    public async Task LauncherViewModel_StartStop_UpdatesIndicators()
    {
        var services = new ServiceCollection();
        services.AddMfdCore();
        services.AddMfdUi();

        using var provider = services.BuildServiceProvider();
        var configuration = provider.GetRequiredService<ILauncherConfigurationService>();
        var displayId = configuration.AddDisplayTarget(new DisplayTargetConfiguration(
            DisplayTargetId.CreateNew(),
            "D1",
            AssociationMode.Manual,
            "ext",
            1,
            768,
            1024,
            D1CalibrationConfiguration.Nominal));
        var hardwareId = configuration.AddHardwareTarget(new HardwareTargetConfiguration(
            HardwareTargetId.CreateNew(),
            "MFD",
            "MFD",
            AssociationMode.Manual,
            "hw"));
        var instanceId = configuration.Current.Instances[0].Id;
        configuration.AssociateDisplay(instanceId, displayId);
        configuration.AssociateHardware(instanceId, hardwareId);

        var viewModel = provider.GetRequiredService<LauncherViewModel>();

        await viewModel.StartCommand.ExecuteAsync(null);
        Assert.True(viewModel.IsSessionRunning);
        Assert.Equal("Session running", viewModel.SessionStatusLabel);
        Assert.Equal("Session running", viewModel.GeneralStatusLabel);
        Assert.False(viewModel.CanStart);
        Assert.True(viewModel.CanStop);
        Assert.True(viewModel.RuntimeInstanceCount >= 1);
        Assert.True(viewModel.ReadyInstanceCount >= 1);

        await viewModel.StopCommand.ExecuteAsync(null);
        Assert.False(viewModel.IsSessionRunning);
        Assert.Equal("Session stopped", viewModel.SessionStatusLabel);
        Assert.True(viewModel.CanStart);
    }

    [Fact]
    public void NavigationService_Navigate_UpdatesCurrentPage()
    {
        var services = new ServiceCollection();
        services.AddMfdCore();
        services.AddMfdUi();

        using var provider = services.BuildServiceProvider();
        var navigation = provider.GetRequiredService<ILauncherNavigationService>();

        Assert.Equal(LauncherPageKey.Home, navigation.CurrentPage);
        navigation.Navigate(LauncherPageKey.Diagnostics);
        Assert.Equal(LauncherPageKey.Diagnostics, navigation.CurrentPage);
        navigation.Navigate(LauncherPageKey.About);
        Assert.Equal(LauncherPageKey.About, navigation.CurrentPage);
        Assert.Throws<ArgumentOutOfRangeException>(() => navigation.Navigate((LauncherPageKey)3));
        Assert.Throws<ArgumentOutOfRangeException>(() => navigation.Navigate((LauncherPageKey)4));
        Assert.Equal(LauncherPageKey.About, navigation.CurrentPage);
    }

    [Fact]
    public async Task HomeAndDiagnostics_ProjectSessionOrchestrator()
    {
        var services = new ServiceCollection();
        services.AddMfdCore();
        services.AddMfdUi();

        using var provider = services.BuildServiceProvider();
        MakeLaunchable(provider.GetRequiredService<ILauncherConfigurationService>());

        var home = provider.GetRequiredService<HomePageViewModel>();
        var diagnostics = provider.GetRequiredService<DiagnosticsPageViewModel>();
        var launcher = provider.GetRequiredService<LauncherViewModel>();

        await launcher.StartCommand.ExecuteAsync(null);

        Assert.Equal("Session running", home.SessionStatus);
        Assert.True(home.RuntimeInstanceCount >= 1);
        Assert.NotEqual("—", diagnostics.SessionIdLabel);
        Assert.NotEmpty(diagnostics.RuntimeInstances);
    }

    private static ILauncherSessionOrchestrator CreateOrchestrator(ILauncherConfigurationService configuration)
    {
        var services = new ServiceCollection();
        services.AddSingleton(configuration);
        services.AddSingleton<IDisplayProvider, Core.Fakes.FakeDisplayProvider>();
        services.AddSingleton<ID1DisplayClassifier, Core.Display.D1DisplayClassifier>();
        services.AddSingleton<IDisplayTargetResolver, Core.Display.DisplayTargetResolver>();
        services.AddSingleton<ISessionStartValidator, Core.Session.SessionStartValidator>();
        services.AddSingleton<ISessionPlanner, Core.Session.SessionPlanner>();
        services.AddSingleton<ISessionSharedResourceFactory, Core.Session.FakeSessionSharedResourceFactory>();
        services.AddSingleton<IMfdRuntimeInstanceFactory, Core.Session.FakeMfdRuntimeInstanceFactory>();
        services.AddSingleton<ILauncherSessionOrchestrator, Core.Session.LauncherSessionOrchestrator>();
        return services.BuildServiceProvider().GetRequiredService<ILauncherSessionOrchestrator>();
    }

    private static void MakeLaunchable(ILauncherConfigurationService configuration)
    {
        var displayId = configuration.AddDisplayTarget(new DisplayTargetConfiguration(
            DisplayTargetId.CreateNew(),
            "D1",
            AssociationMode.Manual,
            "ext",
            1,
            768,
            1024,
            D1CalibrationConfiguration.Nominal));
        var hardwareId = configuration.AddHardwareTarget(new HardwareTargetConfiguration(
            HardwareTargetId.CreateNew(),
            "MFD",
            "MFD",
            AssociationMode.Manual,
            "hw"));
        var instanceId = configuration.Current.Instances[0].Id;
        configuration.AssociateDisplay(instanceId, displayId);
        configuration.AssociateHardware(instanceId, hardwareId);
    }
}
