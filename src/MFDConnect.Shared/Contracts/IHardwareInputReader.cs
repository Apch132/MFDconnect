using MFDConnect.Shared.Models.Hardware;

namespace MFDConnect.Shared.Contracts;

/// <summary>
/// Continuous HID report reader for one physical device.
/// Implementations live in <c>MFDConnect.Hardware</c> (009.2+).
/// Publishes transitions via <see cref="InputReceived"/>; the host forwards them to <see cref="IHardwareInputBus"/>.
/// </summary>
public interface IHardwareInputReader : IAsyncDisposable
{
    string DeviceId { get; }

    HardwareRuntimeState State { get; }

    HardwareSnapshot? CurrentSnapshot { get; }

    event EventHandler<HardwareInputEvent>? InputReceived;

    event EventHandler<HardwareSnapshot>? SnapshotUpdated;

    Task StartAsync(CancellationToken cancellationToken);

    Task StopAsync(CancellationToken cancellationToken);
}
