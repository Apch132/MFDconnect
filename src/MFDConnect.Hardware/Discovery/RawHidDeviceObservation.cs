namespace MFDConnect.Hardware.Discovery;

/// <summary>
/// Library-agnostic HID observation captured during discovery.
/// Must not expose HidSharp / Win32 types.
/// </summary>
public sealed record RawHidDeviceObservation(
    string DevicePath,
    ushort? VendorId,
    ushort? ProductId,
    ushort? ReleaseNumber,
    string? Manufacturer,
    string? ProductName,
    string? SerialNumber,
    string? InterfaceId,
    ushort? UsagePage,
    ushort? Usage,
    int? InputReportLength,
    int? OutputReportLength,
    int? FeatureReportLength,
    bool IsAccessible,
    string? AccessError);
