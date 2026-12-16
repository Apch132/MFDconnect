using System.Collections.Concurrent;
using MFDConnect.Core.Fakes;
using MFDConnect.Core.Telemetry;
using MFDConnect.Shared.Models.Telemetry;

namespace MFDConnect.Core.Tests;

public sealed class ControllableTimeProvider : TimeProvider
{
    private DateTimeOffset _utc;

    public ControllableTimeProvider(DateTimeOffset startUtc) => _utc = startUtc;

    public override DateTimeOffset GetUtcNow() => _utc;

    public void Advance(TimeSpan delta) => _utc += delta;

    public void Set(DateTimeOffset utc) => _utc = utc;
}

public sealed class FakeTelemetryPipelineTests
{
    private static readonly DateTimeOffset T0 = DateTimeOffset.Parse("2026-07-20T00:00:00Z");

    private static FakeTelemetryOptions Manual(ControllableTimeProvider? clock = null) =>
        new()
        {
            SimulatorAvailableOnStart = true,
            AutoPublishSnapshots = false,
            AutoGenerateSamples = false,
            AutoReconnectOnLoss = false,
            AutoWaitForSimulator = false,
            SnapshotPeriod = Timeout.InfiniteTimeSpan,
            GenerationPeriod = Timeout.InfiniteTimeSpan,
            StartingDelay = TimeSpan.Zero,
            ConnectingDelay = TimeSpan.Zero,
            ReconnectDelay = TimeSpan.Zero,
            FreshnessWindow = TimeSpan.FromMilliseconds(250),
            TimeProvider = clock ?? TimeProvider.System,
        };

    [Fact]
    public void Options_RejectOutOfBandAutoPublishPeriod()
    {
        var options = new FakeTelemetryOptions
        {
            AutoPublishSnapshots = true,
            SnapshotPeriod = TimeSpan.FromMilliseconds(200),
        };

        Assert.Throws<ArgumentOutOfRangeException>(options.Validate);
    }

    [Fact]
    public async Task DeterministicScenario_GroundThenAirborne_AndEngineProgression()
    {
        var clock = new ControllableTimeProvider(T0);
        await using var provider = new FakeTelemetryProvider(Manual(clock));
        await provider.StartAsync();

        AircraftStateSnapshot? last = null;
        for (var i = 0; i < 12; i++)
        {
            clock.Advance(TimeSpan.FromMilliseconds(50));
            last = provider.PublishNextSnapshot(clock.GetUtcNow());
        }

        Assert.NotNull(last);
        Assert.Equal(AircraftSurfaceState.Airborne, last!.FlightPhase.SurfaceState.Value);
        Assert.True(last.Engines.GenericPowerNormalized[0].Value >= 0.65);
        Assert.Equal(13, last.Metadata.Sequence); // connect + 12
    }

    [Fact]
    public async Task GenerationAndPublication_AreSeparable()
    {
        var clock = new ControllableTimeProvider(T0);
        await using var provider = new FakeTelemetryProvider(Manual(clock));
        await provider.StartAsync();

        var genBefore = provider.GenerationSequence;
        provider.GenerateNextSample(clock.GetUtcNow());
        provider.GenerateNextSample(clock.GetUtcNow());
        Assert.Equal(genBefore + 2, provider.GenerationSequence);

        var publishedBefore = provider.PublishedSnapshotCount;
        var snap = provider.PublishCurrentWorkingSnapshot(clock.GetUtcNow());
        Assert.NotNull(snap);
        Assert.Equal(publishedBefore + 1, provider.PublishedSnapshotCount);
        Assert.Equal(provider.GenerationSequence, genBefore + 2);
        Assert.Equal(snap!.Metadata.Sequence, provider.LatestSnapshot!.Metadata.Sequence);
    }

    [Fact]
    public async Task SnapshotSequences_AreMonotonicAndOrdered()
    {
        await using var provider = new FakeTelemetryProvider(Manual());
        await provider.StartAsync();

        var sequences = new List<long>();
        provider.SnapshotUpdated += (_, s) => sequences.Add(s.Metadata.Sequence);

        provider.PublishNextSnapshot(T0);
        provider.PublishNextSnapshot(T0.AddMilliseconds(50));
        provider.PublishNextSnapshot(T0.AddMilliseconds(100));

        Assert.Equal([2, 3, 4], sequences);
        Assert.True(sequences.Zip(sequences.Skip(1), (a, b) => b > a).All(x => x));
    }

