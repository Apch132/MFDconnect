using System.Collections.Concurrent;
using MFDConnect.Core.Aircraft;
using MFDConnect.Core.Fakes;
using MFDConnect.Core.Telemetry;
using MFDConnect.Shared.Contracts;
using MFDConnect.Shared.Models.AircraftState;
using MFDConnect.Shared.Models.Telemetry;
using DomainAircraftState = MFDConnect.Shared.Models.AircraftState.AircraftState;

namespace MFDConnect.Core.Tests;

public sealed class AircraftStateServiceTests
{
    private static FakeTelemetryProvider CreateProvider() =>
        new(new FakeTelemetryOptions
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
        });

    [Fact]
    public void BeforeProjection_AvailabilityIsNone()
    {
        using var provider = CreateProvider();
        using var coordinator = new AircraftStateCoordinator(provider);
        using var service = new AircraftStateService(coordinator);

        Assert.Null(service.Current);
        Assert.Equal(AircraftStateAvailability.None, service.Availability);
        Assert.Equal(AircraftDegradationLevel.Hard, service.Degradation);
        Assert.Equal(SimulatorConnectionState.Stopped, service.ConnectionState);
    }

    [Fact]
    public async Task Snapshot_ProjectsAndPublishesImmutableState()
    {
        await using var provider = CreateProvider();
        using var coordinator = new AircraftStateCoordinator(provider);
        using var service = new AircraftStateService(coordinator);
        await coordinator.StartAsync();

        DomainAircraftState? pushed = null;
        service.StateChanged += (_, state) => pushed = state;

        provider.PublishNextSnapshot();

        Assert.NotNull(service.Current);
        Assert.NotNull(pushed);
        Assert.Equal(service.Current, pushed);
        Assert.Equal(AircraftStateAvailability.Ready, service.Availability);
        Assert.Equal(AircraftDegradationLevel.None, service.Degradation);
        Assert.Equal(provider.LatestSnapshot!.Metadata.Sequence, service.Current!.Metadata.Sequence);
    }

    [Fact]
    public async Task LatestWins_StoreKeepsNewestSequence()
    {
        await using var provider = CreateProvider();
        using var coordinator = new AircraftStateCoordinator(provider);
        using var service = new AircraftStateService(coordinator);
        await coordinator.StartAsync();

        provider.PublishNextSnapshot();
        var first = service.Current!.Metadata.Sequence;
        provider.PublishNextSnapshot();
        var second = service.Current!.Metadata.Sequence;

        Assert.True(second > first);
        Assert.Equal(provider.LatestSnapshot!.Metadata.Sequence, second);
    }

    [Fact]
    public async Task MultiConsumers_ReceiveSameSequence()
    {
        await using var provider = CreateProvider();
        using var coordinator = new AircraftStateCoordinator(provider);
        using var service = new AircraftStateService(coordinator);
        await coordinator.StartAsync();

        var a = new List<long>();
        var b = new List<long>();
        using var subA = service.Subscribe(s => a.Add(s.Metadata.Sequence));
        using var subB = service.Subscribe(s => b.Add(s.Metadata.Sequence));
        // StartAsync publishes one snapshot; Subscribe replays latest — clear for delta asserts.
        a.Clear();
        b.Clear();

        provider.PublishNextSnapshot();
        provider.PublishNextSnapshot();

        Assert.Equal(a, b);
        Assert.Equal(2, a.Count);
        Assert.Equal(service.Current!.Metadata.Sequence, a[^1]);
    }

    [Fact]
    public async Task Subscribe_DeliversLatestImmediately()
    {
        await using var provider = CreateProvider();
        using var coordinator = new AircraftStateCoordinator(provider);
        using var service = new AircraftStateService(coordinator);
        await coordinator.StartAsync();
        provider.PublishNextSnapshot();
        var expected = service.Current!.Metadata.Sequence;

        long? got = null;
        using var _ = service.Subscribe(s => got = s.Metadata.Sequence);

        Assert.Equal(expected, got);
    }

    [Fact]
    public async Task DisposeSubscription_StopsDelivery()
    {
        await using var provider = CreateProvider();
        using var coordinator = new AircraftStateCoordinator(provider);
        using var service = new AircraftStateService(coordinator);
        await coordinator.StartAsync();

        var hits = 0;
        var sub = service.Subscribe(_ => hits++);
        hits = 0; // ignore immediate replay of Start snapshot
        provider.PublishNextSnapshot();
        Assert.Equal(1, hits);

        sub.Dispose();
        provider.PublishNextSnapshot();
        Assert.Equal(1, hits);
        Assert.Equal(0, service.Store.SubscriberCount);
    }

    [Fact]
    public async Task PushNotifications_RaiseStateAndAvailabilityEvents()
    {
        await using var provider = CreateProvider();
        using var coordinator = new AircraftStateCoordinator(provider);
        using var service = new AircraftStateService(coordinator);

        var states = 0;
        var avail = 0;
        service.StateChanged += (_, _) => states++;
        service.AvailabilityChanged += (_, _) => avail++;

        await coordinator.StartAsync();

        Assert.True(states >= 1);
        Assert.True(avail >= 1);
        Assert.Equal(AircraftStateAvailability.Ready, service.Availability);
        Assert.Equal(AircraftDegradationLevel.None, service.Degradation);
    }

    [Fact]
    public async Task ConnectionLoss_RebindsMetaToSoftWithoutInventingFields()
    {
        await using var provider = CreateProvider();
        using var coordinator = new AircraftStateCoordinator(provider);
        using var service = new AircraftStateService(coordinator);
        await coordinator.StartAsync();
        provider.PublishNextSnapshot();

        var beforeAttitude = service.Current!.Attitude;
        var beforeSequence = service.Current.Metadata.Sequence;

        provider.SimulateConnectionLoss();

        Assert.Equal(SimulatorConnectionState.Reconnecting, service.ConnectionState);
        Assert.Equal(AircraftDegradationLevel.Soft, service.Degradation);
        Assert.Equal(beforeAttitude, service.Current!.Attitude);
        Assert.Equal(beforeSequence, service.Current.Metadata.Sequence);
        Assert.Equal(SimulatorConnectionState.Reconnecting, service.Current.Meta.ConnectionState);
    }

    [Fact]
    public async Task Stop_MarksUnavailableHard_RetainsLastFields()
    {
        await using var provider = CreateProvider();
        using var coordinator = new AircraftStateCoordinator(provider);
        using var service = new AircraftStateService(coordinator);
        await coordinator.StartAsync();
        provider.PublishNextSnapshot();
        var attitude = service.Current!.Attitude;

        await coordinator.StopAsync();

        Assert.Equal(SimulatorConnectionState.Stopped, service.ConnectionState);
        Assert.Equal(AircraftStateAvailability.Unavailable, service.Availability);
        Assert.Equal(AircraftDegradationLevel.Hard, service.Degradation);
        Assert.Equal(attitude, service.Current!.Attitude);
    }

    [Fact]
    public void LatestWinsSlot_DropsIntermediateWhileBusy()
    {
        using var started = new ManualResetEventSlim(false);
        using var gate = new ManualResetEventSlim(false);
        var got = new ConcurrentQueue<long>();
        var at = DateTimeOffset.Parse("2026-07-20T00:00:00Z");
        var slot = new LatestWinsAircraftStateSlot(s =>
        {
            started.Set();
            gate.Wait(TimeSpan.FromSeconds(2));
            got.Enqueue(s.Metadata.Sequence);
        });

        DomainAircraftState Snap(long seq) =>
            AircraftStateProjector.Project(
                FakeAircraftSnapshotFactory.Create(seq, at, QuietOptions()),
                SimulatorConnectionState.Connected,
                at);

        var worker = new Thread(() => slot.Offer(Snap(1)))
        {
            IsBackground = true,
        };
        worker.Start();
        Assert.True(started.Wait(TimeSpan.FromSeconds(2)));

        slot.Offer(Snap(2));
        slot.Offer(Snap(3));
        gate.Set();
        worker.Join(TimeSpan.FromSeconds(2));

        Assert.True(slot.DroppedCount >= 1);
        Assert.Contains(3L, got);
        Assert.DoesNotContain(2L, got);
    }

    [Fact]
    public void ImplementsIAircraftStateService_WithoutStartStop()
    {
        using var provider = CreateProvider();
        using var coordinator = new AircraftStateCoordinator(provider);
        using var service = new AircraftStateService(coordinator);
        IAircraftStateService facade = service;

        Assert.Null(service.GetType().GetMethod("StartAsync"));
        Assert.Null(service.GetType().GetMethod("StopAsync"));
        Assert.Null(typeof(IAircraftStateService).GetMethod("StartAsync"));
        Assert.Null(typeof(IAircraftStateService).GetMethod("StopAsync"));
        Assert.NotNull(typeof(IAircraftStateService).GetMethod(nameof(IAircraftStateService.Subscribe)));
        Assert.Same(service, facade);
    }

    [Fact]
    public void CoreAssembly_HasNoSimConnectOrUiReferences()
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
        }
    }

    [Fact]
    public async Task PublishedState_IsImmutable_WithDoesNotAffectStore()
    {
        await using var provider = CreateProvider();
        using var coordinator = new AircraftStateCoordinator(provider);
        using var service = new AircraftStateService(coordinator);
        await coordinator.StartAsync();
        provider.PublishNextSnapshot();

        var current = service.Current!;
        var mutated = current with { Metadata = current.Metadata with { Sequence = 999 } };

        Assert.NotEqual(current, mutated);
        Assert.Equal(current.Metadata.Sequence, service.Current!.Metadata.Sequence);
        Assert.NotEqual(999, service.Current.Metadata.Sequence);
    }

    private static FakeTelemetryOptions QuietOptions() =>
        new()
        {
            AutoPublishSnapshots = false,
            AutoGenerateSamples = false,
            SnapshotPeriod = Timeout.InfiniteTimeSpan,
            GenerationPeriod = Timeout.InfiniteTimeSpan,
        };
}
