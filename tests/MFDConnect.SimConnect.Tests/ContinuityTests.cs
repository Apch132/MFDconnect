using MFDConnect.Core.Telemetry;
using MFDConnect.Core.Aircraft;
using MFDConnect.Shared.Models.Telemetry;
using MFDConnect.SimConnect;

namespace MFDConnect.SimConnect.Tests;

public sealed class ContinuityTests
{
    [Fact]
    public void EventConsumerCanFailAndReceiveNextMessage()
    {
        int calls = 0;
        var slot = new BoundedEventSlot(_ => { if (++calls == 1) throw new InvalidOperationException(); });
        slot.Offer(new(1, DateTimeOffset.UtcNow, TelemetryEventKind.SimulatorStarted));
        slot.Offer(new(2, DateTimeOffset.UtcNow, TelemetryEventKind.SimulatorStarted));
        Assert.Equal(1, slot.FaultCount);
        Assert.Equal(1, slot.DeliveredCount);
    }

    [Fact]
    public async Task PublicationDoesNotRenewSilentSource()
    {
        var first = ScriptedSimConnectSession.CreateDefaultSample() with { CapturedAtUtc = DateTimeOffset.UtcNow };
        int reads = 0;
        var session = new ScriptedSimConnectSession(read: _ =>
            Task.FromResult<SimConnectAircraftSample?>(Interlocked.Increment(ref reads) == 1 ? first : null));
        await using var provider = new SimConnectTelemetryProvider(new SimConnectTelemetryOptions(), session);
        provider.SnapshotUpdated += (_, _) => throw new InvalidOperationException("test observer");
        var received = new TaskCompletionSource<AircraftStateSnapshot>(TaskCreationOptions.RunContinuationsAsynchronously);
        provider.SnapshotUpdated += (_, snapshot) =>
        {
            if (snapshot.Metadata.Sequence >= 3 && provider.Health.LatestSnapshotAge?.TotalMilliseconds > 250)
                received.TrySetResult(snapshot);
        };
        await provider.StartAsync();
        var last = await received.Task.WaitAsync(TimeSpan.FromSeconds(5));
        Assert.Equal(first.CapturedAtUtc, provider.Health.LastDataReceivedUtc);
        Assert.Equal(TelemetryGlobalStatus.Degraded, provider.Health.GlobalStatus);
        var slot = new LatestWinsSnapshotSlot(s => { if (s == last) throw new InvalidOperationException(); });
        slot.Offer(last);
        slot.Offer(last with { Metadata = last.Metadata with { Sequence = last.Metadata.Sequence + 1 } });
        Assert.Equal(1, slot.DeliveredCount);
        Assert.Equal(1, slot.FaultCount);
        Assert.False(slot.IsBusy);
    }
}
