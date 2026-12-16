using System.Collections.Concurrent;
using MFDConnect.Core.Fakes;
using MFDConnect.Core.Telemetry;
using MFDConnect.Shared.Models.Telemetry;

namespace MFDConnect.Core.Tests;

public sealed class AircraftStateCoordinatorTests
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

    private static AircraftStateSnapshot Snap(long sequence) =>
        FakeAircraftSnapshotFactory.Create(
            sequence,
            DateTimeOffset.Parse("2026-07-20T00:00:00Z"),
            new FakeTelemetryOptions
            {
                AutoPublishSnapshots = false,
                AutoGenerateSamples = false,
                SnapshotPeriod = Timeout.InfiniteTimeSpan,
                GenerationPeriod = Timeout.InfiniteTimeSpan,
            });

    [Fact]
    public async Task MultiConsumers_ShareSingleSourceSequences()
    {
        await using var provider = CreateProvider();
        using var coordinator = new AircraftStateCoordinator(provider);
        await coordinator.StartAsync();

        var a = new List<long>();
        var b = new List<long>();
        using var subA = coordinator.AddSnapshotConsumer(s => a.Add(s.Metadata.Sequence));
        using var subB = coordinator.AddSnapshotConsumer(s => b.Add(s.Metadata.Sequence));

        provider.PublishNextSnapshot();
        provider.PublishNextSnapshot();

        Assert.Equal(a, b);
        Assert.Equal([2, 3], a);
        Assert.Equal(coordinator.Current?.Metadata.Sequence, a[^1]);
        Assert.Same(provider, coordinator.Source);
        Assert.Equal(2, coordinator.SnapshotConsumerCount);
    }

    [Fact]
    public async Task DisposeSubscription_StopsDelivery_NoLeakOfConsumers()
    {
        await using var provider = CreateProvider();
        using var coordinator = new AircraftStateCoordinator(provider);
        await coordinator.StartAsync();

        var hits = 0;
        var sub = coordinator.AddSnapshotConsumer(_ => hits++);
        provider.PublishNextSnapshot();
        Assert.Equal(1, hits);

        sub.Dispose();
        Assert.Equal(0, coordinator.SnapshotConsumerCount);

        provider.PublishNextSnapshot();
        Assert.Equal(1, hits);
    }

    [Fact]
    public async Task DisposeCoordinator_UnsubscribesFromProvider()
    {
        await using var provider = CreateProvider();
        var coordinator = new AircraftStateCoordinator(provider);
        await coordinator.StartAsync();

        var hits = 0;
        coordinator.SnapshotChanged += (_, _) => hits++;
        provider.PublishNextSnapshot();
        Assert.Equal(1, hits);

        coordinator.Dispose();
        provider.PublishNextSnapshot();
        Assert.Equal(1, hits);
    }

    [Fact]
    public async Task ConnectionState_FansOutToConsumers()
    {
        await using var provider = CreateProvider();
        using var coordinator = new AircraftStateCoordinator(provider);
        var states = new List<SimulatorConnectionState>();
        using var _ = coordinator.AddConnectionStateConsumer(states.Add);

        await coordinator.StartAsync();
        provider.SimulateConnectionLoss();

        Assert.Contains(SimulatorConnectionState.Connected, states);
        Assert.Contains(SimulatorConnectionState.Reconnecting, states);
        Assert.Equal(SimulatorConnectionState.Reconnecting, coordinator.ConnectionState);
    }

    [Fact]
    public async Task RepeatedSubscribeDispose_DoesNotRetainConsumers()
    {
        await using var provider = CreateProvider();
        using var coordinator = new AircraftStateCoordinator(provider);
        await coordinator.StartAsync();

        for (var i = 0; i < 100; i++)
        {
            var local = 0;
            using (coordinator.AddSnapshotConsumer(_ => local++))
            {
                provider.PublishNextSnapshot();
                Assert.Equal(1, local);
            }
        }

        Assert.Equal(0, coordinator.SnapshotConsumerCount);
        var after = 0;
        provider.SnapshotUpdated += (_, _) => after++;
        provider.PublishNextSnapshot();
        Assert.Equal(1, after);
    }

    [Fact]
    public void LatestWinsSlot_DropsIntermediateWhileBusy()
    {
        using var started = new ManualResetEventSlim(false);
        using var gate = new ManualResetEventSlim(false);
        var got = new ConcurrentQueue<long>();
        var slot = new LatestWinsSnapshotSlot(s =>
        {
            started.Set();
            gate.Wait(TimeSpan.FromSeconds(2));
            got.Enqueue(s.Metadata.Sequence);
        });

        var worker = new Thread(() => slot.Offer(Snap(1)))
        {
            IsBackground = true,
        };
        worker.Start();
        Assert.True(started.Wait(TimeSpan.FromSeconds(2)));

        slot.Offer(Snap(2));
        slot.Offer(Snap(3));
        Assert.True(slot.DroppedCount >= 1);

        gate.Set();
        Assert.True(worker.Join(TimeSpan.FromSeconds(2)));
        Assert.True(SpinWait.SpinUntil(() => got.Contains(1) && got.Contains(3), TimeSpan.FromSeconds(2)));
        Assert.DoesNotContain(2L, got);
    }
}
