using MFDConnect.Core.Configuration;
using MFDConnect.Core.Display;
using MFDConnect.Core.Fakes;
using MFDConnect.Core.Session;
using MFDConnect.Shared;
using MFDConnect.Shared.Contracts;
using MFDConnect.Shared.Models.Configuration;
using MFDConnect.Shared.Models.Session;

namespace MFDConnect.Core.Tests;

public sealed class SessionOrchestratorTests
{
    [Fact]
    public void InitialState_IsIdle()
    {
        var orchestrator = CreateOrchestrator(CreateLaunchableService());
        Assert.Equal(SessionState.Idle, orchestrator.State);
        Assert.Equal("Idle", orchestrator.StatusLabel);
        Assert.True(orchestrator.CanStart);
        Assert.False(orchestrator.CanStop);
        Assert.Null(orchestrator.CurrentSession);
    }

    [Fact]
    public async Task Start_WithNonLaunchableConfiguration_IsRejected()
    {
        var configuration = new InMemoryLauncherConfigurationService();
        var orchestrator = CreateOrchestrator(configuration);

        var result = await orchestrator.StartAsync();

        Assert.False(result.Succeeded);
        Assert.Equal(SessionState.Idle, orchestrator.State);
        Assert.Contains("not launchable", result.Message, StringComparison.OrdinalIgnoreCase);
        Assert.Null(orchestrator.CurrentSession);
    }

    [Fact]
    public async Task Start_WithZeroLaunchableInstances_IsRejected()
    {
        var configuration = new InMemoryLauncherConfigurationService(LauncherConfigurationFactory.CreateEmpty());
        var orchestrator = CreateOrchestrator(configuration);

        var result = await orchestrator.StartAsync();

        Assert.False(result.Succeeded);
        Assert.Equal(SessionState.Idle, orchestrator.State);
        Assert.False(result.Validation?.IsAllowed ?? true);
    }

    [Fact]
    public async Task Start_WithOneLaunchableInstance_BecomesRunning()
    {
        var orchestrator = CreateOrchestrator(CreateLaunchableService());

        var result = await orchestrator.StartAsync();

        Assert.True(result.Succeeded);
        Assert.Equal(SessionState.Running, orchestrator.State);
        Assert.Equal("Running", orchestrator.StatusLabel);
        Assert.NotNull(orchestrator.CurrentSession);
        Assert.Equal(1, orchestrator.CurrentSession!.ReadyInstanceCount);
        Assert.NotEqual(default, orchestrator.CurrentSession.SessionId);
    }

    [Fact]
    public async Task Start_WithMultipleInstances_CreatesDynamicRuntimeCollection()
    {
        var configuration = CreateLaunchableService();
        AddLaunchableInstance(configuration, "MFD B");
        AddLaunchableInstance(configuration, "MFD C");
        var orchestrator = CreateOrchestrator(configuration);

        var result = await orchestrator.StartAsync();

        Assert.True(result.Succeeded);
        Assert.Equal(3, orchestrator.CurrentSession!.RuntimeInstanceCount);
        Assert.Equal(3, orchestrator.CurrentSession.ReadyInstanceCount);
        Assert.DoesNotContain(orchestrator.CurrentSession.Instances, i => i.DisplayName is "Mfd1" or "Mfd2" or "Mfd3");
    }

    [Fact]
    public void SessionPlan_BuildsWithoutSideEffects()
    {
        var configuration = CreateLaunchableService();
        var cfgBefore = configuration.Current;
        var validation = new SessionStartValidator().Validate(cfgBefore, configuration.Validate());
        var displays = new FakeDisplayProvider();
        var plan = new SessionPlanner(displays, new DisplayTargetResolver()).BuildPlan(cfgBefore, validation);

        Assert.Equal(cfgBefore.Id, plan.ConfigurationId);
        Assert.Equal(cfgBefore.ActiveUxProfileId, plan.ActiveUxProfileId);
        Assert.Equal("Dark Tactical", plan.ActiveUxProfileName);
        Assert.Single(plan.Instances);
        Assert.Equal(cfgBefore.Instances[0].Calibration, plan.Instances[0].Calibration);
        Assert.Equal(cfgBefore.Instances[0].DisplayTargetId, plan.Instances[0].DisplayTargetId);
        Assert.Equal(cfgBefore.Instances[0].HardwareTargetId, plan.Instances[0].HardwareTargetId);
        Assert.Equal(cfgBefore.Instances[0].InitialDestination.Key, plan.Instances[0].InitialDestination.Key);
        Assert.True(plan.Instances[0].IsPlacementReady);
        Assert.NotNull(plan.Instances[0].ResolvedTarget);
        Assert.Same(cfgBefore, configuration.Current);
        Assert.Equal(cfgBefore.Id, configuration.Current.Id);
    }

