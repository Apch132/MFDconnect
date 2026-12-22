using MFDConnect.Core.Configuration;
using MFDConnect.Core.Display;
using MFDConnect.Core.Fakes;
using MFDConnect.Core.Session;
using MFDConnect.Shared;
using MFDConnect.Shared.Contracts;
using MFDConnect.Shared.Models.Configuration;
using MFDConnect.Shared.Models.Display;
using MFDConnect.Shared.Models.Session;

namespace MFDConnect.Core.Tests;

/// <summary>010.2B — visible window invariant, placement validation, SimConnect independence.</summary>
public sealed class WindowVisibility0102BTests
{
    [Fact]
    public void Placement_ValidNegativeCoordinates_IntersectingDisplay_Accepted()
    {
        var display = CreateDisplay(
            id: "d1",
            x: -768,
            y: 1388,
            width: 768,
            height: 1024,
            number: 2,
            primary: false);
        var requested = WindowPlacementProposal.ForPhysicalD1(display.Bounds, allowManualMove: false);

        var result = WindowPlacementValidator.Validate(requested, display, [display]);

        Assert.True(result.IsValid);
        Assert.False(result.FallbackUsed);
        Assert.Equal(requested.WindowX, result.Applied.WindowX);
        Assert.Equal(requested.WindowY, result.Applied.WindowY);
    }

    [Fact]
    public void Placement_OffScreen_Detected_And_DesktopFallback_Explicit()
    {
        var primary = CreateDisplay("primary", 0, 0, 1920, 1080, 1, primary: true);
        var requested = WindowPlacementProposal.ForPhysicalD1(
            new DisplayRectangle(-5000, -5000, 768, 1024),
            allowManualMove: false);

        var result = WindowPlacementValidator.Validate(requested, targetDisplay: null, [primary]);

        Assert.True(result.IsValid);
        Assert.True(result.FallbackUsed);
        Assert.Equal(MfdDisplayMode.DesktopFallback, result.Applied.DisplayMode);
        Assert.Contains("off-screen", result.Reason, StringComparison.OrdinalIgnoreCase);
        Assert.True(
            WindowPlacementValidator.HasMinimumIntersection(
                new DisplayRectangle(
                    result.Applied.WindowX,
                    result.Applied.WindowY,
                    result.Applied.WindowWidth,
                    result.Applied.WindowHeight),
                primary.Bounds));
    }

    [Fact]
    public void Placement_NoActiveDisplay_IsInvalid()
    {
        var requested = WindowPlacementProposal.ForPhysicalD1(
            new DisplayRectangle(0, 0, 768, 1024),
            allowManualMove: false);

        var result = WindowPlacementValidator.Validate(requested, null, Array.Empty<DisplayInfo>());

        Assert.False(result.IsValid);
        Assert.False(result.FallbackUsed);
    }

    [Fact]
    public async Task Start_CreatesLogicalInstance_WithWindowCreatedAndVisible()
    {
        var factory = new FakeMfdRuntimeInstanceFactory();
        var orchestrator = CreateOrchestrator(factory);

        var result = await orchestrator.StartAsync();

        Assert.True(result.Succeeded);
        var snap = Assert.Single(orchestrator.CurrentSession!.Instances);
        Assert.Equal(RuntimeInstanceLifecycleState.Ready, snap.LifecycleState);
        Assert.True(snap.WindowCreated);
        Assert.True(snap.IsVisible);
        Assert.False(snap.IsClosed);
        Assert.NotNull(snap.Hwnd);
        Assert.Equal(1, factory.ActivateCallCount);
        Assert.Single(factory.CreatedInstances);
    }

    [Fact]
    public async Task Start_KeepsStrongReference_ForSessionLifetime()
    {
        var factory = new FakeMfdRuntimeInstanceFactory();
        var orchestrator = CreateOrchestrator(factory);

        await orchestrator.StartAsync();
        var held = factory.CreatedInstances[0];

        Assert.Same(held, Assert.Single(factory.CreatedInstances));
        Assert.Equal(held.Snapshot.RuntimeId, orchestrator.CurrentSession!.Instances[0].RuntimeId);
        Assert.True(ReferenceEquals(held, factory.CreatedInstances[0]));
    }

