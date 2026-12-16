using Bench;
using System.Runtime.InteropServices;

internal static partial class NativeReference
{
    [DllImport("SimConnect.dll", ExactSpelling = true)]
    private static extern int SimConnect_GetLastSentPacketID(IntPtr handle, out uint packet);

    internal static void Compare(ProbeRun run)
    {
        var open = SimConnect_Open(out var handle, "MFDConnect native P0", IntPtr.Zero, 0, IntPtr.Zero, 0);
        run.Log("native", "open", $"hr={open:X8}");
        Marshal.ThrowExceptionForHR(open);
        try
        {
            run.RecordModules();
            void Sent(Block b, string operation, int hr)
            {
                var idResult = SimConnect_GetLastSentPacketID(handle, out uint id);
                run.Log(b.Name, operation, $"hr={hr:X8} sendId={id} idHr={idResult:X8} definition={b.Id} request={b.Id}");
                Marshal.ThrowExceptionForHR(hr);
                Marshal.ThrowExceptionForHR(idResult);
            }
            run.Start();
            foreach (var b in run.Blocks)
            {
                foreach (var field in b.Fields)
                    Sent(b, "add " + field.Name, SimConnect_AddToDataDefinition(handle, b.Id,
                        field.Name, field.Unit!, 4, 0, uint.MaxValue));
                Sent(b, "request", SimConnect_RequestDataOnSimObject(handle, b.Id, b.Id, 0,
                    (uint)b.Period, 0, 0, 0, 0));
            }
            var map = run.Blocks.ToDictionary(b => b.Id);
            var buffer = new double[run.Blocks.Max(b => b.Fields.Length)];
            while (run.Running)
            {
                int hr = SimConnect_GetNextDispatch(handle, out var data, out var size);
                if (hr == unchecked((int)0x80004005)) { Thread.Sleep(1); continue; }
                Marshal.ThrowExceptionForHR(hr);
                if (data == IntPtr.Zero || size < 12 || Marshal.ReadInt32(data) != size)
                    throw new InvalidDataException("Invalid dispatch header");
                var kind = Marshal.ReadInt32(data, 8);
                if (kind == 1 && size >= 24)
                {
                    run.Reject("native", $"exception={Marshal.ReadInt32(data,12)} sendId={Marshal.ReadInt32(data,16)} index={Marshal.ReadInt32(data,20)}");
                    continue;
                }
                if (kind is 1 or 3) throw new IOException($"SimConnect message {kind}");
                if (kind != 8) { run.Log("native", "message", kind.ToString()); continue; }
                if (size < 40 || !map.TryGetValue((uint)Marshal.ReadInt32(data, 12), out var b)
                    || !Matches(data, size, b)) { run.Reject("native", "unexpected route or size"); continue; }
                Marshal.Copy(data + 40, buffer, 0, b.Fields.Length);
                run.Receive(b, buffer.AsSpan(0, b.Fields.Length), (uint)Marshal.ReadInt32(data, 16));
            }
        }
        finally { Marshal.ThrowExceptionForHR(SimConnect_Close(handle)); }
    }

    private static bool Matches(IntPtr data, uint size, Block b) =>
        size == 40 + b.Size && Marshal.ReadInt32(data, 0) == size &&
        Marshal.ReadInt32(data, 8) == 8 && Marshal.ReadInt32(data, 12) == b.Id &&
        Marshal.ReadInt32(data, 20) == b.Id && Marshal.ReadInt32(data, 24) == 0 &&
        Marshal.ReadInt32(data, 36) == b.Fields.Length;

    internal static void VerifyDecoder()
    {
        foreach (var b in Block.All.Take(1).Concat(Block.Extended))
        {
            int length = 40 + b.Size;
            IntPtr data = Marshal.AllocHGlobal(length);
            try
            {
                Marshal.WriteInt32(data, length);
                Marshal.WriteInt32(data, 8, 8);
                Marshal.WriteInt32(data, 12, (int)b.Id);
                Marshal.WriteInt32(data, 20, (int)b.Id);
                Marshal.WriteInt32(data, 24, 0);
                Marshal.WriteInt32(data, 36, b.Fields.Length);
                if (!Matches(data, (uint)length, b) || Matches(data, (uint)length - 1, b))
                    throw new InvalidDataException("Native layout");
                foreach (int offset in new[] { 0, 8, 12, 20, 24, 36 })
                {
                    var n = Marshal.ReadInt32(data, offset);
                    Marshal.WriteInt32(data, offset, n + 1);
                    if (Matches(data, (uint)length, b)) throw new InvalidDataException("Route mismatch");
                    Marshal.WriteInt32(data, offset, n);
                }
            }
            finally { Marshal.FreeHGlobal(data); }
        }
    }
}
