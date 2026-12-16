using System.Runtime.InteropServices;

namespace MFDConnect.SimConnect;

/// <summary>
/// Minimal native SimConnect interop for packet correlation (010.2A).
/// Uses the same <c>SimConnect.dll</c> loaded by SimConnect.NET.
/// </summary>
internal static class SimConnectNativeMethods
{
    private const string DllName = "SimConnect.dll";

    [DllImport(DllName, CallingConvention = CallingConvention.StdCall)]
    private static extern int SimConnect_GetLastSentPacketID(IntPtr hSimConnect, out uint dwSendID);

    /// <summary>
    /// Returns the last outbound packet id for <paramref name="handle"/>, or null when unavailable.
    /// </summary>
    public static uint? TryGetLastSentPacketId(IntPtr handle)
    {
        if (handle == IntPtr.Zero)
        {
            return null;
        }

        try
        {
            var hr = SimConnect_GetLastSentPacketID(handle, out var sendId);
            return hr == 0 ? sendId : null;
        }
        catch (DllNotFoundException)
        {
            return null;
        }
        catch (EntryPointNotFoundException)
        {
            return null;
        }
        catch (BadImageFormatException)
        {
            return null;
        }
    }
}
