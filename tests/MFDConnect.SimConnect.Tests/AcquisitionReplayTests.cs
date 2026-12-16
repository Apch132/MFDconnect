using System.Collections.Concurrent;
using MFDConnect.SimConnect.Acquisition;
using MFDConnect.Shared.Models.SimConnectCatalog;
using MFDConnect.Shared.Models.Telemetry;
using static MFDConnect.SimConnect.Tests.NativePlanTests;

namespace MFDConnect.SimConnect.Tests;

public sealed class AcquisitionReplayTests
{
    [Fact]
    public void AsynchronousClocksAcrossMidnightNeverBlockOtherFields()
    {
        var midnight = new DateTime(2026, 12, 12, 0, 0, 0, DateTimeKind.Utc);
        var sample = ScriptedSimConnectSession.CreateDefaultSample() with
        {
            AbsoluteTimeSeconds = midnight.Ticks / 1e7 + 31622400 - .25,
            ZuluTimeSeconds = .125, LocalTimeSeconds = 3600.125
        };
        var frame = SimConnectRawFrameBuilder.ToFrame(1, sample, "MSFS");
        Assert.Equal(12, frame.LocalTime.Value.Day);
        Assert.Equal(TimeSpan.FromHours(1), frame.LocalTime.Value.Offset);
        Assert.Equal(frame.ZuluTime.Value, frame.LocalTime.Value);
        Assert.True(frame.PitchDegrees.HasReceivedValue);
    }

    [Fact]
    public void LongSilence_RecoversWithoutResetOrRequestStorm()
    {
        var plan = Plan();
        var api = new Link();
        api.Start(plan);
        for (int i = 1; i < 200; i++)
            plan.Tick(api, T with { Tick = TimeProvider.System.TimestampFrequency * i / 10 });
        var calls = api.Calls.Where(c => c.Fields.Contains("PLANE PITCH DEGREES")).ToArray();
        Assert.Equal(3, calls.Length);
        Dictionary<string,Observation> values = [];
        plan.CopyTo(values);
        Assert.Equal(ReadingState.Timeout, values[SimVarIds.Pitch].State);
        var now = T with { Tick = TimeProvider.System.TimestampFrequency * 20 };
        plan.Receive(calls[0].Packet(80), now);
        plan.Receive(calls[^1].Packet(12), now);
        plan.CopyTo(values);
        Assert.Equal(12, values[SimVarIds.Pitch].Number);
        Assert.Equal(ReadingState.Valid, values[SimVarIds.Pitch].State);
        Assert.Equal(1, plan.RejectedPackets);
        var corrupt = calls[^1].Packet(13);
        BitConverter.TryWriteBytes(corrupt.AsSpan(40), double.NaN);
        plan.Receive(corrupt, now);
        plan.CopyTo(values);
        Assert.Equal(ReadingState.Invalid, values[SimVarIds.Pitch].State);
        Assert.Equal(13, values[SimVarIds.Bank].Number);
    }

