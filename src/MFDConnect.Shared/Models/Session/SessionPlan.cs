using MFDConnect.Shared.Models.Configuration;
using MFDConnect.Shared.Models.Display;

namespace MFDConnect.Shared.Models.Session;

/// <summary>
/// Side-effect-free executable plan derived from <see cref="LauncherConfiguration"/>.
/// Does not open windows, call Windows/HID/SimConnect, or write disk.
/// </summary>
public sealed record SessionPlan(
    ConfigurationId ConfigurationId,
    UxProfileId ActiveUxProfileId,
    string ActiveUxProfileName,
    IReadOnlyList<PlannedMfdInstance> Instances,
    IReadOnlyList<string> RequiredSharedResourceKeys,
    IReadOnlyList<ConfigurationValidationIssue> Warnings);

/// <summary>One planned MFD runtime slot (dynamic 0..n) with resolved placement.</summary>
public sealed record PlannedMfdInstance(
    MfdInstanceId ConfigurationInstanceId,
    string DisplayName,
    int DisplayOrder,
    DisplayTargetId DisplayTargetId,
    HardwareTargetId HardwareTargetId,
    D1CalibrationConfiguration Calibration,
    InitialDestinationConfiguration InitialDestination,
    UxProfileId EffectiveUxProfileId,
    ResolvedDisplayTarget? ResolvedTarget,
    bool IsPlacementReady,
    MfdDisplayMode DisplayMode = MfdDisplayMode.PhysicalD1);
