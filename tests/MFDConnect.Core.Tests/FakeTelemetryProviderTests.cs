using MFDConnect.Core.Fakes;
using MFDConnect.Core.Telemetry;
using MFDConnect.Shared.Models.Telemetry;

namespace MFDConnect.Core.Tests;

public sealed class FakeTelemetryProviderTests
{
    private static FakeTelemetryOptions ManualOptions(bool simulatorAvailable = true) =>
        new()
        {
            SimulatorAvailableOnStart = simulatorAvailable,
            AutoPublishSnapshots = false,
            AutoGenerateSamples = false,
            AutoReconnectOnLoss = false,
            AutoWaitForSimulator = false,
            SnapshotPeriod = Timeout.InfiniteTimeSpan,
            GenerationPeriod = Timeout.InfiniteTimeSpan,
            StartingDelay = TimeSpan.Zero,
            ConnectingDelay = TimeSpan.Zero,
            ReconnectDelay = TimeSpan.Zero,
        };

    [Fact]
    public async Task StartStop_AreIdempotent()
    {
        await using var provider = new FakeTelemetryProvider(ManualOptions());

        await provider.StartAsync();
        Assert.Equal(SimulatorConnectionState.Connected, provider.ConnectionState);

        await provider.StartAsync();
        Assert.Equal(SimulatorConnectionState.Connected, provider.ConnectionState);

        await provider.StopAsync();
        Assert.Equal(SimulatorConnectionState.Stopped, provider.ConnectionState);

        await provider.StopAsync();
        Assert.Equal(SimulatorConnectionState.Stopped, provider.ConnectionState);
        Assert.Null(provider.LatestSnapshot);
    }

    [Fact]
    public async Task Start_WithoutSimulator_WaitsThenConnectsOnSignal()
    {
        await using var provider = new FakeTelemetryProvider(ManualOptions(simulatorAvailable: false));
        var states = new List<SimulatorConnectionState>();
        provider.ConnectionStateChanged += (_, _) => states.Add(provider.ConnectionState);

        await provider.StartAsync();
        Assert.Equal(SimulatorConnectionState.WaitingForSimulator, provider.ConnectionState);
        Assert.Equal(SimulatorPresence.Waiting, provider.Health.MsfsPresence);

        await provider.SignalSimulatorAvailableAsync();
        Assert.Equal(SimulatorConnectionState.Connected, provider.ConnectionState);
        Assert.Contains(SimulatorConnectionState.Connecting, states);
        Assert.Contains(SimulatorConnectionState.Connected, states);
        Assert.NotNull(provider.LatestSnapshot);
    }

    [Fact]
    public async Task PublishSnapshots_AreMonotonicAndReproducible()
    {
        await using var provider = new FakeTelemetryProvider(ManualOptions());
        await provider.StartAsync();

        var at = DateTimeOffset.Parse("2026-07-20T00:00:00Z");
        // Sequence 1 is published on connect; subsequent publishes continue monotonically.
        Assert.Equal(1, provider.LatestSnapshot!.Metadata.Sequence);
        var a = provider.PublishNextSnapshot(at);
        var b = provider.PublishNextSnapshot(at.AddSeconds(1));

        Assert.NotNull(a);
        Assert.NotNull(b);
        Assert.Equal(2, a!.Metadata.Sequence);
        Assert.Equal(3, b!.Metadata.Sequence);
        Assert.True(b.Metadata.Sequence > a.Metadata.Sequence);

        await using var provider2 = new FakeTelemetryProvider(ManualOptions());
        await provider2.StartAsync();
        var a2 = provider2.PublishNextSnapshot(at);
        Assert.Equal(a.Position.LatitudeDegrees.Value, a2!.Position.LatitudeDegrees.Value);
        Assert.Equal(a.Session.AircraftTitle.Value, a2.Session.AircraftTitle.Value);
    }

