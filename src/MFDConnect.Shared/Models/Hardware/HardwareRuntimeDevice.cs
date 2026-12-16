using MFDConnect.Shared.Models.Configuration;

namespace MFDConnect.Shared.Models.Hardware;

/// <summary>Runtime association of an observed device to a configured instance slot.</summary>
public sealed record HardwareRuntimeDevice(
    string RuntimeId,
    HardwareDeviceIdentity Identity,
    MfdInstanceId? InstanceConfigurationId,
    HardwareTargetId? HardwareTargetId,
    HardwareRuntimeState State,
    HardwareCapabilities Capabilities,
    HardwareSnapshot? CurrentSnapshot,
    string? LastError,
    DateTimeOffset? ConnectedUtc,
    DateTimeOffset? DisconnectedUtc,
    long EventCount,
    int ReconnectCount);