    [Fact]
    public async Task Timestamps_AreCoherentAcrossReceiveAndPublish()
    {
        var clock = new ControllableTimeProvider(T0);
        await using var provider = new FakeTelemetryProvider(Manual(clock));
        await provider.StartAsync();

        clock.Advance(TimeSpan.FromSeconds(1));
        var receivedAt = clock.GetUtcNow();
        provider.GenerateNextSample(receivedAt);
        clock.Advance(TimeSpan.FromMilliseconds(40));
        var publishedAt = clock.GetUtcNow();
        var snap = provider.PublishCurrentWorkingSnapshot(publishedAt);

        Assert.NotNull(snap);
        Assert.Equal(publishedAt, snap!.Metadata.CapturedAtUtc);
        Assert.Equal(receivedAt, snap.Metadata.SourceTimestampUtc);
        Assert.Equal(receivedAt, snap.Position.LatitudeDegrees.ReceivedAtUtc);
    }

    [Fact]
    public async Task Quality_NeverReceived_Current_Stale_Unavailable_Unsupported()
    {
        var clock = new ControllableTimeProvider(T0);
        await using var provider = new FakeTelemetryProvider(Manual(clock));
        await provider.StartAsync();

        provider.SimulateNeverReceivedIndicatedAltitude();
        var never = provider.PublishNextSnapshot(clock.GetUtcNow());
        Assert.Equal(TelemetryValueQuality.NeverReceived, never!.Altitude.IndicatedAltitudeFeet.Quality);
        Assert.False(never.Altitude.IndicatedAltitudeFeet.HasValue);

        provider.SimulateTemporaryAbsentIndicatedAltitude(false);
        // clear never flag by resetting both
        provider.SimulateTemporaryAbsentIndicatedAltitude(false);
        // Need to clear never - SimulateTemporaryAbsent sets unavailable and clears never only when...
        // SimulateTemporaryAbsentIndicatedAltitude(false) sets Unavailable=false but doesn't clear NeverReceived.
        // Use a fresh approach: call SimulateTemporaryAbsent which clears never when absent=true path...
        // Looking at code: SimulateTemporaryAbsent sets NeverReceived=false always. Good if we call it.
        provider.SimulateTemporaryAbsentIndicatedAltitude(false);
        var current = provider.PublishNextSnapshot(clock.GetUtcNow());
        Assert.Equal(TelemetryValueQuality.Current, current!.Position.LatitudeDegrees.Quality);
        Assert.True(current.Position.LatitudeDegrees.HasValue);

        provider.SimulateTemporaryAbsentIndicatedAltitude(true);
        var unavailable = provider.PublishNextSnapshot(clock.GetUtcNow());
        Assert.Equal(TelemetryValueQuality.Unavailable, unavailable!.Altitude.IndicatedAltitudeFeet.Quality);
        Assert.False(unavailable.Altitude.IndicatedAltitudeFeet.HasValue);

        // Radio altitude remains Unavailable by design.
        Assert.Equal(TelemetryValueQuality.Unavailable, unavailable.Altitude.RadioAltitudeFeet.Quality);

        provider.SimulateStalePosition();
        var stale = provider.PublishNextSnapshot(clock.GetUtcNow());
        Assert.Equal(TelemetryValueQuality.Stale, stale!.Position.LatitudeDegrees.Quality);
        Assert.True(stale.Position.LatitudeDegrees.HasValue);

        provider.ClearStalePositionOverride();
        provider.SimulateUnsupportedNavigation();
        var unsupported = provider.PublishNextSnapshot(clock.GetUtcNow());
        Assert.Equal(TelemetryValueQuality.Unsupported, unsupported!.Navigation.NextWaypointIdent.Quality);
        Assert.False(unsupported.Navigation.NextWaypointIdent.HasValue);
    }

    [Fact]
    public async Task FreshnessWindow_MarksAgedValuesStaleWithoutForceOverride()
    {
        var clock = new ControllableTimeProvider(T0);
        await using var provider = new FakeTelemetryProvider(Manual(clock));
        await provider.StartAsync();

        provider.GenerateNextSample(clock.GetUtcNow());
        clock.Advance(TimeSpan.FromMilliseconds(300)); // > 250 ms freshness
        var snap = provider.PublishCurrentWorkingSnapshot(clock.GetUtcNow());

        Assert.Equal(TelemetryValueQuality.Stale, snap!.Speeds.IndicatedAirspeedKnots.Quality);
        Assert.True(snap.Speeds.IndicatedAirspeedKnots.HasValue);
    }

    [Fact]
    public async Task Events_AreSeparate_NotDuplicated_AndStopBlocksFurtherSnapshots()
    {
        await using var provider = new FakeTelemetryProvider(Manual());
        var events = new List<TelemetryEvent>();
        provider.TelemetryEventRaised += (_, e) => events.Add(e);

        await provider.StartAsync();
        var connectEvents = events.Count;
        Assert.True(connectEvents >= 1);

        var a = provider.RaiseTelemetryEvent(TelemetryEventKind.AircraftLoaded, "Fake C172");
        var b = provider.RaiseTelemetryEvent(TelemetryEventKind.SimulatorPaused, "pause");
        Assert.NotEqual(a.Sequence, b.Sequence);
        Assert.Equal(connectEvents + 2, events.Count);
        Assert.Equal(events.Select(e => e.Sequence).Distinct().Count(), events.Count);

        await provider.StopAsync();
        Assert.Null(provider.PublishNextSnapshot());
        Assert.Throws<InvalidOperationException>(() =>
            provider.RaiseTelemetryEvent(TelemetryEventKind.CrashDetected));
    }