    [Fact]
    public async Task Ready_RequiresActivate_AndVisibility()
    {
        var factory = new FakeMfdRuntimeInstanceFactory { SimulateVisible = false };
        var orchestrator = CreateOrchestrator(factory);

        var result = await orchestrator.StartAsync();

        Assert.False(result.Succeeded);
        Assert.Equal(SessionState.Faulted, orchestrator.State);
        Assert.Equal(0, orchestrator.CurrentSession!.ReadyInstanceCount);
        Assert.True(factory.ActivateCallCount >= 1);
        Assert.All(
            orchestrator.CurrentSession.Instances,
            i => Assert.NotEqual(RuntimeInstanceLifecycleState.Ready, i.LifecycleState));
    }

    [Fact]
    public async Task CreationFailure_NeverPublishesReady()
    {
        var factory = new FakeMfdRuntimeInstanceFactory
        {
            FailWhen = _ => new InvalidOperationException("create boom"),
        };
        var orchestrator = CreateOrchestrator(factory);

        var result = await orchestrator.StartAsync();

        Assert.False(result.Succeeded);
        Assert.Equal(0, orchestrator.CurrentSession!.ReadyInstanceCount);
        Assert.DoesNotContain(
            orchestrator.CurrentSession.Instances,
            i => i.LifecycleState == RuntimeInstanceLifecycleState.Ready);
        Assert.Contains(
            orchestrator.CurrentSession.Instances,
            i => i.LifecycleState == RuntimeInstanceLifecycleState.Faulted && i.WindowCreated == false);
    }

    [Fact]
    public async Task PlacementFallback_IsExplicit_OnInstanceSnapshot()
    {
        var factory = new FakeMfdRuntimeInstanceFactory { ForcePlacementFallback = true };
        var orchestrator = CreateOrchestrator(factory);

        var result = await orchestrator.StartAsync();

        Assert.True(result.Succeeded);
        var snap = Assert.Single(
            orchestrator.CurrentSession!.Instances,
            i => i.LifecycleState == RuntimeInstanceLifecycleState.Ready);
        Assert.True(snap.PlacementFallbackUsed);
        Assert.Contains("Fallback", snap.LastWindowTransition, StringComparison.OrdinalIgnoreCase);
        Assert.NotEqual(snap.RequestedBounds, snap.AppliedBounds);
    }

