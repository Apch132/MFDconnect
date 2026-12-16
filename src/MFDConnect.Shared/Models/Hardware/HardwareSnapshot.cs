namespace MFDConnect.Shared.Models.Hardware;

/// <summary>Point-in-time hardware state (not a transition).</summary>
public sealed record HardwareSnapshot(
    string DeviceId,
    DateTimeOffset CapturedUtc,
    HardwareConnectionStatus ConnectionStatus,
    HardwareCapabilities Capabilities,
    IReadOnlyList<PhysicalButton> Buttons,
    IReadOnlyList<PhysicalAxis> Axes,
    IReadOnlyList<PhysicalSwitch> Switches,
    string? LastError);