    [Fact]
    public async Task MultiConsumers_ReceiveSameSequences_UnsubscribeStopsDelivery()
    {
        await using var provider = new FakeTelemetryProvider(Manual());
        using var coordinator = new AircraftStateCoordinator(provider);
        await coordinator.StartAsync();

        var a = new List<long>();
        var b = new List<long>();
        using var subA = coordinator.AddSnapshotConsumer(s => a.Add(s.Metadata.Sequence));
        var subB = coordinator.AddSnapshotConsumer(s => b.Add(s.Metadata.Sequence));

        provider.PublishNextSnapshot(T0);
        provider.PublishNextSnapshot(T0.AddMilliseconds(50));
        Assert.Equal(a, b);
        Assert.Equal([2, 3], a);

        subB.Dispose();
        provider.PublishNextSnapshot(T0.AddMilliseconds(100));
        Assert.Equal(3, a.Count);
        Assert.Equal(2, b.Count);
    }

    [Fact]
    public async Task SlowSnapshotConsumer_DoesNotBlockSibling_WhenUsingIsolatedSlotThread()
    {
        // Coordinator fan-out is synchronous; isolation is provided by LatestWinsSnapshotSlot
        // when the consumer pumps Offers from its own thread (UI dispatcher pattern).
        using var started = new ManualResetEventSlim(false);
        using var gate = new ManualResetEventSlim(false);
        var slowGot = new ConcurrentQueue<long>();
        var fastGot = new ConcurrentQueue<long>();

        var slow = new LatestWinsSnapshotSlot(s =>
        {
            started.Set();
            gate.Wait(TimeSpan.FromSeconds(2));
            slowGot.Enqueue(s.Metadata.Sequence);
        });
        var fast = new LatestWinsSnapshotSlot(s => fastGot.Enqueue(s.Metadata.Sequence));

        var worker = new Thread(() =>
        {
            slow.Offer(FakeAircraftSnapshotFactory.Create(2, T0, Manual()));
        })
        {
            IsBackground = true,
        };
        worker.Start();
        Assert.True(started.Wait(TimeSpan.FromSeconds(2)));

        fast.Offer(FakeAircraftSnapshotFactory.Create(2, T0, Manual()));
        slow.Offer(FakeAircraftSnapshotFactory.Create(3, T0.AddMilliseconds(50), Manual()));
        slow.Offer(FakeAircraftSnapshotFactory.Create(4, T0.AddMilliseconds(100), Manual()));
        fast.Offer(FakeAircraftSnapshotFactory.Create(3, T0.AddMilliseconds(50), Manual()));
        fast.Offer(FakeAircraftSnapshotFactory.Create(4, T0.AddMilliseconds(100), Manual()));

        Assert.Equal([2, 3, 4], fastGot.ToArray());
        Assert.True(slow.DroppedCount >= 1);

        gate.Set();
        Assert.True(worker.Join(TimeSpan.FromSeconds(2)));
        Assert.True(SpinWait.SpinUntil(() => slowGot.Contains(2) && slowGot.Contains(4), TimeSpan.FromSeconds(2)));
        Assert.DoesNotContain(3L, slowGot);
    }

    [Fact]
    public void BoundedEventMailbox_DropsOldestWhenSaturated()
    {
        using var started = new ManualResetEventSlim(false);
        using var gate = new ManualResetEventSlim(false);
        var received = new ConcurrentQueue<long>();
        var slot = new BoundedEventSlot(
            e =>
            {
                started.Set();
                gate.Wait(TimeSpan.FromSeconds(2));
                received.Enqueue(e.Sequence);
            },
            capacity: 2);

        var worker = new Thread(() =>
        {
            slot.Offer(new TelemetryEvent(1, T0, TelemetryEventKind.SimulatorPaused, "1"));
        })
        {
            IsBackground = true,
        };
        worker.Start();
        Assert.True(started.Wait(TimeSpan.FromSeconds(2)));

        slot.Offer(new TelemetryEvent(2, T0, TelemetryEventKind.SimulatorPaused, "2"));
        slot.Offer(new TelemetryEvent(3, T0, TelemetryEventKind.SimulatorPaused, "3"));
        slot.Offer(new TelemetryEvent(4, T0, TelemetryEventKind.SimulatorPaused, "4"));

        Assert.True(slot.DroppedCount >= 1);
        gate.Set();
        Assert.True(worker.Join(TimeSpan.FromSeconds(2)));
    }

