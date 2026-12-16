namespace MFDConnect.SimConnect;

/// <summary>
/// Serializes all outbound SimVar Gets for a connection so AddToDataDefinition
/// is always acknowledged before the next RequestDataOnSimObject (010.2A).
/// Prevents the Aircraft API Task.WhenAll storm that triggers UNRECOGNIZED_ID (Index=2 / DefineID).
/// </summary>
internal static class SimConnectRequestGate
{
    public static readonly SemaphoreSlim Mutex = new(1, 1);
}
