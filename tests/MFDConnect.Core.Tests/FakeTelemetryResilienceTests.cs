using MFDConnect.Core.Fakes;
using MFDConnect.Core.Telemetry;
using MFDConnect.Shared.Models.Telemetry;

namespace MFDConnect.Core.Tests;

public sealed class ConnectionRetryScheduleTests
{
    [Fact]
    public void ComputeBackoff_IsExponentialAndBounded()
    {
        var initial = TimeSpan.FromMilliseconds(25);
        var max = TimeSpan.FromMilliseconds(500);

        Assert.Equal(TimeSpan.FromMilliseconds(25), ConnectionRetrySchedule.ComputeBackoff(0, initial, 2.0, max));
        Assert.Equal(TimeSpan.FromMilliseconds(50), ConnectionRetrySchedule.ComputeBackoff(1, initial, 2.0, max));
        Assert.Equal(TimeSpan.FromMilliseconds(100), ConnectionRetrySchedule.ComputeBackoff(2, initial, 2.0, max));
        Assert.Equal(TimeSpan.FromMilliseconds(200), ConnectionRetrySchedule.ComputeBackoff(3, initial, 2.0, max));
        Assert.Equal(TimeSpan.FromMilliseconds(400), ConnectionRetrySchedule.ComputeBackoff(4, initial, 2.0, max));
        Assert.Equal(max, ConnectionRetrySchedule.ComputeBackoff(5, initial, 2.0, max));
        Assert.Equal(max, ConnectionRetrySchedule.ComputeBackoff(20, initial, 2.0, max));
    }

    [Fact]
    public void ComputeBackoff_ZeroInitial_StaysZero()
    {
        Assert.Equal(
            TimeSpan.Zero,
            ConnectionRetrySchedule.ComputeBackoff(3, TimeSpan.Zero, 2.0, TimeSpan.FromSeconds(1)));
    }
}

public sealed class FakeTelemetryResilienceTests
{
    private static FakeTelemetryOptions AutoOptions(
        int maxAttempts = 5,
        TimeSpan? initialBackoff = null,
        TimeSpan? maxBackoff = null,
        bool availableOnStart = true) =>
        new()
        {
            SimulatorAvailableOnStart = availableOnStart,
            AutoPublishSnapshots = false,
            AutoGenerateSamples = false,
            AutoReconnectOnLoss = true,
            AutoWaitForSimulator = true,
            SnapshotPeriod = Timeout.InfiniteTimeSpan,
            GenerationPeriod = Timeout.InfiniteTimeSpan,
            StartingDelay = TimeSpan.Zero,
            ConnectingDelay = TimeSpan.Zero,
            ReconnectDelay = TimeSpan.Zero,
            InitialBackoff = initialBackoff ?? TimeSpan.FromMilliseconds(5),
            MaxBackoff = maxBackoff ?? TimeSpan.FromMilliseconds(20),
            BackoffMultiplier = 2.0,
            MaxReconnectAttempts = maxAttempts,
            ResilienceIdlePeriod = TimeSpan.FromMilliseconds(5),
        };

    private static async Task WaitForStateAsync(
        FakeTelemetryProvider provider,
        SimulatorConnectionState expected,
        TimeSpan timeout)
    {
        var deadline = DateTime.UtcNow + timeout;
        while (DateTime.UtcNow < deadline)
        {
            if (provider.ConnectionState == expected)
            {
                return;
            }

            await Task.Delay(5);
        }

        Assert.Equal(expected, provider.ConnectionState);
    }

    [Fact]
    public async Task AutoReconnect_AfterLoss_ResumesConnected()
    {
        await using var provider = new FakeTelemetryProvider(AutoOptions());
        await provider.StartAsync();
        Assert.Equal(SimulatorConnectionState.Connected, provider.ConnectionState);
        var before = provider.LatestSnapshot!.Metadata.Sequence;

        provider.SimulateConnectionLoss();
        Assert.Equal(SimulatorConnectionState.Reconnecting, provider.ConnectionState);

        await WaitForStateAsync(provider, SimulatorConnectionState.Connected, TimeSpan.FromSeconds(3));
        Assert.True(provider.LatestSnapshot!.Metadata.Sequence > before);
        Assert.Equal(1, provider.Health.ReconnectCount);
        Assert.NotNull(provider.Health.LastTransitionLabel);
        Assert.Contains("Reconnecting→Connected", provider.Health.LastTransitionLabel);
    }

    [Fact]
    public async Task MultipleSuccessiveLosses_ReconnectEachTime()
    {
        await using var provider = new FakeTelemetryProvider(AutoOptions());
        await provider.StartAsync();

        for (var i = 1; i <= 3; i++)
        {
            provider.SimulateConnectionLoss();
            await WaitForStateAsync(provider, SimulatorConnectionState.Connected, TimeSpan.FromSeconds(3));
            Assert.Equal(i, provider.Health.ReconnectCount);
        }

        Assert.Equal(SimulatorConnectionState.Connected, provider.ConnectionState);
        Assert.NotNull(provider.LatestSnapshot);
    }

