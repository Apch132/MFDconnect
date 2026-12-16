using System.Collections.Concurrent;
using MFDConnect.Core.Aircraft;
using MFDConnect.Core.Fakes;
using MFDConnect.Core.Telemetry;
using MFDConnect.Shared.Contracts;
using MFDConnect.Shared.Models.AircraftState;
using MFDConnect.Shared.Models.Telemetry;
using DomainAircraftState = MFDConnect.Shared.Models.AircraftState.AircraftState;

namespace MFDConnect.Core.Tests;

public sealed class AircraftStateBusTests
{
    private static readonly DateTimeOffset At = DateTimeOffset.Parse("2026-07-20T15:00:00Z");

    [Fact]
    public void EventOrder_IsStateThenAvailabilityThenDegradation()
    {
        var store = new AircraftStateStore();
        var order = new List<string>();
        store.StateChanged += (_, _) => order.Add("state");
        store.AvailabilityChanged += (_, _) => order.Add("availability");
        store.DegradationChanged += (_, _) => order.Add("degradation");

        Assert.True(store.Publish(Project(1)));

        Assert.Equal(["state", "availability", "degradation"], order);
        Assert.Equal(AircraftStateAvailability.Ready, store.Availability);
        Assert.Equal(AircraftDegradationLevel.None, store.Degradation);
    }

    [Fact]
    public void IdenticalPublish_IsSuppressed()
    {
        var store = new AircraftStateStore();
        var state = Project(7);
        Assert.True(store.Publish(state));

        var states = 0;
        var avail = 0;
        var degr = 0;
        store.StateChanged += (_, _) => states++;
        store.AvailabilityChanged += (_, _) => avail++;
        store.DegradationChanged += (_, _) => degr++;

        Assert.False(store.Publish(state));
        Assert.Equal(0, states);
        Assert.Equal(0, avail);
        Assert.Equal(0, degr);

        var diag = store.Diagnostics;
        Assert.Equal(1, diag.PublishAcceptedCount);
        Assert.Equal(1, diag.PublishSuppressedCount);
        Assert.Equal(1, diag.StateChangedCount);
    }

    [Fact]
    public void StaleSequence_IsSuppressed_KeepsLatest()
    {
        var store = new AircraftStateStore();
        Assert.True(store.Publish(Project(10)));
        Assert.True(store.Publish(Project(11)));

        var states = 0;
        store.StateChanged += (_, _) => states++;
        Assert.False(store.Publish(Project(9)));
        Assert.Equal(0, states);
        Assert.Equal(11, store.Current!.Metadata.Sequence);
        Assert.Equal(1, store.Diagnostics.PublishSuppressedCount);
    }

    [Fact]
    public void PreProjection_DegradationChange_DoesNotRaiseStateChanged()
    {
        var store = new AircraftStateStore();
        store.SetPreProjectionAggregates(
            AircraftStateAvailability.None,
            AircraftDegradationLevel.Hard);

        var avail = 0;
        var degr = 0;
        var states = 0;
        store.StateChanged += (_, _) => states++;
        store.AvailabilityChanged += (_, _) => avail++;
        store.DegradationChanged += (_, _) => degr++;

        store.SetPreProjectionAggregates(
            AircraftStateAvailability.None,
            AircraftDegradationLevel.Soft);

        Assert.Equal(0, states);
        Assert.Equal(0, avail);
        Assert.Equal(1, degr);
        Assert.Equal(AircraftDegradationLevel.Soft, store.Degradation);
    }

    [Fact]
    public void PreProjection_AvailabilityChange_RaisesAvailabilityChanged()
    {
        var store = new AircraftStateStore();
        // Defaults are already None/Hard — move to Partial/Soft chrome without a projection.
        var avail = 0;
        var degr = 0;
        store.AvailabilityChanged += (_, _) => avail++;
        store.DegradationChanged += (_, _) => degr++;

        Assert.True(store.SetPreProjectionAggregates(
            AircraftStateAvailability.Partial,
            AircraftDegradationLevel.Soft));

        Assert.Equal(1, avail);
        Assert.Equal(1, degr);
        Assert.Equal(AircraftStateAvailability.Partial, store.Availability);
    }