    [Fact]
    public async Task PumpThroughProvider_PauseAircraftChangeAndLatePacket()
    {
        var transport = new Replay();
        var options = new SimConnectTelemetryOptions();
        var real = new SimConnectNetSession(options) { CreateTransport = () => transport };
        await using var provider = new SimConnectTelemetryProvider(options, real);
        await provider.StartAsync();
        await Until(() => provider.LatestSnapshot?.Metadata.AcquisitionGeneration == 1);
        var first = transport.Motion!;
        transport.EventPacket(4, DispatchPump.PauseId, 4);
        await Until(() => provider.LatestSnapshot?.Position.PitchDegrees.Quality == TelemetryValueQuality.Stale);
        transport.EventPacket(6, DispatchPump.AircraftId, 0);
        await Until(() => real.ConnectionGeneration == 2 && provider.LatestSnapshot == null);
        transport.EventPacket(4, DispatchPump.PauseId, 0);
        await Until(() => provider.LatestSnapshot?.Metadata.AcquisitionGeneration == 2);
        transport.Queue.Enqueue(first.Packet(77));
        await Task.Delay(110);
        Assert.Equal(2, provider.LatestSnapshot!.Position.PitchDegrees.Value);
        Assert.Equal(1, real.RealtimePushCount);
        transport.EventPacket(4, DispatchPump.SimId, 0);
        await Until(() => real.ConnectionGeneration == 3 && provider.LatestSnapshot == null);
        transport.EventPacket(6, DispatchPump.FlightId, 0);
        transport.Queue.Enqueue(first.Packet(78));
        await Until(() => real.ConnectionGeneration == 4);
        Assert.True(real.Paused);
        Assert.Null(provider.LatestSnapshot);
        transport.EventPacket(4, DispatchPump.SimId, 1);
        await Until(() => provider.LatestSnapshot?.Metadata.AcquisitionGeneration == 4);
        Assert.Equal(2, provider.LatestSnapshot!.Position.PitchDegrees.Value);
        await provider.StopAsync();
    }

    [Fact]
    public async Task SimulatorRestartsAfterQuickRetriesAreExhausted()
    {
        var first = new Replay();
        int attempts = 0;
        var options = new SimConnectTelemetryOptions { MaxReconnectAttempts = 1 };
        var session = new SimConnectNetSession(options)
        {
            CreateTransport = () => ++attempts switch
            {
                1 => first,
                2 or 3 => throw new IOException("MSFS still restarting"),
                _ => new Replay()
            }
        };
        await using var provider = new SimConnectTelemetryProvider(options, session);
        await provider.StartAsync();
        await Until(() => provider.LatestSnapshot != null);
        first.EventPacket(3, 0, 0);
        await Until(() => provider.ConnectionState == SimulatorConnectionState.WaitingForSimulator);
        Assert.Null(provider.LatestSnapshot);
        await Until(() => provider.LatestSnapshot?.Metadata.AcquisitionGeneration == 2);
        Assert.Equal(4, attempts);
        Assert.Equal(1, provider.Health.ReconnectCount);
        await provider.StopAsync();
    }

    private static async Task Until(Func<bool> ready)
    {
        using var timeout = new CancellationTokenSource(3000);
        while (!ready()) await Task.Delay(5, timeout.Token);
    }

    private sealed class Replay : ISimConnectTransport
    {
        private readonly Link _link = new();
        internal readonly ConcurrentQueue<byte[]> Queue = new();
        internal volatile Call? Motion;
        internal void EventPacket(uint type, uint id, uint value)
        {
            var b = new byte[24];
            Buffer.BlockCopy(new uint[] { 24, 0, type, 0, id, value }, 0, b, 0, 24);
            Queue.Enqueue(b);
        }
        public void Open(string name)
        {
            EventPacket(2, 0, 0);
            EventPacket(4, DispatchPump.SimId, 1);
            EventPacket(4, DispatchPump.PauseId, 0);
        }
        public void CheckConnection() { }
        public uint Event(uint id, string name) => _link.Event(id,name);
        public uint Add(uint d, string variable, string unit, bool text) => _link.Add(d,variable,unit,text);
        public uint Request(uint id, uint d, WirePeriod period)
        {
            var send = _link.Request(id,d,period);
            if (period != WirePeriod.Never && _link.Calls[^1].Fields.Contains("PLANE PITCH DEGREES"))
            {
                var value = Motion == null ? 1 : 2;
                Motion = _link.Calls[^1];
                Queue.Enqueue(Motion.Packet(value));
            }
            return send;
        }
        public int Next(byte[] buffer)
        {
            if (!Queue.TryDequeue(out var b)) return 0;
            b.CopyTo(buffer,0);
            return b.Length;
        }
        public uint Clear(uint d) => _link.Clear(d);
        public void Dispose() { }
    }
}
