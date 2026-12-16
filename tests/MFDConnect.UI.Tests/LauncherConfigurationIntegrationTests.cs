using Microsoft.Extensions.DependencyInjection;
using MFDConnect.Core.DependencyInjection;
using MFDConnect.Shared.Contracts;
using MFDConnect.Shared.Models.Display;
using MFDConnect.UI.DependencyInjection;
using MFDConnect.UI.ViewModels.Launcher;

namespace MFDConnect.UI.Tests;

public sealed class LauncherConfigurationIntegrationTests
{
    [Fact]
    public void ViewModels_UseCentralConfigurationService_AndAutoAssociateUniqueD1()
    {
        using var provider = BuildProvider();
        var configuration = provider.GetRequiredService<ILauncherConfigurationService>();
        var home = provider.GetRequiredService<HomePageViewModel>();
        var displays = provider.GetRequiredService<DisplaysPageViewModel>();
        var hardware = provider.GetRequiredService<HardwarePageViewModel>();
        var diagnostics = provider.GetRequiredService<DiagnosticsPageViewModel>();
        var launcher = provider.GetRequiredService<LauncherViewModel>();

        Assert.Equal(configuration.Current.Instances.Count, home.InstanceCount);
        Assert.Equal(configuration.Current.DisplayTargets.Count, displays.ConfiguredAssociations.Count);
        Assert.Equal(2, displays.ObservedDisplays.Count);
        Assert.Contains(displays.ObservedDisplays, d => d.WindowsDisplayNumber == 1);
        Assert.Contains(displays.ObservedDisplays, d => d.Classification == D1Classification.Probable);
        Assert.Contains(displays.Instances, i => i.DisplayName == "MFD 1");
        Assert.Equal(configuration.Current.HardwareTargets.Count, hardware.ConfiguredAssociations.Count);
        Assert.Single(hardware.ObservedDevices);
        Assert.Single(hardware.PhysicalMfds);
        Assert.Empty(hardware.SimulationPeripherals);
        Assert.Equal(0, hardware.IgnoredHidCount);
        Assert.Equal(configuration.Current.SchemaVersion, diagnostics.SchemaVersion);
        Assert.True(configuration.Validation.IsLaunchable);
        Assert.Equal("Ready", launcher.GeneralStatusLabel);
        Assert.Equal("Configuration ready", home.ReadinessLabel);
    }

    [Fact]
    public void AddMfdCore_RegistersConfigurationService()
    {
        var services = new ServiceCollection();
        services.AddMfdCore();

        Assert.Contains(services, d => d.ServiceType == typeof(ILauncherConfigurationService));
    }

    [Fact]
    public async Task LauncherStart_WhenLaunchable_BecomesRunning()
    {
        using var provider = BuildProvider();
        var launcher = provider.GetRequiredService<LauncherViewModel>();
        Assert.True(launcher.CanStart);

        await launcher.StartCommand.ExecuteAsync(null);

        Assert.True(launcher.IsSessionRunning);
        Assert.Equal("Session running", launcher.SessionStatusLabel);
    }

    [Fact]
    public async Task LauncherStart_WhenNotLaunchable_StaysIdle()
    {
        using var provider = BuildProvider();
        var configuration = provider.GetRequiredService<ILauncherConfigurationService>();
        var launcher = provider.GetRequiredService<LauncherViewModel>();

        // Strip associations to force a non-launchable state after auto-setup.
        var instance = configuration.Current.Instances.Single();
        configuration.AssociateDisplay(instance.Id, null);
        configuration.AssociateHardware(instance.Id, null);

        Assert.False(configuration.Validation.IsLaunchable);
        Assert.False(launcher.CanStart);

        await launcher.StartCommand.ExecuteAsync(null);

        Assert.False(launcher.IsSessionRunning);
    }

    private static ServiceProvider BuildProvider()
    {
        var services = new ServiceCollection();
        services.AddMfdCore();
        services.AddMfdUi();
        return services.BuildServiceProvider(new ServiceProviderOptions
        {
            ValidateOnBuild = true,
            ValidateScopes = true,
        });
    }
}
