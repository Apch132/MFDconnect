namespace MFDConnect.Hardware.Input;

/// <summary>Opens a continuous HID input stream for a device path.</summary>
public interface IHidReportStreamFactory
{
    /// <summary>
    /// Attempts to open <paramref name="devicePath"/>.
    /// On failure, <paramref name="stream"/> is null and <paramref name="error"/> describes why.
    /// </summary>
    bool TryOpen(string devicePath, out IHidReportStream? stream, out string? error);
}
