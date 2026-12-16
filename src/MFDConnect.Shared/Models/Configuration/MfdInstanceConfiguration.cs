namespace MFDConnect.Shared.Models.Configuration;

/// <summary>
/// Persistable configuration for one MFD instance. No WinUI, handles, or runtime state.
/// </summary>
public sealed record MfdInstanceConfiguration(
    MfdInstanceId Id,
    string DisplayName,
    int DisplayOrder,
    bool IsEnabled,
    DisplayTargetId? DisplayTargetId,
    HardwareTargetId? HardwareTargetId,
    D1CalibrationConfiguration Calibration,
    InitialDestinationConfiguration InitialDestination,
    UxProfileId? UxProfileOverrideId,
    MfdDisplayMode DisplayMode = MfdDisplayMode.PhysicalD1);
