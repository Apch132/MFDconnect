using HidSharp;
using HidSharp.Reports;

namespace MFDConnect.Hardware.Discovery;

/// <summary>
/// Real Windows HID enumeration via HidSharp 2.6.4.
/// Discovery / identity only — does not open continuous readers or parse button reports.
/// </summary>
public sealed class HidSharpEnumerationSource : IHidEnumerationSource
{
    private readonly DeviceList _deviceList;
    private readonly EventHandler<DeviceListChangedEventArgs> _changedHandler;
    private bool _disposed;

    public HidSharpEnumerationSource()
        : this(DeviceList.Local)
    {
    }

    internal HidSharpEnumerationSource(DeviceList deviceList)
    {
        _deviceList = deviceList ?? throw new ArgumentNullException(nameof(deviceList));
        _changedHandler = (_, _) => TopologyChanged?.Invoke(this, EventArgs.Empty);
        _deviceList.Changed += _changedHandler;
    }

    public event EventHandler? TopologyChanged;

    public IReadOnlyList<RawHidDeviceObservation> Enumerate()
    {
        ObjectDisposedException.ThrowIf(_disposed, this);

        var results = new List<RawHidDeviceObservation>();
        IEnumerable<HidDevice> devices;
        try
        {
            devices = _deviceList.GetHidDevices();
        }
        catch (Exception ex)
        {
            // Global enumeration failure — surface as empty with a synthetic error row? Prefer throw-less empty;
            // provider records global error separately. Re-throwing would kill refresh.
            _ = ex;
            return results;
        }

        foreach (var device in devices)
        {
            results.Add(Observe(device));
        }

        return results;
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _deviceList.Changed -= _changedHandler;
    }

    private static RawHidDeviceObservation Observe(HidDevice device)
    {
        var path = SafeGet(() => device.DevicePath, fallback: string.Empty) ?? string.Empty;
        var vendor = TryUShort(() => device.VendorID);
        var product = TryUShort(() => device.ProductID);
        var release = TryUShort(() => device.ReleaseNumberBcd);
        var manufacturer = TryGetString(() => device.GetManufacturer());
        var productName = TryGetString(() => device.GetProductName());
        var serial = TryGetString(() => device.GetSerialNumber());
        var interfaceId = HidDevicePathParser.TryExtractInterfaceId(path);

        int? inputLen = null;
        int? outputLen = null;
        int? featureLen = null;
        ushort? usagePage = null;
        ushort? usage = null;
        var accessible = true;
        string? accessError = null;

        try
        {
            inputLen = PositiveOrNull(device.GetMaxInputReportLength());
            outputLen = PositiveOrNull(device.GetMaxOutputReportLength());
            featureLen = PositiveOrNull(device.GetMaxFeatureReportLength());
        }
        catch (Exception ex)
        {
            accessible = false;
            accessError = AppendError(accessError, $"report-length: {ex.GetType().Name}");
        }

        try
        {
            var descriptor = device.GetReportDescriptor();
            if (descriptor is not null)
            {
                inputLen ??= PositiveOrNull(descriptor.MaxInputReportLength);
                outputLen ??= PositiveOrNull(descriptor.MaxOutputReportLength);
                featureLen ??= PositiveOrNull(descriptor.MaxFeatureReportLength);
                (usagePage, usage) = TryExtractTopLevelUsage(descriptor);
            }
        }
        catch (Exception ex)
        {
            // Descriptor reconstruction can fail on some devices; lengths may still be known.
            accessError = AppendError(accessError, $"descriptor: {ex.GetType().Name}");
        }

        return new RawHidDeviceObservation(
            DevicePath: path,
            VendorId: vendor,
            ProductId: product,
            ReleaseNumber: release,
            Manufacturer: manufacturer,
            ProductName: productName,
            SerialNumber: serial,
            InterfaceId: interfaceId,
            UsagePage: usagePage,
            Usage: usage,
            InputReportLength: inputLen,
            OutputReportLength: outputLen,
            FeatureReportLength: featureLen,
            IsAccessible: accessible,
            AccessError: accessError);
    }

    private static (ushort? UsagePage, ushort? Usage) TryExtractTopLevelUsage(ReportDescriptor descriptor)
    {
        foreach (var item in descriptor.DeviceItems)
        {
            foreach (var value in item.Usages.GetAllValues())
            {
                var page = (ushort)((value >> 16) & 0xFFFF);
                var usage = (ushort)(value & 0xFFFF);
                if (page != 0 || usage != 0)
                {
                    return (page, usage);
                }
            }
        }

        return (null, null);
    }

    private static ushort? TryUShort(Func<int> getter)
    {
        try
        {
            var value = getter();
            if (value is < 0 or > ushort.MaxValue)
            {
                return null;
            }

            return (ushort)value;
        }
        catch
        {
            return null;
        }
    }

    private static string? TryGetString(Func<string?> getter)
    {
        try
        {
            var value = getter();
            return string.IsNullOrWhiteSpace(value) ? null : value.Trim();
        }
        catch
        {
            return null;
        }
    }

    private static T? SafeGet<T>(Func<T> getter, T? fallback = default)
    {
        try
        {
            return getter();
        }
        catch
        {
            return fallback;
        }
    }

    private static int? PositiveOrNull(int value) => value > 0 ? value : null;

    private static string AppendError(string? existing, string next) =>
        string.IsNullOrWhiteSpace(existing) ? next : $"{existing}; {next}";
}
