using MFDConnect.Shared.Models.Session;

namespace MFDConnect.Shared.Runtime;

/// <summary>
/// Process-wide fan-out of the official <see cref="RuntimeStateSnapshot"/> to MFD runtime windows (008.6F).
/// Publisher: <c>RuntimeStateAuthority</c>. Consumers marshal to their DispatcherQueue.
/// </summary>
public static class MfdRuntimeStateHub
{
    public static RuntimeStateSnapshot Latest { get; private set; } = RuntimeStateSnapshot.Idle;

    public static event Action<RuntimeStateSnapshot>? Changed;

    public static void Publish(RuntimeStateSnapshot snapshot)
    {
        ArgumentNullException.ThrowIfNull(snapshot);
        if (snapshot.Sequence < Latest.Sequence)
        {
            return;
        }

        Latest = snapshot;
        Changed?.Invoke(snapshot);
    }
}