    [Fact]
    public async Task MultiConsumer_ReceivesSameSnapshotSequence()
    {
        await using var provider = new FakeTelemetryProvider(ManualOptions());
        await provider.StartAsync();

        var c1 = new List<long>();
        var c2 = new List<long>();
        provider.SnapshotUpdated += (_, s) => c1.Add(s.Metadata.Sequence);
        provider.SnapshotUpdated += (_, s) => c2.Add(s.Metadata.Sequence);

        provider.PublishNextSnapshot();
        provider.PublishNextSnapshot();

        Assert.Equal(c1, c2);
        Assert.Equal([2, 3], c1); // sequence 1 published on connect
    }

    [Fact]
    public async Task Diagnostics_HealthReflectsConnectionAndEvents()
    {
        await using var provider = new FakeTelemetryProvider(ManualOptions());
        Assert.Equal(TelemetryGlobalStatus.Stopped, provider.Health.GlobalStatus);

        await provider.StartAsync();
        Assert.Equal(TelemetryGlobalStatus.Ok, provider.Health.GlobalStatus);
        Assert.Equal(SimulatorConnectionState.Connected, provider.Health.ConnectionState);
        Assert.True(provider.Health.CapabilityCount > 0);

        var evt = provider.RaiseTelemetryEvent(TelemetryEventKind.AircraftLoaded, "Fake C172");
        Assert.Equal(TelemetryEventKind.AircraftLoaded, evt.Kind);
        Assert.True(evt.Sequence >= 1);
    }

    [Fact]
    public async Task SimulateLossAndReconnect()
    {
        await using var provider = new FakeTelemetryProvider(ManualOptions());
        await provider.StartAsync();

        provider.SimulateConnectionLoss();
        Assert.Equal(SimulatorConnectionState.Reconnecting, provider.ConnectionState);
        Assert.Equal(1, provider.Health.ReconnectCount);

        await provider.SimulateReconnectAsync(simulatorPresent: true);
        Assert.Equal(SimulatorConnectionState.Connected, provider.ConnectionState);
        Assert.NotNull(provider.LatestSnapshot);
    }

    [Fact]
    public async Task CancelDuringStart_SettlesStopped()
    {
        await using var provider = new FakeTelemetryProvider(new FakeTelemetryOptions
        {
            SimulatorAvailableOnStart = true,
            AutoPublishSnapshots = false,
            AutoGenerateSamples = false,
            AutoReconnectOnLoss = false,
            StartingDelay = TimeSpan.FromSeconds(30),
            ConnectingDelay = TimeSpan.Zero,
        });

        using var cts = new CancellationTokenSource();
        var start = provider.StartAsync(cts.Token);
        await Task.Delay(20);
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
    public async Task Faulted_RequiresStopBeforeStart()
    {
        await using var provider = new FakeTelemetryProvider(ManualOptions());
        await provider.StartAsync();
        provider.SimulateFault("boom");

        Assert.Equal(SimulatorConnectionState.Faulted, provider.ConnectionState);
        await Assert.ThrowsAsync<InvalidOperationException>(() => provider.StartAsync());

        await provider.StopAsync();
        Assert.Equal(SimulatorConnectionState.Stopped, provider.ConnectionState);

        await provider.StartAsync();
        Assert.Equal(SimulatorConnectionState.Connected, provider.ConnectionState);
    }

    [Fact]
    public async Task CommandPort_Unsupported_IsNotSuccess()
    {
        await using var provider = new FakeTelemetryProvider(ManualOptions());
        var result = await provider.ExecuteAsync(new SimulatorCommandRequest("demo.cmd"));

        Assert.False(result.Succeeded);
        Assert.Equal(SimulatorCommandOutcome.Unsupported, result.Outcome);
    }

    [Fact]
    public async Task Degraded_AndRecover()
    {
        await using var provider = new FakeTelemetryProvider(ManualOptions());
        await provider.StartAsync();

        provider.SimulateDegraded("partial-data");
        Assert.Equal(SimulatorConnectionState.Degraded, provider.ConnectionState);
        Assert.Equal(TelemetryGlobalStatus.Degraded, provider.Health.GlobalStatus);
        Assert.Contains("partial-data", provider.Health.DegradedReasons);

        provider.SimulateRecoverFromDegraded();
        Assert.Equal(SimulatorConnectionState.Connected, provider.ConnectionState);
    }
}
