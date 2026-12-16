using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using MFDConnect.Core.Aircraft;
using MFDConnect.Core.Configuration;
using MFDConnect.Core.DependencyInjection;
using MFDConnect.Core.Display;
using MFDConnect.Core.Fakes;
using MFDConnect.Core.Session;
using MFDConnect.Core.Telemetry;
using MFDConnect.Shared;
using MFDConnect.Shared.Contracts;
using MFDConnect.Shared.Models.AircraftState;
using MFDConnect.Shared.Models.Configuration;
using MFDConnect.Shared.Models.Session;
using MFDConnect.Shared.Models.Telemetry;

namespace MFDConnect.Core.Tests;

/// <summary>007.4 — DI singleton, shared session alignment, diagnostics bridge.</summary>
public sealed class AircraftStateDiSessionTests
{
    [Fact]
    public void AddMfdCore_RegistersAircraftStateServiceAsSingleton()
    {
        var services = new ServiceCollection();
        services.AddMfdCore();

        Assert.Contains(services, d =>
            d.ServiceType == typeof(AircraftStateService) && d.Lifetime == ServiceLifetime.Singleton);
        Assert.Contains(services, d =>
            d.ServiceType == typeof(IAircraftStateService) && d.Lifetime == ServiceLifetime.Singleton);
    }

    [Fact]
    public void Di_ResolvesSingleAircraftStateServiceAndStore()
    {
        using var provider = BuildCoreProvider();

        var a = provider.GetRequiredService<IAircraftStateService>();
        var b = provider.GetRequiredService<IAircraftStateService>();
        var concrete = provider.GetRequiredService<AircraftStateService>();
        var coordinator = provider.GetRequiredService<AircraftStateCoordinator>();

        Assert.Same(a, b);
        Assert.Same(a, concrete);
        Assert.Same(concrete.Store, provider.GetRequiredService<AircraftStateService>().Store);
        Assert.Same(coordinator.Source, provider.GetRequiredService<ITelemetryProvider>());
    }

    [Fact]
    public void Di_ResolvesSingleDomainBusAcrossFacadeResolutions()
    {
        using var provider = BuildCoreProvider();

        var first = provider.GetRequiredService<AircraftStateService>();
        var second = provider.GetRequiredService<IAircraftStateService>();
        Assert.Same(first, second);
        Assert.Same(first.Store, ((AircraftStateService)second).Store);
    }

    [Fact]
    public async Task SessionStartStop_AreUnique_DomainDoesNotOwnLifecycle()
    {
        using var provider = BuildManualCoreProvider();
        var telemetry = provider.GetRequiredService<FakeTelemetryProvider>();
        var aircraft = provider.GetRequiredService<AircraftStateService>();
        var orchestrator = CreateOrchestrator(provider, telemetry);

        Assert.Null(typeof(IAircraftStateService).GetMethod("StartAsync"));
        Assert.Null(typeof(IAircraftStateService).GetMethod("StopAsync"));

        Assert.Equal(SimulatorConnectionState.Stopped, telemetry.ConnectionState);
        Assert.Equal(AircraftStateAvailability.None, aircraft.Availability);

        var start = await orchestrator.StartAsync();
        Assert.True(start.Succeeded);
        Assert.Equal(SimulatorConnectionState.Connected, telemetry.ConnectionState);
        Assert.Same(aircraft, provider.GetRequiredService<IAircraftStateService>());

        telemetry.PublishNextSnapshot();
        Assert.Equal(AircraftStateAvailability.Ready, aircraft.Availability);

        var stop = await orchestrator.StopAsync();
        Assert.True(stop.Succeeded);
        Assert.Equal(SimulatorConnectionState.Stopped, telemetry.ConnectionState);
        Assert.Equal(AircraftStateAvailability.Unavailable, aircraft.Availability);
        Assert.Equal(AircraftDegradationLevel.Hard, aircraft.Degradation);

        // Domain singleton survives session stop (same instance for next session).
        Assert.Same(aircraft, provider.GetRequiredService<IAircraftStateService>());
    }

