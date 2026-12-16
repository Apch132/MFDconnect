using MFDConnect.SimConnect.Acquisition;
using System.Collections.Concurrent;

namespace MFDConnect.SimConnect.Tests;

public sealed class NativePumpTests
{
    [Fact]
    public void DelayedErrorsNeverResolveToAnUnrelatedRoute()
    {
        var registry = new RequestRegistry<string>();
        var a = registry.Reserve("old");
        registry.Record(123, a.Request, "add");
        Assert.Equal("old", registry.ResolveError(123, out var op));
        Assert.Equal("add", op);
        registry.Retire(a.Request);
        registry.Reserve("other");
        Assert.Null(registry.ResolveError(123, out _));
        registry.Reset();
        var b = registry.Reserve("new");
        Assert.NotEqual(a.Request, b.Request);
        Assert.NotEqual(a.Definition, b.Definition);
        Assert.Null(registry.Resolve(a.Request));
    }

    [Fact]
    public async Task SingleOwner_Pause_Reload_Resume_Quit()
    {
        var api = new Fake();
        var lost = new TaskCompletionSource<Exception>(TaskCreationOptions.RunContinuationsAsynchronously);
        var pump = new DispatchPump(api, api, TimeProvider.System, "fake", 7, e => lost.TrySetResult(e));
        api.Post(2);
        await pump.StartAsync(default).WaitAsync(TimeSpan.FromSeconds(3));
        api.Post(4, DispatchPump.PauseId, 1);
        api.Post(8);
        api.Post(6, DispatchPump.AircraftId);
        api.Post(4, DispatchPump.PauseId, 0);
        api.Post(8);
        api.Post(3);
        Assert.IsType<EndOfStreamException>(await lost.Task.WaitAsync(TimeSpan.FromSeconds(3)));
        await pump.StopAsync();
        Assert.Equal(8, pump.Generation);
        Assert.Equal([8], api.Deliveries);
        Assert.Single(api.Threads);
        Assert.Equal(1, api.Closed);
    }

    [Fact]
    public async Task StartStop100Times()
    {
        for (int i = 0; i < 100; i++)
        {
            var api = new Fake();
            api.Post(2);
            var pump = new DispatchPump(api, api, TimeProvider.System, "fake", i, _ => { });
            await pump.StartAsync(default);
            await Task.WhenAll(pump.StopAsync(), pump.StopAsync());
            Assert.Equal(1, api.Closed);
            Assert.False(pump.Connected);
        }
    }

    private sealed class Clock : TimeProvider
    {
        public long Tick;
        public override long GetTimestamp() => Interlocked.Read(ref Tick);
        public override long TimestampFrequency => 1000;
    }

    [Fact]
    public async Task SilentPauseChecksTransportAndDetectsAbruptLoss()
    {
        var clock = new Clock();
        var api = new Fake();
        var lost = new TaskCompletionSource<Exception>(TaskCreationOptions.RunContinuationsAsynchronously);
        var pump = new DispatchPump(api, api, clock, "test", 1, e => lost.TrySetResult(e));
        api.Post(2);
        await pump.StartAsync(default).WaitAsync(TimeSpan.FromSeconds(3));
        try
        {
            await api.Running.Task.WaitAsync(TimeSpan.FromSeconds(3));
            api.Post(4, DispatchPump.PauseId, 1);
            await api.Paused.Task.WaitAsync(TimeSpan.FromSeconds(3));
            Interlocked.Exchange(ref clock.Tick, 3100);
            await api.Probed.Task.WaitAsync(TimeSpan.FromSeconds(3));
            Assert.True(pump.Connected);
            Assert.Empty(api.Deliveries);
            Interlocked.Exchange(ref clock.Tick, 10001);
            Assert.IsType<TimeoutException>(await lost.Task.WaitAsync(TimeSpan.FromSeconds(3)));
        }
        finally { await pump.StopAsync(); }
    }

    private sealed class Fake : ISimConnectTransport, IAcquisitionPlan
    {
        private readonly ConcurrentQueue<uint[]> _queue = new();
        public void Post(uint kind, uint id = 0, uint value = 0) => _queue.Enqueue([24, 0, kind, 0, id, value]);
        public readonly HashSet<int> Threads = [];
        public readonly List<int> Deliveries = [];
        public int Closed;
        public void Open(string name)
        {
            Threads.Add(Environment.CurrentManagedThreadId);
            Post(4, DispatchPump.SimId, 1);
            Post(4, DispatchPump.PauseId, 0);
        }
        public void Dispose() { Threads.Add(Environment.CurrentManagedThreadId); Closed++; }
        internal readonly TaskCompletionSource Running = new(TaskCreationOptions.RunContinuationsAsynchronously);
        internal readonly TaskCompletionSource Paused = new(TaskCreationOptions.RunContinuationsAsynchronously);
        internal readonly TaskCompletionSource Probed = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public void CheckConnection() => Probed.TrySetResult();
        public uint Event(uint id, string name) => id;
        public uint Add(uint definition, string variable, string unit, bool text) => definition;
        public uint Request(uint request, uint definition, WirePeriod period) => request;
        public uint Clear(uint definition) => definition;
        public int Next(byte[] buffer)
        {
            Threads.Add(Environment.CurrentManagedThreadId);
            if (!_queue.TryDequeue(out var packet)) return 0;
            Buffer.BlockCopy(packet, 0, buffer, 0, 24);
            return 24;
        }
        public void Reset(ISimConnectTransport transport, Reception now) { }
        public void Tick(ISimConnectTransport transport, Reception now) { }
        public void Receive(ReadOnlySpan<byte> packet, Reception now) => Deliveries.Add(now.Generation);
        public void Fault(uint code, uint send, uint index, Reception now) { }
        public void Pause(bool paused, Reception now) => (paused ? Paused : Running).TrySetResult();
    }
}
