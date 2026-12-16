namespace MFDConnect.Shared.Contracts;

/// <summary>
/// Process-wide coordinator for live HID input readers.
/// Opens CarrierAce (and future) devices, forwards transitions to <see cref="IHardwareInputBus"/>.
/// </summary>
public interface IHardwareInputReaderHost : IAsyncDisposable
{
    IReadOnlyList<IHardwareInputReader> ActiveReaders { get; }

    bool IsRunning { get; }

    Task StartAsync(CancellationToken cancellationToken = default);

    Task StopAsync(CancellationToken cancellationToken = default);
}