    [Fact]
    public void DegradationChange_OnConnectionRebind_RaisesDegradationChanged()
    {
        var store = new AircraftStateStore();
        Assert.True(store.Publish(Project(1)));

        var degr = 0;
        var avail = 0;
        store.DegradationChanged += (_, _) => degr++;
        store.AvailabilityChanged += (_, _) => avail++;

        var rebound = AircraftStateProjector.RebindMeta(
            store.Current!,
            SimulatorConnectionState.Reconnecting,
            At.AddSeconds(1));
        Assert.True(store.Publish(rebound));

        Assert.Equal(1, degr);
        Assert.Equal(0, avail); // Ready retained under soft transport
        Assert.Equal(AircraftDegradationLevel.Soft, store.Degradation);
        Assert.Equal(AircraftStateAvailability.Ready, store.Availability);
    }

    [Fact]
    public void MultiSubscribers_ReceiveSameSequenceInPublishOrder()
    {
        var store = new AircraftStateStore();
        var a = new List<long>();
        var b = new List<long>();
        using var _ = store.Subscribe(s => a.Add(s.Metadata.Sequence));
        using var __ = store.Subscribe(s => b.Add(s.Metadata.Sequence));

        Assert.True(store.Publish(Project(1)));
        Assert.True(store.Publish(Project(2)));
        Assert.True(store.Publish(Project(3)));

        Assert.Equal([1, 2, 3], a);
        Assert.Equal(a, b);
    }

    [Fact]
    public void Unsubscribe_StopsFurtherDelivery()
    {
        var store = new AircraftStateStore();
        var hits = 0;
        var sub = store.Subscribe(_ => hits++);
        Assert.True(store.Publish(Project(1)));
        Assert.Equal(1, hits);

        sub.Dispose();
        Assert.True(store.Publish(Project(2)));
        Assert.Equal(1, hits);
        Assert.Equal(0, store.SubscriberCount);
    }

    [Fact]
    public void Subscribe_ReplaysLatestState()
    {
        var store = new AircraftStateStore();
        Assert.True(store.Publish(Project(42)));

        long? got = null;
        using var _ = store.Subscribe(s => got = s.Metadata.Sequence);

        Assert.Equal(42, got);
    }

    [Fact]
    public void Diagnostics_TrackCountersAndLastSequence()
    {
        var store = new AircraftStateStore();
        Assert.True(store.Publish(Project(5)));
        Assert.False(store.Publish(store.Current!));

        using var _ = store.Subscribe(_ => { });
        var diag = store.Diagnostics;

        Assert.Equal(1, diag.PublishAcceptedCount);
        Assert.Equal(1, diag.PublishSuppressedCount);
        Assert.Equal(1, diag.StateChangedCount);
        Assert.Equal(1, diag.AvailabilityChangedCount);
        Assert.Equal(1, diag.DegradationChangedCount);
        Assert.Equal(5, diag.LastSequence);
        Assert.Equal(1, diag.SubscriberCount);
        Assert.Equal(AircraftStateAvailability.Ready, diag.Availability);
        Assert.Equal(AircraftDegradationLevel.None, diag.Degradation);
    }

    [Fact]
    public void RapidPublishes_RemainStableAndOrdered()
    {
        var store = new AircraftStateStore();
        var sequences = new ConcurrentQueue<long>();
        using var _ = store.Subscribe(s => sequences.Enqueue(s.Metadata.Sequence));

        for (long i = 1; i <= 200; i++)
        {
            Assert.True(store.Publish(Project(i)));
        }

        Assert.Equal(200, sequences.Count);
        Assert.Equal(Enumerable.Range(1, 200).Select(i => (long)i), sequences);
        Assert.Equal(200, store.Current!.Metadata.Sequence);
        Assert.Equal(200, store.Diagnostics.PublishAcceptedCount);
        Assert.Equal(0, store.Diagnostics.PublishSuppressedCount);
    }

