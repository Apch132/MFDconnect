using MFDConnect.Shared.Models.Configuration;

namespace MFDConnect.Shared.Contracts;

/// <summary>
/// Central configuration service. Source of truth for user intent.
/// Persistence (when registered) is an adapter behind this service — ViewModels never touch disk.
/// </summary>
public interface ILauncherConfigurationService
{
    LauncherConfiguration Current { get; }

    ConfigurationValidationResult Validation { get; }

    /// <summary>Outcome of the last store load (startup or after <see cref="Reset"/>).</summary>
    LauncherConfigurationLoadStatus LastLoadStatus { get; }

    /// <summary>Diagnostic message from the last load/recovery action, if any.</summary>
    string? LastPersistenceMessage { get; }

    event EventHandler? ConfigurationChanged;

    ConfigurationValidationResult Validate();

    /// <summary>Persists <see cref="Current"/> via the registered store. No-op when no store is attached.</summary>
    void Save();

    /// <summary>
    /// Replaces the in-memory model with a factory default, clears the store, then saves the default.
    /// </summary>
    void Reset();

    /// <summary>
    /// Deduplicates display/hardware targets and renames legacy demo labels. Persists when a store is attached.
    /// </summary>
    LauncherConfigurationNormalizationResult Normalize();

    MfdInstanceId AddInstance(string displayName);

    bool RemoveInstance(MfdInstanceId instanceId);

    bool RenameInstance(MfdInstanceId instanceId, string displayName);

    bool SetInstanceEnabled(MfdInstanceId instanceId, bool isEnabled);

    bool AssociateDisplay(MfdInstanceId instanceId, DisplayTargetId? displayTargetId);

    bool AssociateHardware(MfdInstanceId instanceId, HardwareTargetId? hardwareTargetId);

    bool SetCalibration(MfdInstanceId instanceId, D1CalibrationConfiguration calibration);

    /// <summary>Sets the explicit display host mode (PhysicalD1 / DesktopFallback). Persists with Save.</summary>
    bool SetDisplayMode(MfdInstanceId instanceId, MfdDisplayMode displayMode);

    bool SetInitialDestination(MfdInstanceId instanceId, InitialDestinationConfiguration destination);

    bool SetActiveUxProfile(UxProfileId profileId);

    bool UpdateUxProfile(UxProfileConfiguration profile);

    DisplayTargetId AddDisplayTarget(DisplayTargetConfiguration target);

    /// <summary>
    /// Inserts or updates a display target matched by <see cref="DisplayTargetConfiguration.ExternalId"/> when present.
    /// </summary>
    DisplayTargetId UpsertDisplayTarget(DisplayTargetConfiguration target);

    bool RemoveDisplayTarget(DisplayTargetId displayTargetId);

    HardwareTargetId AddHardwareTarget(HardwareTargetConfiguration target);

    /// <summary>
    /// Inserts or updates a hardware target matched by <see cref="HardwareTargetConfiguration.ExternalId"/> when present.
    /// </summary>
    HardwareTargetId UpsertHardwareTarget(HardwareTargetConfiguration target);

    bool RemoveHardwareTarget(HardwareTargetId hardwareTargetId);

    FunctionBindingId AddFunctionBinding(string functionId, string physicalCommandId);

    bool RemoveFunctionBinding(FunctionBindingId bindingId);
}

/// <summary>Outcome of <see cref="ILauncherConfigurationService.Normalize"/>.</summary>
public sealed record LauncherConfigurationNormalizationResult(
    int RemovedDisplayDuplicates,
    int RemovedHardwareDuplicates,
    bool RenamedLegacyDemo,
    string? LogMessage);