    [Fact]
    public async Task Reconnect_ResumesMonotonicSequence()
    {
        await using var provider = new FakeTelemetryProvider(Manual());
        await provider.StartAsync();
        var before = provider.LatestSnapshot!.Metadata.Sequence;

        provider.SimulateConnectionLoss();
        await provider.SimulateReconnectAsync(simulatorPresent: true);

        Assert.Equal(SimulatorConnectionState.Connected, provider.ConnectionState);
        Assert.True(provider.LatestSnapshot!.Metadata.Sequence > before);
        Assert.Equal(1, provider.Health.ReconnectCount);
    }

    [Fact]
    public async Task DegradedMode_SurfacesInHealth()
    {
        await using var provider = new FakeTelemetryProvider(Manual());
        await provider.StartAsync();
        provider.SimulateDegraded("partial-data");
        Assert.Equal(SimulatorConnectionState.Degraded, provider.ConnectionState);
        Assert.Equal(TelemetryGlobalStatus.Degraded, provider.Health.GlobalStatus);
        Assert.Contains("partial-data", provider.Health.DegradedReasons);
        Assert.NotNull(provider.PublishNextSnapshot(T0));
    }

    [Fact]
    public async Task Diagnostics_ExposeFrequencyAndLastReception()
    {
        var clock = new ControllableTimeProvider(T0);
        await using var provider = new FakeTelemetryProvider(Manual(clock));
        await provider.StartAsync();

        clock.Advance(TimeSpan.FromMilliseconds(50));
        provider.PublishNextSnapshot(clock.GetUtcNow());
        clock.Advance(TimeSpan.FromMilliseconds(50));
        provider.PublishNextSnapshot(clock.GetUtcNow());

        Assert.NotNull(provider.Health.LastDataReceivedUtc);
        Assert.NotNull(provider.Health.EffectivePublishHz);
        Assert.True(provider.PublishedSnapshotCount >= 3);
        Assert.True(provider.PublishedEventCount >= 1);
        Assert.NotNull(provider.Health.LatestSnapshotAge);
    }

    [Fact]
    public async Task CancellationDuringStart_ThenDispose_IsClean()
    {
        var clock = new ControllableTimeProvider(T0);
        await using var provider = new FakeTelemetryProvider(new FakeTelemetryOptions
        {
            SimulatorAvailableOnStart = true,
            AutoPublishSnapshots = false,
            AutoGenerateSamples = false,
            AutoReconnectOnLoss = false,
            StartingDelay = TimeSpan.FromSeconds(30),
            ConnectingDelay = TimeSpan.Zero,
            TimeProvider = clock,
        });

        using var cts = new CancellationTokenSource();
        var start = provider.StartAsync(cts.Token);
        await cts.CancelAsync();
        try
        {
            await start;
        }
        catch (OperationCanceledException)
        {
        }

        await provider.StopAsync();
        Assert.Equal(SimulatorConnectionState.Stopped, provider.ConnectionState);
    }

    [Fact]
    public async Task Dispose_UnsubscribesCoordinator_NoConsumerLeak()
    {
        await using var provider = new FakeTelemetryProvider(Manual());
        var coordinator = new AircraftStateCoordinator(provider);
        await coordinator.StartAsync();

        var hits = 0;
        coordinator.AddSnapshotConsumer(_ => hits++);
        Assert.Equal(1, coordinator.SnapshotConsumerCount);
        coordinator.Dispose();
        Assert.Equal(0, coordinator.SnapshotConsumerCount);

        provider.PublishNextSnapshot(T0);
        Assert.Equal(0, hits);
    }

    [Fact]
    public void Factory_NeverReceivedKernel_HasNoInventedZerosAsLive()
    {
        var snap = FakeAircraftSnapshotFactory.CreateNeverReceivedKernel(1, T0);
        Assert.Equal(TelemetryValueQuality.NeverReceived, snap.Position.LatitudeDegrees.Quality);
        Assert.False(snap.Position.LatitudeDegrees.HasValue);
    }

    [Fact]
    public void PublishRateTracker_ComputesEffectiveHz()
    {
        var clock = new ControllableTimeProvider(T0);
        var tracker = new PublishRateTracker(clock, TimeSpan.FromSeconds(1));
        tracker.Mark(clock.GetUtcNow());
        clock.Advance(TimeSpan.FromMilliseconds(50));
        tracker.Mark(clock.GetUtcNow());
        clock.Advance(TimeSpan.FromMilliseconds(50));
        tracker.Mark(clock.GetUtcNow());

        var hz = tracker.EffectiveHz(clock.GetUtcNow());
        Assert.NotNull(hz);
        Assert.InRange(hz!.Value, 15, 25);
    }
}
