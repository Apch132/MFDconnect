using System.Diagnostics;
using System.Runtime.InteropServices;

// Independent control experiment. No WinUI, wrapper or shared handle.
// Run in a separate process from the live provider.
internal static partial class NativeReference
{
    [DllImport("SimConnect.dll", CharSet = CharSet.Ansi, ExactSpelling = true)]
    private static extern int SimConnect_Open(out IntPtr handle, string name, IntPtr window,
        uint message, IntPtr signal, uint config);
    [DllImport("SimConnect.dll", ExactSpelling = true)]
    private static extern int SimConnect_Close(IntPtr handle);
    [DllImport("SimConnect.dll", ExactSpelling = true, CharSet = CharSet.Ansi)]
    private static extern int SimConnect_AddToDataDefinition(IntPtr handle, uint definition,
        string name, string units, uint type, float epsilon, uint id);
    [DllImport("SimConnect.dll", ExactSpelling = true)]
    private static extern int SimConnect_RequestDataOnSimObject(IntPtr handle, uint request,
        uint definition, uint objectId, uint period, uint flags, uint origin, uint interval, uint limit);
    [DllImport("SimConnect.dll", ExactSpelling = true)]
    private static extern int SimConnect_GetNextDispatch(IntPtr handle, out IntPtr data, out uint size);

    public static int Run(int seconds)
    {
        if (!OperatingSystem.IsWindows() || !Environment.Is64BitProcess) return 2;
        Marshal.ThrowExceptionForHR(SimConnect_Open(out var handle, "MFDConnect baseline", IntPtr.Zero, 0, IntPtr.Zero, 0));
        try
        {
            const uint Float64 = 4, VisualFrame = 2, User = 0;
            Marshal.ThrowExceptionForHR(SimConnect_AddToDataDefinition(handle, 1, "PLANE ALTITUDE",
                "feet", Float64, 0, uint.MaxValue));
            Marshal.ThrowExceptionForHR(SimConnect_RequestDataOnSimObject(handle, 1, 1, User,
                VisualFrame, 0, 0, 0, 0));
            var watch = Stopwatch.StartNew();
            long last = -1, maxGap = 0, frames = 0, messages = 0;
            int next = 1;
            Console.WriteLine("elapsed_s,messages,altitude_frames,age_ms,max_gap_ms");
            while (watch.Elapsed.TotalSeconds < seconds)
            {
                var hr = SimConnect_GetNextDispatch(handle, out var data, out var size);
                if (hr == unchecked((int)0x80004005)) Thread.Sleep(1);
                else
                {
                    Marshal.ThrowExceptionForHR(hr);
                    if (data == IntPtr.Zero || size < 12) return 3;
                    messages++;
                    int kind = Marshal.ReadInt32(data, 8);
                    if (kind == 1 || kind == 3)
                    {
                        Console.Error.WriteLine(kind == 3 ? "QUIT" : "SIMCONNECT_RECV_EXCEPTION");
                        return 4;
                    }
                    // SIMCONNECT_RECV_SIMOBJECT_DATA header plus one FLOAT64.
                    if (kind == 8)
                    {
                        if (size != 48 || Marshal.ReadInt32(data, 0) != 48
                            || Marshal.ReadInt32(data, 12) != 1 || Marshal.ReadInt32(data, 20) != 1
                            || Marshal.ReadInt32(data, 36) != 1
                            || !double.IsFinite(BitConverter.Int64BitsToDouble(Marshal.ReadInt64(data, 40))))
                            return 3;
                        long now = watch.ElapsedMilliseconds;
                        if (last < 0 && now > 2000) return 1;
                        if (last >= 0) maxGap = Math.Max(maxGap, now - last);
                        last = now;
                        frames++;
                    }
                }
                if (watch.Elapsed.TotalSeconds >= next)
                {
                    Console.WriteLine($"{next},{messages},{frames},{(last < 0 ? -1 : watch.ElapsedMilliseconds - last)},{maxGap}");
                    next++;
                }
            }
            return frames < 18 * seconds || watch.ElapsedMilliseconds - last > 250 || maxGap > 250 ? 1 : 0;
        }
        finally { SimConnect_Close(handle); }
    }
}