    [Fact]
    public async Task SharedResourceFault_WindowStillReadyVisible()
    {
        var shared = new FakeSessionSharedResourceFactory
        {
            FailWith = new InvalidOperationException("provider Faulted"),
        };
        var factory = new FakeMfdRuntimeInstanceFactory();
        var orchestrator = CreateOrchestrator(factory, shared);

        var result = await orchestrator.StartAsync();

        Assert.True(result.Succeeded);
        Assert.Equal(SessionState.Running, orchestrator.State);
        Assert.True(Assert.Single(factory.CreatedInstances).Snapshot.IsVisible);
        Assert.Contains("Faulted", result.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task SharedResourceSlowConnecting_WindowsCreatedFirst()
    {
        var shared = new FakeSessionSharedResourceFactory { CreationDelay = TimeSpan.FromMilliseconds(80) };
        var factory = new FakeMfdRuntimeInstanceFactory();
        var orchestrator = CreateOrchestrator(factory, shared);

        var startTask = orchestrator.StartAsync();
        await Task.Delay(30);

        Assert.Equal(SessionState.Starting, orchestrator.State);
        Assert.NotEmpty(factory.CreatedInstances);
        Assert.True(factory.CreatedInstances[0].Snapshot.IsVisible);
        Assert.True(factory.CreatedInstances[0].Snapshot.WindowCreated);

        await startTask;
        Assert.Equal(SessionState.Running, orchestrator.State);
    }

    [Fact]
    public async Task Stop_ClosesWindow_And_Start_Recreates()
    {
        var factory = new FakeMfdRuntimeInstanceFactory();
        var orchestrator = CreateOrchestrator(factory);

        await orchestrator.StartAsync();
        var firstId = factory.CreatedInstances[0].Snapshot.RuntimeId;
        await orchestrator.StopAsync();

        Assert.True(factory.CreatedInstances[0].Snapshot.IsClosed);
        Assert.False(factory.CreatedInstances[0].Snapshot.IsVisible);

        await orchestrator.StartAsync();
        Assert.Equal(2, factory.CreatedInstances.Count);
        Assert.NotEqual(firstId, factory.CreatedInstances[1].Snapshot.RuntimeId);
        Assert.True(factory.CreatedInstances[1].Snapshot.IsVisible);
        Assert.False(factory.CreatedInstances[1].Snapshot.IsClosed);
    }

    [Fact]
    public async Task UserClose_SynchronizesSnapshot()
    {
        var factory = new FakeMfdRuntimeInstanceFactory();
        var orchestrator = CreateOrchestrator(factory);
        await orchestrator.StartAsync();

        var instance = (FakeMfdRuntimeInstance)factory.CreatedInstances[0];
        instance.SimulateUserClose();

        var snap = Assert.Single(orchestrator.CurrentSession!.Instances);
        Assert.True(snap.IsClosed);
        Assert.False(snap.IsVisible);
        Assert.Equal(RuntimeInstanceLifecycleState.Stopped, snap.LifecycleState);
        Assert.Equal("Closed", snap.LastWindowTransition);
    }

    [Fact]
    public void ProductInfo_Is_010_2_2()
    {
        Assert.Equal("2.0.0", ProductInfo.Version);
    }

    private static LauncherSessionOrchestrator CreateOrchestrator(
        FakeMfdRuntimeInstanceFactory factory,
        ISessionSharedResourceFactory? shared = null)
    {
        var configuration = CreateLaunchableService();
        var displayProvider = new FakeDisplayProvider();
        var planner = new SessionPlanner(displayProvider, new DisplayTargetResolver());
        return new(
            configuration,
            displayProvider,
            new SessionStartValidator(),
            planner,
            shared ?? new FakeSessionSharedResourceFactory(),
            factory);
    }

    private static InMemoryLauncherConfigurationService CreateLaunchableService()
    {
        var service = new InMemoryLauncherConfigurationService(LauncherConfigurationFactory.CreateEmpty());
        var instanceId = service.AddInstance("MFD 1");
        var displayId = service.AddDisplayTarget(new DisplayTargetConfiguration(
            DisplayTargetId.CreateNew(),
            "D1",
            AssociationMode.Manual,
            "ext-d1",
            2,
            D1Geometry.PhysicalWidth,
            D1Geometry.PhysicalHeight,
            D1CalibrationConfiguration.Nominal));
        var hardwareId = service.AddHardwareTarget(new HardwareTargetConfiguration(
            HardwareTargetId.CreateNew(),
            "HW",
            "MFD",
            AssociationMode.Manual,
            "hw-1"));
        Assert.True(service.AssociateDisplay(instanceId, displayId));
        Assert.True(service.AssociateHardware(instanceId, hardwareId));
        return service;
    }

    private static DisplayInfo CreateDisplay(
        string id,
        int x,
        int y,
        int width,
        int height,
        int number,
        bool primary) =>
        new(
            Id: id,
            Name: $"Display {number}",
            DeviceName: $@"\\.\DISPLAY{number}",
            FriendlyName: $"Monitor {number}",
            WindowsDisplayNumber: number,
            BoundsX: x,
            BoundsY: y,
            BoundsWidth: width,
            BoundsHeight: height,
            WorkAreaX: x,
            WorkAreaY: y,
            WorkAreaWidth: width,
            WorkAreaHeight: height,
            DpiScaleX: 1.0,
            DpiScaleY: 1.0,
            IsPrimary: primary,
            IsAvailable: true,
            Orientation: width >= height ? "Landscape" : "Portrait",
            Classification: D1Classification.Probable,
            ClassificationReason: "test",
            IsMfdCandidate: true,
            Status: "Available");
}
