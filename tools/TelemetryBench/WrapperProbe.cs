using Bench;
using SimConnect.NET;
using System.Reflection;
using System.Runtime.InteropServices;

internal static class WrapperProbe
{
    private static IDisposable Subscribe<T>(SimConnectClient client, Block b, ProbeRun run) where T : unmanaged =>
        client.SimVars.Subscribe<T>(b.Period, value =>
        {
            var bytes = MemoryMarshal.AsBytes(MemoryMarshal.CreateReadOnlySpan(ref value, 1));
            run.Receive(b, MemoryMarshal.Cast<byte, double>(bytes));
        }, 0, CancellationToken.None);

    internal static async Task Compare(ProbeRun run, bool scalar)
    {
        await using var client = new SimConnectClient("MFDConnect wrapper P0") { AutoReconnectEnabled = false };
        client.ErrorOccurred += (_, e) => run.Reject("wrapper", $"{e.Error} {e.Context} {e.Exception}");
        var observed = new HashSet<int>();
        client.RawMessageReceived += (_, e) =>
        {
            if (e.MessageId == SimConnectRecvId.Quit) run.Reject("wrapper", "QUIT");
            if ((int)e.MessageId == 8 && e.DataSize >= 40 && e.DataPointer != IntPtr.Zero)
            {
                int Read(int offset) => Marshal.ReadInt32(e.DataPointer, offset);
                if (run.CompactTrace && !observed.Add(Read(12))) return;
                run.Log("wrapper", "raw", $"req={Read(12)} def={Read(20)} object={Read(16)} count={Read(36)} bytes={e.DataSize}");
            }
            else run.Log("wrapper", "message", e.MessageId.ToString());
        };
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(15));
        await client.ConnectAsync(IntPtr.Zero, 0, 0, timeout.Token);
        run.RecordModules();
        var handles = new List<IDisposable>();
        try
        {
            run.Start();
            foreach (var b in run.Blocks)
            {
                run.Log(b.Name, "subscribe", "HRESULT and SendID unavailable through the public wrapper");
                var subscription = scalar
                    ? client.SimVars.Subscribe<double>("PLANE ALTITUDE", "feet", b.Period,
                        v => run.Receive(b, [v]), 0, CancellationToken.None)
                    : (IDisposable)typeof(WrapperProbe).GetMethod(nameof(Subscribe), BindingFlags.Static | BindingFlags.NonPublic)!
                        .MakeGenericMethod(b.Payload).Invoke(null, [client, b, run])!;
                handles.Add(subscription);
                run.Log(b.Name, "registered");
            }
            while (run.Running) await Task.Delay(10);
            foreach (var item in handles.OfType<SimConnect.NET.SimVar.ISimVarSubscription>())
                if (item.Completion.IsFaulted) run.Reject("wrapper", item.Completion.Exception!.ToString());
        }
        finally
        {
            foreach (var handle in handles) handle.Dispose();
        }
    }
}