    [Fact]
    public async Task BoundedBackoff_CapsAtMaxAndSurfacesInHealth()
    {
        await using var provider = new FakeTelemetryProvider(AutoOptions(
            maxAttempts: 8,
            initialBackoff: TimeSpan.FromMilliseconds(10),
            maxBackoff: TimeSpan.FromMilliseconds(40)));
        await provider.StartAsync();
        await provider.SetEndpointAvailableAsync(false);
        provider.SimulateConnectionLoss();

        var sawBackoff = false;
        var deadline = DateTime.UtcNow + TimeSpan.FromSeconds(2);
        while (DateTime.UtcNow < deadline && provider.ConnectionState is SimulatorConnectionState.Reconnecting)
        {
            // Require both backoff fields together — health can be mid-rebuild between fields.
            if (provider.Health.CurrentBackoff is { } b && provider.Health.NextRetryUtc is not null)
            {
                sawBackoff = true;
                Assert.True(b <= TimeSpan.FromMilliseconds(40));
                Assert.True(provider.Health.RetryAttempt >= 1);
            }

            await Task.Delay(5);
        }

        Assert.True(sawBackoff);
        await WaitForStateAsync(provider, SimulatorConnectionState.Faulted, TimeSpan.FromSeconds(3));
        Assert.Contains("exhausted", provider.Health.LastError, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Stop_DuringStarting_SettlesStopped()
    {
        await using var provider = new FakeTelemetryProvider(new FakeTelemetryOptions
        {
            SimulatorAvailableOnStart = true,
            AutoPublishSnapshots = false,
            AutoGenerateSamples = false,
            AutoReconnectOnLoss = false,
            StartingDelay = TimeSpan.FromSeconds(30),
            ConnectingDelay = TimeSpan.Zero,
            SnapshotPeriod = Timeout.InfiniteTimeSpan,
            GenerationPeriod = Timeout.InfiniteTimeSpan,
        });

        var start = provider.StartAsync();
        await Task.Delay(20);
        Assert.Equal(SimulatorConnectionState.Starting, provider.ConnectionState);

        await provider.StopAsync();
        Assert.Equal(SimulatorConnectionState.Stopped, provider.ConnectionState);

        try
        {
            await start;
        }
        catch (OperationCanceledException)
        {
        }
    }

    [Fact]
    public async Task Stop_DuringReconnecting_SettlesStopped()
    {
        await using var provider = new FakeTelemetryProvider(new FakeTelemetryOptions
        {
            SimulatorAvailableOnStart = true,
            AutoPublishSnapshots = false,
            AutoGenerateSamples = false,
            AutoReconnectOnLoss = true,
            AutoWaitForSimulator = false,
            InitialBackoff = TimeSpan.FromSeconds(30),
            MaxBackoff = TimeSpan.FromSeconds(30),
            MaxReconnectAttempts = 10,
            SnapshotPeriod = Timeout.InfiniteTimeSpan,
            GenerationPeriod = Timeout.InfiniteTimeSpan,
            ResilienceIdlePeriod = TimeSpan.FromMilliseconds(5),
        });

        await provider.StartAsync();
        await provider.SetEndpointAvailableAsync(false);
        provider.SimulateConnectionLoss();
        await WaitForStateAsync(provider, SimulatorConnectionState.Reconnecting, TimeSpan.FromSeconds(1));

        await provider.StopAsync();
        Assert.Equal(SimulatorConnectionState.Stopped, provider.ConnectionState);
        Assert.Null(provider.LatestSnapshot);
    }

    [Fact]
    public async Task Stop_DuringPublication_DisarmsSnapshots()
    {
        await using var provider = new FakeTelemetryProvider(AutoOptions());
        await provider.StartAsync();
        var hits = 0;
        provider.SnapshotUpdated += (_, _) => Interlocked.Increment(ref hits);

        provider.PublishNextSnapshot();
        Assert.True(Volatile.Read(ref hits) >= 1);

        await provider.StopAsync();
        var afterStop = Volatile.Read(ref hits);
        Assert.Null(provider.PublishNextSnapshot());
        Assert.Equal(afterStop, Volatile.Read(ref hits));
        Assert.Equal(SimulatorConnectionState.Stopped, provider.ConnectionState);
    }

    [Fact]
    public async Task CancellationDuringStart_SettlesStoppedWithoutExplicitStop()
    {
        await using var provider = new FakeTelemetryProvider(new FakeTelemetryOptions
        {
            SimulatorAvailableOnStart = true,
            AutoPublishSnapshots = false,
            AutoGenerateSamples = false,
            AutoReconnectOnLoss = false,
            StartingDelay = TimeSpan.FromSeconds(30),
            ConnectingDelay = TimeSpan.Zero,
            SnapshotPeriod = Timeout.InfiniteTimeSpan,
            GenerationPeriod = Timeout.InfiniteTimeSpan,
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

        await WaitForStateAsync(provider, SimulatorConnectionState.Stopped, TimeSpan.FromSeconds(2));
        Assert.Null(provider.LatestSnapshot);
    }

    [Fact]
    public async Task AutoReconnect_ResumesMonotonicSequence()
    {
        await using var provider = new FakeTelemetryProvider(AutoOptions());
        await provider.StartAsync();
        var s1 = provider.PublishNextSnapshot()!.Metadata.Sequence;
        var s2 = provider.PublishNextSnapshot()!.Metadata.Sequence;
        Assert.True(s2 > s1);

        provider.SimulateConnectionLoss();
        await WaitForStateAsync(provider, SimulatorConnectionState.Connected, TimeSpan.FromSeconds(3));
        var s3 = provider.LatestSnapshot!.Metadata.Sequence;
        Assert.True(s3 > s2);

        var s4 = provider.PublishNextSnapshot()!.Metadata.Sequence;
        Assert.True(s4 > s3);
    }

    [Fact]
    public async Task Diagnostics_ExposeDegradedDurationRetriesBackoffAndTransition()
    {
        await using var provider = new FakeTelemetryProvider(AutoOptions(
            maxAttempts: 3,
            initialBackoff: TimeSpan.FromMilliseconds(15),
            maxBackoff: TimeSpan.FromMilliseconds(60)));
        await provider.StartAsync();
        await provider.SetEndpointAvailableAsync(false);
        provider.SimulateConnectionLoss();

        var deadline = DateTime.UtcNow + TimeSpan.FromSeconds(2);
        TelemetryHealthSnapshot? sample = null;
        while (DateTime.UtcNow < deadline)
        {
            var health = provider.Health;
            if (health.ConnectionState is SimulatorConnectionState.Reconnecting
                && health.RetryAttempt > 0
                && health.CurrentBackoff is not null
                && health.DegradedSinceUtc is not null
                && health.LastTransitionLabel is not null)
            {
                sample = health;
                break;
            }

            await Task.Delay(5);
        }

        Assert.NotNull(sample);
        Assert.True(sample!.RetryAttempt >= 1);
        Assert.NotNull(sample.CurrentBackoff);
        Assert.NotNull(sample.NextRetryUtc);
        Assert.NotNull(sample.DegradedSinceUtc);
        Assert.NotNull(sample.DegradedDuration);
        Assert.Contains("→Reconnecting", sample.LastTransitionLabel, StringComparison.Ordinal);
        Assert.Equal(1, sample.ReconnectCount);
    }

    [Fact]
    public async Task DegradedMode_PublishesAndTracksDuration()
    {
        await using var provider = new FakeTelemetryProvider(AutoOptions());
        await provider.StartAsync();
        provider.SimulateDegraded("partial-data");

        Assert.Equal(SimulatorConnectionState.Degraded, provider.ConnectionState);
        Assert.NotNull(provider.Health.DegradedSinceUtc);
        Assert.Contains("partial-data", provider.Health.DegradedReasons);
        Assert.NotNull(provider.PublishNextSnapshot());

        await Task.Delay(20);
        Assert.True(provider.Health.DegradedDuration >= TimeSpan.Zero);

        provider.SimulateRecoverFromDegraded();
        Assert.Equal(SimulatorConnectionState.Connected, provider.ConnectionState);
        Assert.Null(provider.Health.DegradedSinceUtc);
    }

    [Fact]
    public async Task Dispose_AfterReconnectCycle_IsClean()
    {
        var provider = new FakeTelemetryProvider(AutoOptions());
        await provider.StartAsync();
        provider.SimulateConnectionLoss();
        await WaitForStateAsync(provider, SimulatorConnectionState.Connected, TimeSpan.FromSeconds(3));

        await provider.DisposeAsync();
        Assert.Equal(SimulatorConnectionState.Stopped, provider.ConnectionState);
        Assert.Throws<ObjectDisposedException>(() => provider.SimulateConnectionLoss());
    }

    [Fact]
    public async Task WaitingForSimulator_AutoConnectsWhenEndpointAppears()
    {
        await using var provider = new FakeTelemetryProvider(AutoOptions(availableOnStart: false));
        await provider.StartAsync();
        Assert.Equal(SimulatorConnectionState.WaitingForSimulator, provider.ConnectionState);
        Assert.Equal(TelemetryGlobalStatus.Degraded, provider.Health.GlobalStatus);

        await Task.Delay(30);
        Assert.True(provider.Health.RetryAttempt >= 1 || provider.Health.CurrentBackoff is not null
                    || provider.ConnectionState is SimulatorConnectionState.WaitingForSimulator);

        await provider.SetEndpointAvailableAsync(true);
        await WaitForStateAsync(provider, SimulatorConnectionState.Connected, TimeSpan.FromSeconds(3));
        Assert.NotNull(provider.LatestSnapshot);
    }

    [Fact]
    public void Options_RejectInvalidRetryPolicy()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            new FakeTelemetryOptions { MaxReconnectAttempts = 0 }.Validate());
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            new FakeTelemetryOptions { BackoffMultiplier = 0.5 }.Validate());
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            new FakeTelemetryOptions
            {
                InitialBackoff = TimeSpan.FromMilliseconds(100),
                MaxBackoff = TimeSpan.FromMilliseconds(50),
            }.Validate());
    }
}
