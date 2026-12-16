using MFDConnect.Shared.Models.Telemetry;
using MFDConnect.Shared.Models.Telemetry.Raw;
using MFDConnect.SimConnect;
using MFDConnect.SimConnect.DependencyInjection;

namespace MFDConnect.SimConnect.Tests;

public sealed class SimConnectTelemetryProviderTests
{
    [Fact]
    public async Task Start_OpenSucceeded_ConnectsAndPublishesSnapshot()
    {
        var session = new ScriptedSimConnectSession();
        session.Samples.Enqueue(ScriptedSimConnectSession.CreateDefaultSample());
        await using var provider = new SimConnectTelemetryProvider(
            new SimConnectTelemetryOptions
            {
                SnapshotPeriod = TimeSpan.FromMilliseconds(50),
                SamplePeriod = TimeSpan.FromMilliseconds(50),
                AutoWaitForSimulator = false,
                AutoReconnectOnLoss = false,
            },
            session);

        var snapshots = new List<AircraftStateSnapshot>();
        provider.SnapshotUpdated += (_, s) => snapshots.Add(s);

        await provider.StartAsync();

        Assert.Equal(SimulatorConnectionState.Connected, provider.ConnectionState);
        await WaitUntilAsync(() => snapshots.Count > 0 || provider.LatestSnapshot is not null, TimeSpan.FromSeconds(2));
        Assert.NotNull(provider.LatestSnapshot);
        Assert.Contains(provider.Health.TransitionJournal!, e => e.Contains("→Connected", StringComparison.Ordinal));
        Assert.True(string.IsNullOrEmpty(provider.FaultReason) || provider.ConnectionState != SimulatorConnectionState.Faulted);

        await provider.StopAsync();
        Assert.Equal(SimulatorConnectionState.Stopped, provider.ConnectionState);
    }

    [Fact]
    public async Task Start_OpenFailed_WaitsForSimulator_WithNonEmptyLastError()
    {
        var session = new ScriptedSimConnectSession { FailNextConnect = true };
        await using var provider = new SimConnectTelemetryProvider(
            new SimConnectTelemetryOptions
            {
                AutoWaitForSimulator = false,
                AutoReconnectOnLoss = false,
            },
            session);

        await provider.StartAsync();

        Assert.Equal(SimulatorConnectionState.WaitingForSimulator, provider.ConnectionState);
        Assert.False(string.IsNullOrWhiteSpace(provider.Health.LastError));
        Assert.Contains("ConnectAsync", provider.Health.LastError!, StringComparison.Ordinal);
        Assert.NotEmpty(provider.Health.TransitionJournal!);
        await provider.StopAsync();
        Assert.Equal(SimulatorConnectionState.Stopped, provider.ConnectionState);
        // Sticky error survives Stop for diagnostics.
        Assert.False(string.IsNullOrWhiteSpace(provider.Health.LastError));
    }

    [Fact]
    public async Task Start_ConnectTimeout_Cancelled_StopsCleanly()
    {
        var session = new ScriptedSimConnectSession
        {
            ConnectDelay = TimeSpan.FromSeconds(30),
        };
        await using var provider = new SimConnectTelemetryProvider(
            new SimConnectTelemetryOptions
            {
                AutoWaitForSimulator = false,
                AutoReconnectOnLoss = false,
            },
            session);

        using var cts = new CancellationTokenSource(TimeSpan.FromMilliseconds(50));
        await provider.StartAsync(cts.Token);

        await WaitUntilAsync(
            () => provider.ConnectionState is SimulatorConnectionState.Stopping
                or SimulatorConnectionState.Stopped,
            TimeSpan.FromSeconds(2));

        await provider.StopAsync();
        Assert.Equal(SimulatorConnectionState.Stopped, provider.ConnectionState);
    }

