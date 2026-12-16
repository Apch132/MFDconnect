using System.Collections.Concurrent;
using MFDConnect.Core.Aircraft;
using MFDConnect.Core.Fakes;
using MFDConnect.Core.Telemetry;
using MFDConnect.Shared.Contracts;
using MFDConnect.Shared.Models.AircraftState;
using MFDConnect.Shared.Models.Telemetry;
using DomainAircraftState = MFDConnect.Shared.Models.AircraftState.AircraftState;

namespace MFDConnect.Core.Tests;

[CollectionDefinition("Telemetry timing", DisableParallelization = true)]
public sealed class TelemetryTimingCollection { }

[Collection("Telemetry timing")]
public sealed class TelemetryDistributionTests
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
    public async Task ThreeSubscribers_SlowAndFaultingDoNotHoldBackHealthyDomain()
    {
        await using var provider = CreateProvider();
        using var coordinator = new AircraftStateCoordinator(provider, isolate: true);
        using var service = new AircraftStateService(coordinator, isolateConsumers: true);
        await coordinator.StartAsync();
        var delivered = new ConcurrentQueue<long>();
        long bootstrap = provider.LatestSnapshot?.Metadata.Sequence ?? 0;
        using var healthy = service.Subscribe(s =>
        {
            if (s.Metadata.Sequence > bootstrap) delivered.Enqueue(s.Metadata.Sequence);
        });
        async Task Publish(int n)
        {
            for (int i = 0; i < n; i++)
            {
                provider.PublishNextSnapshot();
                await Task.Delay(50);
            }
            var last = provider.LatestSnapshot!.Metadata.Sequence;
            for (int i = 0; i < 100 && !delivered.Contains(last); i++) await Task.Delay(10);
            Assert.Contains(last, delivered);
        }
        await Publish(20);
        int baseline = delivered.Count;
        Assert.InRange(baseline, 19, 20);
        int slow = 0, attempts = 0;
        using var delayed = service.Subscribe(_ => { Interlocked.Increment(ref slow); Thread.Sleep(180); });
        using var faulty = service.Subscribe(_ =>
        {
            if (Interlocked.Increment(ref attempts) == 1) throw new InvalidOperationException("test");
        });
        await Publish(20);
        Assert.InRange(delivered.Count - baseline, (int)Math.Ceiling(baseline * 0.95), 20);
        Assert.InRange(slow, 1, 15);
        Assert.True(attempts > 1);
        Assert.Equal(1, service.Store.FanoutFaultCount);
        Assert.True(service.Store.FanoutDroppedCount > 0);
        Assert.Equal(1, coordinator.SnapshotConsumerCount);
        Assert.Equal(3, service.Store.SubscriberCount);
        Assert.True(delivered.SequenceEqual(delivered.Order()));
    }
}
