using HidSharp;

namespace MFDConnect.Hardware.Input;

/// <summary>Opens HidSharp streams by absolute device path.</summary>
public sealed class HidSharpReportStreamFactory : IHidReportStreamFactory
{
    public const int DefaultReadTimeoutMilliseconds = 200;

    private readonly DeviceList _deviceList;
    private readonly int _readTimeoutMilliseconds;

    public HidSharpReportStreamFactory()
        : this(DeviceList.Local, DefaultReadTimeoutMilliseconds)
    {
    }

    internal HidSharpReportStreamFactory(DeviceList deviceList, int readTimeoutMilliseconds = DefaultReadTimeoutMilliseconds)
    {
        _deviceList = deviceList ?? throw new ArgumentNullException(nameof(deviceList));
        _readTimeoutMilliseconds = readTimeoutMilliseconds > 0
            ? readTimeoutMilliseconds
            : DefaultReadTimeoutMilliseconds;
    }

    public bool TryOpen(string devicePath, out IHidReportStream? stream, out string? error)
    {
        stream = null;
        error = null;

        if (string.IsNullOrWhiteSpace(devicePath))
        {
            error = "Device path is empty.";
            return false;
        }

        try
        {
            HidDevice? device = null;
            foreach (var candidate in _deviceList.GetHidDevices())
            {
                string path;
                try
                {
                    path = candidate.DevicePath;
                }
                catch
                {
                    continue;
                }

                if (string.Equals(path, devicePath, StringComparison.OrdinalIgnoreCase))
                {
                    device = candidate;
                    break;
                }
            }

            if (device is null)
            {
                error = "HID device path not found.";
                return false;
            }

            var hidStream = device.Open();
            hidStream.ReadTimeout = _readTimeoutMilliseconds;
            stream = new HidSharpReportStream(hidStream);
            return true;
        }
        catch (Exception ex)
        {
            error = $"{ex.GetType().Name}: {ex.Message}";
            stream = null;
            return false;
        }
    }
}