    [Fact]
    public async Task Start_PublishesStartingThenRunning()
    {
        var shared = new FakeSessionSharedResourceFactory { CreationDelay = TimeSpan.FromMilliseconds(40) };
        var factory = new FakeMfdRuntimeInstanceFactory();
        var orchestrator = CreateOrchestrator(CreateLaunchableService(), shared, factory);
        var states = new List<SessionState>();
        orchestrator.StateChanged += (_, _) => states.Add(orchestrator.State);

        var startTask = orchestrator.StartAsync();
        await Task.Delay(10);
        Assert.Contains(SessionState.Starting, states);
        await startTask;

        Assert.Equal(SessionState.Running, orchestrator.State);
        Assert.Contains(SessionState.Running, states);
    }

    [Fact]
    public async Task Stop_FromRunning_BecomesStopped()
    {
        var orchestrator = CreateOrchestrator(CreateLaunchableService());
        await orchestrator.StartAsync();

        var stop = await orchestrator.StopAsync();

        Assert.True(stop.Succeeded);
        Assert.Equal(SessionState.Stopped, orchestrator.State);
        Assert.Equal("Stopped", orchestrator.StatusLabel);
        Assert.True(orchestrator.CanStart);
    }

    [Fact]
    public async Task Stop_IsIdempotent()
    {
        var orchestrator = CreateOrchestrator(CreateLaunchableService());
        await orchestrator.StartAsync();
        await orchestrator.StopAsync();

        var second = await orchestrator.StopAsync();

        Assert.True(second.Succeeded);
        Assert.Equal(SessionState.Stopped, orchestrator.State);
    }

