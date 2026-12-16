namespace MFDConnect.Shared.Models.Hardware;

/// <summary>
/// Observed hardware descriptor (immutable DTO). Independent of HID / Win32 types.
/// </summary>
public sealed record ObservedHardwareDevice(
    HardwareDeviceIdentity Identity,
    string Name,
    string? Manufacturer,
    string Kind,
    HardwareClassification Classification,
    string ClassificationReason,
    bool IsMfdCandidate,
    bool IsPresent,
    HardwareConnectionStatus ConnectionStatus,
    HardwareCapabilities Capabilities,
    string Status,
    string? ReadError,
    DateTimeOffset FirstObservedUtc,
    DateTimeOffset LastObservedUtc)
{
    public string Id => Identity.LogicalId;
}