    [Fact]
    public async Task MultiWindows_ShareSameAircraftStateInstance()
    {
        using var provider = BuildManualCoreProvider();
        var aircraft = provider.GetRequiredService<IAircraftStateService>();
        var sharedFactory = provider.GetRequiredService<ISessionSharedResourceFactory>();
        var instanceFactory = provider.GetRequiredService<IMfdRuntimeInstanceFactory>();
        var plan = CreatePlan(instanceCount: 3);

        var resources = await sharedFactory.CreateAsync(plan, CancellationToken.None);
        var instances = new List<IMfdRuntimeInstance>();
        foreach (var planned in plan.Instances)
        {
            instances.Add(await instanceFactory.CreateAsync(planned, resources, CancellationToken.None));
        }

        Assert.Equal(3, instances.Count);
        Assert.Same(aircraft, provider.GetRequiredService<IAircraftStateService>());
        Assert.Same(
            ((AircraftStateService)aircraft).Store,
            provider.GetRequiredService<AircraftStateService>().Store);

        foreach (var instance in instances)
        {
            await instance.DisposeAsync();
        }

        await resources.DisposeAsync();
    }

    [Fact]
    public async Task ClosingOneWindow_DoesNotStopAircraftState()
    {
        using var provider = BuildManualCoreProvider();
        var telemetry = provider.GetRequiredService<FakeTelemetryProvider>();
        var aircraft = provider.GetRequiredService<AircraftStateService>();
        var sharedFactory = provider.GetRequiredService<ISessionSharedResourceFactory>();
        var instanceFactory = provider.GetRequiredService<IMfdRuntimeInstanceFactory>();
        var plan = CreatePlan(instanceCount: 2);

        var resources = await sharedFactory.CreateAsync(plan, CancellationToken.None);
        var first = await instanceFactory.CreateAsync(plan.Instances[0], resources, CancellationToken.None);
        var second = await instanceFactory.CreateAsync(plan.Instances[1], resources, CancellationToken.None);

        telemetry.PublishNextSnapshot();
        var sequence = aircraft.Current!.Metadata.Sequence;

        await first.StopAsync(CancellationToken.None);
        await first.DisposeAsync();

        Assert.Equal(SimulatorConnectionState.Connected, telemetry.ConnectionState);
        Assert.Equal(AircraftStateAvailability.Ready, aircraft.Availability);
        Assert.Equal(sequence, aircraft.Current!.Metadata.Sequence);
        Assert.Equal(RuntimeInstanceLifecycleState.Ready, second.Snapshot.LifecycleState);

        await second.DisposeAsync();
        await resources.DisposeAsync();
    }

    [Fact]
    public async Task DisposeSharedResources_StopsTelemetry_DomainRemainsAlive()
    {
        using var provider = BuildManualCoreProvider();
        var telemetry = provider.GetRequiredService<FakeTelemetryProvider>();
        var aircraft = provider.GetRequiredService<AircraftStateService>();
        var factory = provider.GetRequiredService<ISessionSharedResourceFactory>();

        var resources = await factory.CreateAsync(CreatePlan(), CancellationToken.None);
        telemetry.PublishNextSnapshot();
        Assert.Equal(AircraftStateAvailability.Ready, aircraft.Availability);

        await resources.DisposeAsync();

        Assert.Equal(SimulatorConnectionState.Stopped, telemetry.ConnectionState);
        Assert.Equal(AircraftStateAvailability.Unavailable, aircraft.Availability);
        Assert.Same(aircraft, provider.GetRequiredService<AircraftStateService>());
    }

    [Fact]
    public async Task AfterServiceDispose_NoNotifications()
    {
        await using var telemetry = CreateManualTelemetry();
        using var coordinator = new AircraftStateCoordinator(telemetry);
        var service = new AircraftStateService(coordinator);
        await coordinator.StartAsync();

        var notifications = 0;
        service.StateChanged += (_, _) => notifications++;
        service.AvailabilityChanged += (_, _) => notifications++;
        service.DegradationChanged += (_, _) => notifications++;

        telemetry.PublishNextSnapshot();
        Assert.True(notifications > 0);
        var before = notifications;

        service.Dispose();
        telemetry.PublishNextSnapshot();
        await telemetry.StopAsync();

        Assert.Equal(before, notifications);
    }