    [Fact]
    public async Task DoubleStart_IsRefused()
    {
        var orchestrator = CreateOrchestrator(CreateLaunchableService());
        await orchestrator.StartAsync();

        var second = await orchestrator.StartAsync();

        Assert.False(second.Succeeded);
        Assert.Contains("already", second.Message, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(SessionState.Running, orchestrator.State);
    }

    [Fact]
    public async Task Stop_DuringStarting_CancelsAndStops()
    {
        var shared = new FakeSessionSharedResourceFactory { CreationDelay = TimeSpan.FromMilliseconds(200) };
        var orchestrator = CreateOrchestrator(CreateLaunchableService(), shared, new FakeMfdRuntimeInstanceFactory());

        var startTask = orchestrator.StartAsync();
        await Task.Delay(20);
        Assert.Equal(SessionState.Starting, orchestrator.State);

        var stopTask = orchestrator.StopAsync();
        await Task.WhenAll(startTask, stopTask);

        Assert.True(orchestrator.State is SessionState.Stopped or SessionState.Faulted or SessionState.Idle);
        Assert.True(orchestrator.CanStart);
    }

    [Fact]
    public async Task Start_Cancellation_StopsCleanly()
    {
        var shared = new PendingResources();
        var orchestrator = CreateOrchestrator(CreateLaunchableService(), shared, new FakeMfdRuntimeInstanceFactory());
        using var cts = new CancellationTokenSource();

        var start = orchestrator.StartAsync(cts.Token);
        await shared.Entered.Task.WaitAsync(TimeSpan.FromSeconds(5));
        cts.Cancel();
        var result = await start.WaitAsync(TimeSpan.FromSeconds(5));

        Assert.False(result.Succeeded);
        Assert.Equal(SessionState.Stopped, orchestrator.State);
        Assert.Contains("cancel", result.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task ExceptionDuringInstanceCreation_CollectsFault_AndRunsIfOtherReady()
    {
        var configuration = CreateLaunchableService();
        AddLaunchableInstance(configuration, "Will Fail");
        var failId = configuration.Current.Instances.First(i => i.DisplayName == "Will Fail").Id;
        var factory = new FakeMfdRuntimeInstanceFactory
        {
            FailWhen = planned => planned.ConfigurationInstanceId == failId
                ? new InvalidOperationException("boom")
                : null,
        };
        var orchestrator = CreateOrchestrator(configuration, instanceFactory: factory);

        var result = await orchestrator.StartAsync();

        Assert.True(result.Succeeded);
        Assert.Equal(SessionState.Running, orchestrator.State);
        Assert.Equal(1, orchestrator.CurrentSession!.ReadyInstanceCount);
        Assert.Equal(1, orchestrator.CurrentSession.FaultedInstanceCount);
        Assert.Contains(orchestrator.CurrentSession.Instances, i => i.LocalError == "boom");
    }

    [Fact]
    public async Task PartialStart_WhenAllInstancesFail_FaultsAndCleansUp()
    {
        var factory = new FakeMfdRuntimeInstanceFactory
        {
            FailWhen = _ => new InvalidOperationException("create failed"),
        };
        var orchestrator = CreateOrchestrator(CreateLaunchableService(), instanceFactory: factory);

        var result = await orchestrator.StartAsync();

        Assert.False(result.Succeeded);
        Assert.Equal(SessionState.Faulted, orchestrator.State);
        Assert.Equal(0, orchestrator.CurrentSession!.ReadyInstanceCount);
        Assert.True(orchestrator.CurrentSession.FaultedInstanceCount >= 1);
        Assert.Null(orchestrator.CurrentSession.SharedResources);
    }

    [Fact]
    public async Task SharedResourceFailure_DoesNotBlockVisibleWindows()
    {
        var shared = new FakeSessionSharedResourceFactory
        {
            FailWith = new InvalidOperationException("shared boom"),
        };
        var factory = new FakeMfdRuntimeInstanceFactory();
        var orchestrator = CreateOrchestrator(CreateLaunchableService(), shared, factory);

        var result = await orchestrator.StartAsync();

        Assert.True(result.Succeeded);
        Assert.Equal(SessionState.Running, orchestrator.State);
        Assert.Equal(1, orchestrator.CurrentSession!.ReadyInstanceCount);
        Assert.True(factory.CreatedInstances[0].Snapshot.IsVisible);
        Assert.Contains("shared boom", result.Message, StringComparison.OrdinalIgnoreCase);
        Assert.Contains(
            orchestrator.CurrentSession.Diagnostics,
            d => d.Contains("sharedWarning", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public async Task Session_DoesNotMutateConfiguration()
    {
        var configuration = CreateLaunchableService();
        var before = configuration.Current;
        var orchestrator = CreateOrchestrator(configuration);

        await orchestrator.StartAsync();
        await orchestrator.StopAsync();

        Assert.Equal(before.Id, configuration.Current.Id);
        Assert.Equal(before.Instances.Count, configuration.Current.Instances.Count);
        Assert.Equal(before.Instances[0].Id, configuration.Current.Instances[0].Id);
        Assert.DoesNotContain(typeof(SessionState).Name, before.GetType().GetProperties().Select(p => p.Name));
    }

    [Fact]
    public async Task RuntimeInstances_HaveStableIndependentIdentities()
    {
        var configuration = CreateLaunchableService();
        AddLaunchableInstance(configuration, "Second");
        var orchestrator = CreateOrchestrator(configuration);

        await orchestrator.StartAsync();

        var ids = orchestrator.CurrentSession!.Instances.Select(i => i.RuntimeId.Value).ToList();
        Assert.Equal(ids.Count, ids.Distinct(StringComparer.Ordinal).Count());
        Assert.All(orchestrator.CurrentSession.Instances, i => Assert.False(string.IsNullOrWhiteSpace(i.RuntimeId.Value)));
        Assert.All(
            orchestrator.CurrentSession.Instances,
            i => Assert.Contains(configuration.Current.Instances, c => c.Id == i.ConfigurationInstanceId));
    }

    [Fact]
    public void SharedAssembly_HasNoWindowsHidOrSimConnectDependencies()
    {
        var assembly = typeof(SessionSnapshot).Assembly;
        var referenced = assembly.GetReferencedAssemblies().Select(a => a.Name).ToHashSet(StringComparer.OrdinalIgnoreCase);

        Assert.DoesNotContain(referenced, n => n is not null && n.Contains("Microsoft.UI", StringComparison.OrdinalIgnoreCase));
        Assert.DoesNotContain(referenced, n => n is not null && n.Contains("SimConnect", StringComparison.OrdinalIgnoreCase));
        Assert.DoesNotContain(referenced, n => n is not null && n.Contains("Hid", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void CoreAssembly_SessionTypes_HaveNoWindowsUiDependency()
    {
        var assembly = typeof(LauncherSessionOrchestrator).Assembly;
        var referenced = assembly.GetReferencedAssemblies().Select(a => a.Name).ToHashSet(StringComparer.OrdinalIgnoreCase);

        Assert.DoesNotContain(referenced, n => n is not null && n.Contains("Microsoft.UI", StringComparison.OrdinalIgnoreCase));
        Assert.DoesNotContain(referenced, n => n is not null && n.Contains("SimConnect", StringComparison.OrdinalIgnoreCase));
    }

    private sealed class PendingResources : ISessionSharedResourceFactory
    {
        internal readonly TaskCompletionSource Entered = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public async Task<ISessionSharedResources> CreateAsync(SessionPlan plan, CancellationToken cancellationToken)
        {
            Entered.TrySetResult();
            await Task.Delay(Timeout.InfiniteTimeSpan, cancellationToken);
            throw new InvalidOperationException("Expected cancellation during resource creation.");
        }
    }

    private static LauncherSessionOrchestrator CreateOrchestrator(
        ILauncherConfigurationService configuration,
        ISessionSharedResourceFactory? shared = null,
        IMfdRuntimeInstanceFactory? instanceFactory = null,
        IDisplayProvider? displays = null)
    {
        var displayProvider = displays ?? new FakeDisplayProvider();
        var planner = new SessionPlanner(displayProvider, new DisplayTargetResolver());
        return new(
            configuration,
            displayProvider,
            new SessionStartValidator(),
            planner,
            shared ?? new FakeSessionSharedResourceFactory(),
            instanceFactory ?? new FakeMfdRuntimeInstanceFactory());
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
