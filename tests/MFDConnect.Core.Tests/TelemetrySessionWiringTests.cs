using Microsoft.Extensions.DependencyInjection;
using MFDConnect.Core.Configuration;
using MFDConnect.Core.DependencyInjection;
using MFDConnect.Core.Display;
using MFDConnect.Core.Fakes;
using MFDConnect.Core.Session;
using MFDConnect.Core.Telemetry;
using MFDConnect.Shared;
using MFDConnect.Shared.Contracts;
using MFDConnect.Shared.Models.Configuration;
using MFDConnect.Shared.Models.Session;
using MFDConnect.Shared.Models.Telemetry;

namespace MFDConnect.Core.Tests;

public sealed class TelemetrySessionWiringTests
{
    [Fact]
    public void AddMfdCore_RegistersTelemetrySessionSharedResourceFactory()
    {
        var services = new ServiceCollection();
        services.AddMfdCore();

        Assert.Contains(services, d => d.ServiceType == typeof(ISessionSharedResourceFactory));
        using var provider = services.BuildServiceProvider();
        var factory = provider.GetRequiredService<ISessionSharedResourceFactory>();
        Assert.IsType<TelemetrySessionSharedResourceFactory>(factory);
    }

    [Fact]
    public void TelemetryProvider_IsSingleton_AcrossDiConsumers()
    {
        var services = new ServiceCollection();
        services.AddMfdCore();
        using var provider = services.BuildServiceProvider();

        var a = provider.GetRequiredService<ITelemetryProvider>();
        var b = provider.GetRequiredService<ITelemetryProvider>();
        var factory = provider.GetRequiredService<ISessionSharedResourceFactory>();
        var diagnostics = provider.GetRequiredService<IDiagnosticService>();
        var orchestrator = provider.GetRequiredService<ILauncherSessionOrchestrator>();

        Assert.Same(a, b);
        Assert.Same(a, provider.GetRequiredService<FakeTelemetryProvider>());
        Assert.NotNull(factory);
        Assert.NotNull(diagnostics);
        Assert.NotNull(orchestrator);
        Assert.Contains("disconnected", diagnostics.ConnectionStatusLabel, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task SharedResourceFactory_CreatesUniqueSessionBag_StartsProviderOnce()
    {
        await using var telemetry = CreateManualTelemetry();
        var factory = new TelemetrySessionSharedResourceFactory(telemetry);
        var plan = CreatePlan();

        Assert.Equal(SimulatorConnectionState.Stopped, telemetry.ConnectionState);

        var resources = await factory.CreateAsync(plan, CancellationToken.None);

        Assert.True(resources.IsReady);
        Assert.Contains(SessionPlanner.SharedSimConnectKey, resources.ResourceKeys);
        Assert.Same(telemetry, Assert.IsType<TelemetrySessionSharedResources>(resources).Telemetry);
        Assert.NotEqual(SimulatorConnectionState.Stopped, telemetry.ConnectionState);
        Assert.Equal(SimulatorConnectionState.Connected, telemetry.ConnectionState);

        // Second CreateAsync reuses the same singleton provider (Start is idempotent).
        var second = await factory.CreateAsync(plan, CancellationToken.None);
        Assert.Same(telemetry, Assert.IsType<TelemetrySessionSharedResources>(second).Telemetry);
        Assert.Equal(SimulatorConnectionState.Connected, telemetry.ConnectionState);

        await second.DisposeAsync();
        await resources.DisposeAsync();
        Assert.Equal(SimulatorConnectionState.Stopped, telemetry.ConnectionState);
    }

    [Fact]
    public async Task MultipleRuntimeInstances_ShareSameTelemetryProvider()
    {
        await using var telemetry = CreateManualTelemetry();
        var sharedFactory = new TelemetrySessionSharedResourceFactory(telemetry);
        var instanceFactory = new FakeMfdRuntimeInstanceFactory();
        var plan = CreatePlan(instanceCount: 3);

        var resources = await sharedFactory.CreateAsync(plan, CancellationToken.None);
        var instances = new List<IMfdRuntimeInstance>();
        foreach (var planned in plan.Instances)
        {
            instances.Add(await instanceFactory.CreateAsync(planned, resources, CancellationToken.None));
        }

        Assert.Equal(3, instances.Count);
        Assert.Same(telemetry, Assert.IsType<TelemetrySessionSharedResources>(resources).Telemetry);
        Assert.Equal(SimulatorConnectionState.Connected, telemetry.ConnectionState);

        foreach (var instance in instances)
        {
            await instance.DisposeAsync();
        }

        await resources.DisposeAsync();
    }

    [Fact]
    public async Task ClosingOneInstance_DoesNotStopSharedTelemetry()
    {
        await using var telemetry = CreateManualTelemetry();
        var sharedFactory = new TelemetrySessionSharedResourceFactory(telemetry);
        var instanceFactory = new FakeMfdRuntimeInstanceFactory();
        var plan = CreatePlan(instanceCount: 2);

        var resources = await sharedFactory.CreateAsync(plan, CancellationToken.None);
        var first = await instanceFactory.CreateAsync(plan.Instances[0], resources, CancellationToken.None);
        var second = await instanceFactory.CreateAsync(plan.Instances[1], resources, CancellationToken.None);

        await first.StopAsync(CancellationToken.None);
        await first.DisposeAsync();

        Assert.Equal(SimulatorConnectionState.Connected, telemetry.ConnectionState);
        Assert.Equal(RuntimeInstanceLifecycleState.Ready, second.Snapshot.LifecycleState);

        await second.DisposeAsync();
        await resources.DisposeAsync();
        Assert.Equal(SimulatorConnectionState.Stopped, telemetry.ConnectionState);
    }

    [Fact]
    public async Task ClosingLastSharedResources_StopsTelemetry()
    {
        await using var telemetry = CreateManualTelemetry();
        var factory = new TelemetrySessionSharedResourceFactory(telemetry);
        var resources = await factory.CreateAsync(CreatePlan(), CancellationToken.None);

        Assert.Equal(SimulatorConnectionState.Connected, telemetry.ConnectionState);

        await resources.DisposeAsync();

        Assert.Equal(SimulatorConnectionState.Stopped, telemetry.ConnectionState);

        // Dispose is unique / idempotent.
        await resources.DisposeAsync();
        Assert.Equal(SimulatorConnectionState.Stopped, telemetry.ConnectionState);
    }

    [Fact]
    public async Task StartStop_AreUnique_ViaSharedResources()
    {
        await using var telemetry = CreateManualTelemetry();
        var factory = new TelemetrySessionSharedResourceFactory(telemetry);
        var plan = CreatePlan();

        var first = await factory.CreateAsync(plan, CancellationToken.None);
        var second = await factory.CreateAsync(plan, CancellationToken.None); // coalesced Start
        Assert.Equal(SimulatorConnectionState.Connected, telemetry.ConnectionState);

        await first.DisposeAsync();
        Assert.Equal(SimulatorConnectionState.Stopped, telemetry.ConnectionState);

        await second.DisposeAsync(); // idempotent Stop
        Assert.Equal(SimulatorConnectionState.Stopped, telemetry.ConnectionState);

        await telemetry.StopAsync(); // still idempotent
        Assert.Equal(SimulatorConnectionState.Stopped, telemetry.ConnectionState);
    }

    [Fact]
    public async Task SessionOrchestrator_StartStop_WiresTelemetryLifecycle()
    {
        await using var telemetry = CreateManualTelemetry();
        var configuration = CreateLaunchableService();
        var displays = new FakeDisplayProvider();
        var orchestrator = new LauncherSessionOrchestrator(
            configuration,
            displays,
            new SessionStartValidator(),
            new SessionPlanner(displays, new DisplayTargetResolver()),
            new TelemetrySessionSharedResourceFactory(telemetry),
            new FakeMfdRuntimeInstanceFactory());

        Assert.Equal(SimulatorConnectionState.Stopped, telemetry.ConnectionState);

        var start = await orchestrator.StartAsync();
        Assert.True(start.Succeeded);
        Assert.Equal(SessionState.Running, orchestrator.State);
        Assert.Equal(SimulatorConnectionState.Connected, telemetry.ConnectionState);
        Assert.NotNull(orchestrator.CurrentSession?.SharedResources);
        Assert.Contains(
            SessionPlanner.SharedSimConnectKey,
            orchestrator.CurrentSession!.SharedResources!.ResourceKeys);

        var stop = await orchestrator.StopAsync();
        Assert.True(stop.Succeeded);
        Assert.Equal(SessionState.Stopped, orchestrator.State);
        Assert.Equal(SimulatorConnectionState.Stopped, telemetry.ConnectionState);
    }

    [Fact]
    public async Task Session_CanRun_WhileTelemetryWaitsForSimulator()
    {
        await using var telemetry = new FakeTelemetryProvider(new FakeTelemetryOptions
        {
            AutoPublishSnapshots = false,
            AutoGenerateSamples = false,
            SimulatorAvailableOnStart = false,
            AutoWaitForSimulator = false,
            StartingDelay = TimeSpan.Zero,
            ConnectingDelay = TimeSpan.Zero,
        });

        var configuration = CreateLaunchableService();
        var displays = new FakeDisplayProvider();
        var orchestrator = new LauncherSessionOrchestrator(
            configuration,
            displays,
            new SessionStartValidator(),
            new SessionPlanner(displays, new DisplayTargetResolver()),
            new TelemetrySessionSharedResourceFactory(telemetry),
            new FakeMfdRuntimeInstanceFactory());

        var start = await orchestrator.StartAsync();

        Assert.True(start.Succeeded);
        Assert.Equal(SessionState.Running, orchestrator.State);
        Assert.Equal(SimulatorConnectionState.WaitingForSimulator, telemetry.ConnectionState);

        await orchestrator.StopAsync();
        Assert.Equal(SimulatorConnectionState.Stopped, telemetry.ConnectionState);
    }

    [Fact]
    public async Task Diagnostics_ExposeLiveTelemetryAndSession()
    {
        await using var telemetry = CreateManualTelemetry();
        var configuration = CreateLaunchableService();
        var displays = new FakeDisplayProvider();
        var orchestrator = new LauncherSessionOrchestrator(
            configuration,
            displays,
            new SessionStartValidator(),
            new SessionPlanner(displays, new DisplayTargetResolver()),
            new TelemetrySessionSharedResourceFactory(telemetry),
            new FakeMfdRuntimeInstanceFactory());
        var diagnostics = new FakeDiagnosticService(
            hardware: null,
            discovery: null,
            telemetry,
            orchestrator);

        Assert.Contains("disconnected", diagnostics.ConnectionStatusLabel, StringComparison.OrdinalIgnoreCase);

        var changed = 0;
        diagnostics.Changed += (_, _) => changed++;

        var start = await orchestrator.StartAsync();
        Assert.True(start.Succeeded);

        Assert.Contains("connected", diagnostics.ConnectionStatusLabel, StringComparison.OrdinalIgnoreCase);
        Assert.Contains(
            diagnostics.GetProviderStatuses(),
            p => p.Name == "TelemetryConnection" && p.Status.Contains("Connected", StringComparison.Ordinal));
        Assert.Contains(
            diagnostics.GetServiceStatuses(),
            s => s.Name == "SessionOrchestrator" && s.Status.Contains("Running", StringComparison.Ordinal));
        Assert.Contains(diagnostics.GetRecentLogs(), l => l.Source == "SimConnect");
        Assert.True(changed > 0);

        await orchestrator.StopAsync();
        Assert.Contains("disconnected", diagnostics.ConnectionStatusLabel, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void ProductInfo_Is_0_6_6()
    {
        Assert.Equal("1.0.0", ProductInfo.Version);
    }

    [Fact]
    public void SharedAndCore_HaveNoSimConnectSdkPackage()
    {
        foreach (var assembly in new[]
                 {
                     typeof(ITelemetryProvider).Assembly,
                     typeof(FakeTelemetryProvider).Assembly,
                     typeof(TelemetrySessionSharedResourceFactory).Assembly,
                 })
        {
            var names = assembly.GetReferencedAssemblies().Select(a => a.Name).ToHashSet(StringComparer.OrdinalIgnoreCase);
            Assert.DoesNotContain(names, n => n is not null && n.Contains("SimConnect", StringComparison.OrdinalIgnoreCase));
            Assert.DoesNotContain(names, n => n is not null && n.Contains("Microsoft.FlightSimulator", StringComparison.OrdinalIgnoreCase));
        }
    }

    private static FakeTelemetryProvider CreateManualTelemetry() =>
        new(new FakeTelemetryOptions
        {
            AutoPublishSnapshots = false,
            AutoGenerateSamples = false,
            StartingDelay = TimeSpan.Zero,
            ConnectingDelay = TimeSpan.Zero,
            SimulatorAvailableOnStart = true,
        });

    private static SessionPlan CreatePlan(int instanceCount = 1)
    {
        var displays = new FakeDisplayProvider();
        var configuration = CreateLaunchableService();
        while (configuration.Current.Instances.Count < instanceCount)
        {
            AddLaunchableInstance(configuration, $"MFD {configuration.Current.Instances.Count + 1}");
        }

        var validation = new SessionStartValidator().Validate(configuration.Current, configuration.Validate());
        return new SessionPlanner(displays, new DisplayTargetResolver()).BuildPlan(configuration.Current, validation);
    }

    private static InMemoryLauncherConfigurationService CreateLaunchableService()
    {
        var service = new InMemoryLauncherConfigurationService(LauncherConfigurationFactory.CreateEmpty());
        AddLaunchableInstance(service, "Ready MFD");
        return service;
    }

    private static void AddLaunchableInstance(InMemoryLauncherConfigurationService service, string name)
    {
        var instanceId = service.AddInstance(name);
        var displayId = service.AddDisplayTarget(new DisplayTargetConfiguration(
            DisplayTargetId.CreateNew(),
            $"D1-{name}",
            AssociationMode.Manual,
            $"ext-{name}",
            2,
            D1Geometry.PhysicalWidth,
            D1Geometry.PhysicalHeight,
            D1CalibrationConfiguration.Nominal));
        var hardwareId = service.AddHardwareTarget(new HardwareTargetConfiguration(
            HardwareTargetId.CreateNew(),
            $"HW-{name}",
            "MFD",
            AssociationMode.Manual,
            $"hw-{name}"));

        Assert.True(service.AssociateDisplay(instanceId, displayId));
        Assert.True(service.AssociateHardware(instanceId, hardwareId));
    }
}