    [Fact]
    public async Task DiagnosticsBridge_PushesAircraftStateCounters()
    {
        using var provider = BuildManualCoreProvider();
        var telemetry = provider.GetRequiredService<FakeTelemetryProvider>();
        var aircraft = provider.GetRequiredService<AircraftStateService>();
        var diagnostics = provider.GetRequiredService<IDiagnosticService>();
        var orchestrator = CreateOrchestrator(provider, telemetry);

        var changed = 0;
        diagnostics.Changed += (_, _) => changed++;

        Assert.Contains(
            diagnostics.GetServiceStatuses(),
            s => s.Name == "AircraftState" && s.Status.Contains("None", StringComparison.Ordinal));

        var start = await orchestrator.StartAsync();
        Assert.True(start.Succeeded);

        telemetry.PublishNextSnapshot();
        Assert.Equal(AircraftStateAvailability.Ready, aircraft.Availability);
        Assert.True(changed > 0);

        var status = Assert.Single(
            diagnostics.GetServiceStatuses(),
            s => s.Name == "AircraftState");
        Assert.Contains("Ready", status.Status, StringComparison.Ordinal);
        Assert.Contains("accepted=", status.Status, StringComparison.Ordinal);
        Assert.Contains("suppressed=", status.Status, StringComparison.Ordinal);
        Assert.Contains("subs=", status.Status, StringComparison.Ordinal);
        Assert.Contains("drops=", status.Status, StringComparison.Ordinal);
        Assert.Contains($"seq={aircraft.Diagnostics.LastSequence}", status.Status, StringComparison.Ordinal);
        Assert.Equal(aircraft.Diagnostics.PublishAcceptedCount, CountToken(status.Status, "accepted="));

        Assert.Contains(
            diagnostics.GetRecentLogs(),
            l => l.Source == "Lifecycle" && l.Message.Contains("AircraftState", StringComparison.Ordinal));

        await orchestrator.StopAsync();

        status = Assert.Single(
            diagnostics.GetServiceStatuses(),
            s => s.Name == "AircraftState");
        Assert.Contains("Unavailable", status.Status, StringComparison.Ordinal);
        Assert.Contains("Hard", status.Status, StringComparison.Ordinal);
    }

    [Fact]
    public void CoreAssembly_HasNoUiOrSimConnectReferences()
    {
        var core = typeof(AircraftStateService).Assembly;
        foreach (var name in core.GetReferencedAssemblies().Select(a => a.Name))
        {
            Assert.False(
                name is not null && name.Contains("SimConnect", StringComparison.OrdinalIgnoreCase),
                $"Core must not reference: {name}");
            Assert.DoesNotContain("Microsoft.UI", name, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("Microsoft.WindowsAppSDK", name, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("Microsoft.FlightSimulator", name, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("MFDConnect.Launcher", name, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("MFDConnect.UI", name, StringComparison.OrdinalIgnoreCase);
        }
    }

    private static ServiceProvider BuildCoreProvider() =>
        new ServiceCollection()
            .AddMfdCore()
            .BuildServiceProvider(new ServiceProviderOptions
            {
                ValidateOnBuild = true,
                ValidateScopes = true,
            });

    private static ServiceProvider BuildManualCoreProvider()
    {
        var services = new ServiceCollection();
        services.AddMfdCore();
        services.RemoveAll<FakeTelemetryOptions>();
        services.AddSingleton(CreateManualOptions());
        return services.BuildServiceProvider(new ServiceProviderOptions
        {
            ValidateOnBuild = true,
            ValidateScopes = true,
        });
    }

    private static FakeTelemetryOptions CreateManualOptions() =>
        new()
        {
            AutoPublishSnapshots = false,
            AutoGenerateSamples = false,
            AutoReconnectOnLoss = false,
            AutoWaitForSimulator = false,
            SnapshotPeriod = Timeout.InfiniteTimeSpan,
            GenerationPeriod = Timeout.InfiniteTimeSpan,
            StartingDelay = TimeSpan.Zero,
            ConnectingDelay = TimeSpan.Zero,
            ReconnectDelay = TimeSpan.Zero,
            SimulatorAvailableOnStart = true,
        };

    private static FakeTelemetryProvider CreateManualTelemetry() =>
        new(CreateManualOptions());

    private static LauncherSessionOrchestrator CreateOrchestrator(
        IServiceProvider provider,
        ITelemetryProvider telemetry)
    {
        var configuration = CreateLaunchableService();
        var displays = provider.GetRequiredService<IDisplayProvider>();
        return new LauncherSessionOrchestrator(
            configuration,
            displays,
            new SessionStartValidator(),
            new SessionPlanner(displays, new DisplayTargetResolver()),
            new TelemetrySessionSharedResourceFactory(telemetry),
            provider.GetRequiredService<IMfdRuntimeInstanceFactory>());
    }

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

    private static long CountToken(string status, string token)
    {
        var start = status.IndexOf(token, StringComparison.Ordinal);
        Assert.True(start >= 0);
        start += token.Length;
        var end = status.IndexOf(' ', start);
        var slice = end < 0 ? status[start..] : status[start..end];
        return long.Parse(slice);
    }
}
