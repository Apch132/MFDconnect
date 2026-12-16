namespace MFDConnect.Hardware.Input;

/// <summary>
/// Non-blocking HID input report stream. Implementations wrap HidSharp; tests inject fakes.
/// </summary>
public interface IHidReportStream : IAsyncDisposable
{
    /// <summary>
    /// Reads one HID input report into <paramref name="buffer"/>.
    /// Returns bytes copied, or 0 on timeout with no data.
    /// </summary>
    ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken);
}