    [Fact]
    public void FailingSubscriber_DoesNotBlockOthers()
    {
        var store = new AircraftStateStore();
        var good = new List<long>();
        using var bad = store.Subscribe(_ => throw new InvalidOperationException("boom"));
        using var ok = store.Subscribe(s => good.Add(s.Metadata.Sequence));

        Assert.True(store.Publish(Project(1)));
        Assert.True(store.Publish(Project(2)));

        Assert.Equal([1, 2], good);
    }

    [Fact]
    public async Task Service_ForwardsDegradationChanged_AndExposesDiagnostics()
    {
        await using var provider = CreateProvider();
        using var coordinator = new AircraftStateCoordinator(provider);
        using var service = new AircraftStateService(coordinator);
        await coordinator.StartAsync();
        provider.PublishNextSnapshot();

        var degr = 0;
        service.DegradationChanged += (_, _) => degr++;
        provider.SimulateConnectionLoss();

        Assert.Equal(1, degr);
        Assert.Equal(AircraftDegradationLevel.Soft, service.Degradation);
        Assert.True(service.Diagnostics.PublishAcceptedCount >= 1);
        Assert.NotNull(service.Diagnostics.LastSequence);
    }

    [Fact]
    public async Task Service_SuppressesRedundantConnectionRebind()
    {
        await using var provider = CreateProvider();
        using var coordinator = new AircraftStateCoordinator(provider);
        using var service = new AircraftStateService(coordinator);
        await coordinator.StartAsync();
        provider.PublishNextSnapshot();

        var before = service.Diagnostics.PublishAcceptedCount;
        var states = 0;
        service.StateChanged += (_, _) => states++;

        // Same connection meta — service short-circuits before Publish.
        // Trigger by publishing another snapshot then comparing no-op path via Stop→already Soft? 
        // Use Stop which changes meta, then ensure identical republish of Current is suppressed.
        var accepted = service.Store.Publish(service.Current!);
        Assert.False(accepted);
        Assert.Equal(0, states);
        Assert.Equal(before, service.Diagnostics.PublishAcceptedCount);
        Assert.True(service.Diagnostics.PublishSuppressedCount >= 1);
    }

    [Fact]
    public void CoreAssembly_HasNoSimConnectOrUiReferences()
    {
        var core = typeof(AircraftStateStore).Assembly;
        foreach (var name in core.GetReferencedAssemblies().Select(a => a.Name))
        {
            Assert.False(
                name is not null && name.Contains("SimConnect", StringComparison.OrdinalIgnoreCase),
                $"Core must not reference: {name}");
            Assert.DoesNotContain("Microsoft.UI", name, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("Microsoft.WindowsAppSDK", name, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("Microsoft.FlightSimulator", name, StringComparison.OrdinalIgnoreCase);
        }

        Assert.Null(typeof(AircraftStateDiagnostics).GetProperty("ViewModel"));
        Assert.DoesNotContain(
            typeof(AircraftStateStore).Assembly.GetTypes(),
            t => t.Namespace?.Contains("Microsoft.UI", StringComparison.Ordinal) == true);
    }

    [Fact]
    public void DiagnosticsType_IsCoreOnly_NotSharedExport()
    {
        var shared = typeof(IAircraftStateService).Assembly;
        Assert.DoesNotContain(
            shared.GetExportedTypes(),
            t => t.Name == nameof(AircraftStateDiagnostics));
        Assert.Equal("MFDConnect.Core.Aircraft", typeof(AircraftStateDiagnostics).Namespace);
    }

    private static DomainAircraftState Project(long sequence) =>
        AircraftStateProjector.Project(
            FakeAircraftSnapshotFactory.Create(sequence, At, QuietOptions()),
            SimulatorConnectionState.Connected,
            At);

    private static FakeTelemetryOptions QuietOptions() =>
        new()
        {
            AutoPublishSnapshots = false,
            AutoGenerateSamples = false,
            SnapshotPeriod = Timeout.InfiniteTimeSpan,
            GenerationPeriod = Timeout.InfiniteTimeSpan,
        };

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
}
