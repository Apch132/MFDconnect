using Microsoft.Extensions.DependencyInjection;
using MFDConnect.Core.Aircraft;
using MFDConnect.Core.DependencyInjection;
using MFDConnect.Core.Fakes;
using MFDConnect.Core.Session;
using MFDConnect.Core.Telemetry;
using MFDConnect.Shared.Contracts;

namespace MFDConnect.Core.Tests;

public sealed class FakeProviderRegistrationTests
{
    [Fact]
    public void AddMfdCore_RegistersFakeProviderContracts()
    {
        var services = new ServiceCollection();
        services.AddMfdCore();

        Assert.Contains(services, d => d.ServiceType == typeof(IDisplayProvider));
        Assert.Contains(services, d => d.ServiceType == typeof(ID1DisplayClassifier));
        Assert.Contains(services, d => d.ServiceType == typeof(IDisplayTargetResolver));
        Assert.Contains(services, d => d.ServiceType == typeof(IHardwareProvider));
        Assert.Contains(services, d => d.ServiceType == typeof(IHardwareDeviceClassifier));
        Assert.Contains(services, d => d.ServiceType == typeof(IHardwareTargetResolver));
        Assert.Contains(services, d => d.ServiceType == typeof(IFunctionBindingResolver));
        Assert.Contains(services, d => d.ServiceType == typeof(ILauncherSessionOrchestrator));
        Assert.Contains(services, d => d.ServiceType == typeof(IMfdRuntimeInstanceFactory));
        Assert.Contains(services, d => d.ServiceType == typeof(ISessionPlanner));
        Assert.Contains(services, d => d.ServiceType == typeof(IProfileService));
        Assert.Contains(services, d => d.ServiceType == typeof(IDiagnosticService));
        Assert.Contains(services, d => d.ServiceType == typeof(ILauncherConfigurationService));
        Assert.Contains(services, d => d.ServiceType == typeof(ITelemetryProvider));
        Assert.Contains(services, d => d.ServiceType == typeof(ISimulatorCommandPort));
        Assert.Contains(services, d => d.ServiceType == typeof(AircraftStateCoordinator));
        Assert.Contains(services, d => d.ServiceType == typeof(AircraftStateService));
        Assert.Contains(services, d => d.ServiceType == typeof(IAircraftStateService));
        Assert.Contains(services, d => d.ServiceType == typeof(FakeTelemetryProvider));
        Assert.Contains(services, d => d.ServiceType == typeof(ISessionSharedResourceFactory));
    }

    [Fact]
    public void BuildServiceProvider_ResolvesAllFakeContracts()
    {
        var services = new ServiceCollection();
        services.AddMfdCore();

        using var provider = services.BuildServiceProvider(new ServiceProviderOptions
        {
            ValidateOnBuild = true,
            ValidateScopes = true,
        });

        Assert.NotNull(provider.GetRequiredService<IDisplayProvider>());
        Assert.NotNull(provider.GetRequiredService<ID1DisplayClassifier>());
        Assert.NotNull(provider.GetRequiredService<IDisplayTargetResolver>());
        Assert.NotNull(provider.GetRequiredService<IHardwareProvider>());
        Assert.NotNull(provider.GetRequiredService<IHardwareDeviceClassifier>());
        Assert.NotNull(provider.GetRequiredService<IHardwareTargetResolver>());
        Assert.NotNull(provider.GetRequiredService<IFunctionBindingResolver>());
        Assert.NotNull(provider.GetRequiredService<ILauncherSessionOrchestrator>());
        Assert.NotNull(provider.GetRequiredService<IProfileService>());
        Assert.NotNull(provider.GetRequiredService<IDiagnosticService>());
        Assert.NotNull(provider.GetRequiredService<ILauncherConfigurationService>());
        Assert.NotNull(provider.GetRequiredService<ITelemetryProvider>());
        Assert.NotNull(provider.GetRequiredService<ISimulatorCommandPort>());
        Assert.NotNull(provider.GetRequiredService<AircraftStateCoordinator>());
        Assert.NotNull(provider.GetRequiredService<IAircraftStateService>());
        Assert.NotNull(provider.GetRequiredService<AircraftStateService>());
    }

    [Fact]
    public void TelemetryProvider_IsSingletonSharedAcrossConsumers()
    {
        var services = new ServiceCollection();
        services.AddMfdCore();
        using var provider = services.BuildServiceProvider();

        var a = provider.GetRequiredService<ITelemetryProvider>();
        var b = provider.GetRequiredService<ITelemetryProvider>();
        var fake = provider.GetRequiredService<FakeTelemetryProvider>();
        var coordinator = provider.GetRequiredService<AircraftStateCoordinator>();
        var commands = provider.GetRequiredService<ISimulatorCommandPort>();
        var aircraftA = provider.GetRequiredService<IAircraftStateService>();
        var aircraftB = provider.GetRequiredService<AircraftStateService>();

        Assert.Same(a, b);
        Assert.Same(a, fake);
        Assert.Same(a, coordinator.Source);
        Assert.Same(fake, commands);
        Assert.Same(aircraftA, aircraftB);
        Assert.IsType<TelemetrySessionSharedResourceFactory>(
            provider.GetRequiredService<ISessionSharedResourceFactory>());
    }
}