    [Fact]
    public async Task Start_ConstructorException_FaultsWithNonEmptyFaultReason()
    {
        var factory = new ThrowingSimConnectSessionFactory(
            new InvalidOperationException(string.Empty) // empty message must still format
            {
                HResult = unchecked((int)0x80004005),
            });

        await using var provider = new SimConnectTelemetryProvider(
            new SimConnectTelemetryOptions { AutoWaitForSimulator = false },
            factory);

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() => provider.StartAsync());
        Assert.Equal(SimulatorConnectionState.Faulted, provider.ConnectionState);
        Assert.False(string.IsNullOrWhiteSpace(provider.FaultReason));
        Assert.False(string.IsNullOrWhiteSpace(provider.Health.FaultReason));
        Assert.DoesNotContain("fault=", provider.FaultReason + "=", StringComparison.Ordinal); // sanity
        Assert.Contains("SessionFactory.Create", provider.FaultReason!, StringComparison.Ordinal);
        Assert.Contains(ex.Message, provider.FaultReason!, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Start_SubscriptionException_DoesNotFaultProvider()
    {
        var session = new ScriptedSimConnectSession();
        await using var provider = new SimConnectTelemetryProvider(
            new SimConnectTelemetryOptions { AutoWaitForSimulator = false },
            session);

        provider.ConnectionStateChanged += (_, _) =>
            throw new InvalidOperationException(string.Empty); // empty COM-like message

        await provider.StartAsync();

        Assert.Equal(SimulatorConnectionState.Connected, provider.ConnectionState);
        Assert.Null(provider.FaultReason);
        await provider.StopAsync();
    }

    [Fact]
    public async Task Start_RequestDataException_StaysConnected_RecordsError()
    {
        var session = new ScriptedSimConnectSession
        {
            ReadException = new InvalidOperationException("RequestData failed (scripted)"),
        };
        await using var provider = new SimConnectTelemetryProvider(
            new SimConnectTelemetryOptions
            {
                AutoWaitForSimulator = false,
                AutoReconnectOnLoss = false,
                SamplePeriod = TimeSpan.FromMilliseconds(50),
            },
            session);

        await provider.StartAsync();
        Assert.Equal(SimulatorConnectionState.Connected, provider.ConnectionState);

        await WaitUntilAsync(
            () => !string.IsNullOrWhiteSpace(provider.Health.LastError)
                  && provider.Health.LastError!.Contains("RequestData", StringComparison.Ordinal),
            TimeSpan.FromSeconds(2));

        Assert.Equal(SimulatorConnectionState.Connected, provider.ConnectionState);
        await provider.StopAsync();
    }

    [Fact]
    public async Task FaultReason_NeverEmpty_WhenFaulted()
    {
        var factory = new ThrowingSimConnectSessionFactory(new Exception(string.Empty));
        await using var provider = new SimConnectTelemetryProvider(
            new SimConnectTelemetryOptions { AutoWaitForSimulator = false },
            factory);

        await Assert.ThrowsAnyAsync<Exception>(() => provider.StartAsync());
        Assert.Equal(SimulatorConnectionState.Faulted, provider.ConnectionState);
        Assert.False(string.IsNullOrWhiteSpace(provider.FaultReason));
        Assert.False(string.IsNullOrWhiteSpace(provider.Health.FaultReason));
        Assert.Equal(TelemetryGlobalStatus.Faulted, provider.Health.GlobalStatus);
    }

    [Fact]
    public async Task TransitionJournal_RecordsStartupPath()
    {
        var session = new ScriptedSimConnectSession { FailNextConnect = true };
        await using var provider = new SimConnectTelemetryProvider(
            new SimConnectTelemetryOptions { AutoWaitForSimulator = false },
            session);

        await provider.StartAsync();
        var journal = provider.Health.TransitionJournal!;
        Assert.NotEmpty(journal);
        Assert.Contains(journal, e => e.Contains("Starting", StringComparison.Ordinal));
        Assert.Contains(journal, e => e.Contains("WaitingForSimulator", StringComparison.Ordinal));
        await provider.StopAsync();
    }

    [Fact]
    public async Task Disconnect_WhileConnected_EntersReconnecting()
    {
        var session = new ScriptedSimConnectSession();
        await using var provider = new SimConnectTelemetryProvider(
            new SimConnectTelemetryOptions
            {
                AutoReconnectOnLoss = false,
                AutoWaitForSimulator = false,
            },
            session);

        await provider.StartAsync();
        Assert.Equal(SimulatorConnectionState.Connected, provider.ConnectionState);

        session.SimulateDisconnect();
        await WaitUntilAsync(
            () => provider.ConnectionState is SimulatorConnectionState.Reconnecting,
            TimeSpan.FromSeconds(1));

        Assert.Equal(SimulatorConnectionState.Reconnecting, provider.ConnectionState);
        Assert.False(string.IsNullOrWhiteSpace(provider.Health.LastError));
        await provider.StopAsync();
    }

    [Fact]
    public async Task StartStop_AreIdempotent()
    {
        var session = new ScriptedSimConnectSession();
        await using var provider = new SimConnectTelemetryProvider(
            new SimConnectTelemetryOptions { AutoWaitForSimulator = false },
            session);

        await provider.StartAsync();
        await provider.StartAsync();
        Assert.Equal(SimulatorConnectionState.Connected, provider.ConnectionState);

        await provider.StopAsync();
        await provider.StopAsync();
        Assert.Equal(SimulatorConnectionState.Stopped, provider.ConnectionState);
    }

    [Fact]
    public void PreferFakeTelemetrySource_ReadsEnvironment()
    {
        var previous = Environment.GetEnvironmentVariable(
            SimConnectServiceCollectionExtensions.TelemetrySourceEnvironmentVariable);
        try
        {
            Environment.SetEnvironmentVariable(
                SimConnectServiceCollectionExtensions.TelemetrySourceEnvironmentVariable,
                "Fake");
            Assert.True(SimConnectServiceCollectionExtensions.PreferFakeTelemetrySource());

            Environment.SetEnvironmentVariable(
                SimConnectServiceCollectionExtensions.TelemetrySourceEnvironmentVariable,
                null);
            Assert.False(SimConnectServiceCollectionExtensions.PreferFakeTelemetrySource());
        }
        finally
        {
            Environment.SetEnvironmentVariable(
                SimConnectServiceCollectionExtensions.TelemetrySourceEnvironmentVariable,
                previous);
        }
    }

    [Fact]
    public void RawFrameBuilder_MapsSampleWithoutInventingMissingFields()
    {
        var sample = ScriptedSimConnectSession.CreateDefaultSample() with
        {
            AmbientTemperatureCelsius = double.NaN,
            Title = null,
        };

        var frame = SimConnectRawFrameBuilder.ToFrame(1, sample, "MFDConnect");
        Assert.Equal(RawTelemetryValuePresence.Absent, frame.AmbientTemperatureCelsius.Presence);
        Assert.Equal(RawTelemetryValuePresence.Absent, frame.AircraftTitle.Presence);
        Assert.Equal(RawTelemetryValuePresence.Received, frame.LatitudeDegrees.Presence);
    }

    [Fact]
    public void RetrySchedule_CapsAtMax()
    {
        var delay = SimConnectRetrySchedule.ComputeBackoff(10, TimeSpan.FromMilliseconds(25), 2, TimeSpan.FromMilliseconds(500));
        Assert.Equal(TimeSpan.FromMilliseconds(500), delay);
    }

    [Fact]
    public async Task Commands_AreUnsupported()
    {
        var session = new ScriptedSimConnectSession();
        await using var provider = new SimConnectTelemetryProvider(
            new SimConnectTelemetryOptions { AutoWaitForSimulator = false },
            session);

        var result = await provider.ExecuteAsync(new SimulatorCommandRequest("test", null));
        Assert.Equal(SimulatorCommandOutcome.Unsupported, result.Outcome);
    }

    [Fact]
    public void FaultFormatter_NeverReturnsEmpty_ForEmptyMessage()
    {
        var formatted = TelemetryFaultFormatter.FormatException(new Exception(string.Empty), "Unit");
        Assert.False(string.IsNullOrWhiteSpace(formatted));
        Assert.Contains("step=Unit", formatted, StringComparison.Ordinal);
        Assert.Contains("(no exception message)", formatted, StringComparison.Ordinal);
    }

    private static async Task WaitUntilAsync(Func<bool> condition, TimeSpan timeout)
    {
        var start = DateTime.UtcNow;
        while (DateTime.UtcNow - start < timeout)
        {
            if (condition())
            {
                return;
            }

            await Task.Delay(20);
        }

        Assert.True(condition(), "Condition not met before timeout.");
    }
}
