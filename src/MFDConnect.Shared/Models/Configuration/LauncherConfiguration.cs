namespace MFDConnect.Shared.Models.Configuration;

/// <summary>
/// Central persistable configuration aggregate — user intent, not observed provider state.
/// Immutable; mutations produce a new instance via the configuration service.
/// </summary>
public sealed record LauncherConfiguration(
    ConfigurationId Id,
    int SchemaVersion,
    string DisplayName,
    UxProfileId ActiveUxProfileId,
    IReadOnlyList<UxProfileConfiguration> UxProfiles,
    IReadOnlyList<MfdInstanceConfiguration> Instances,
    IReadOnlyList<DisplayTargetConfiguration> DisplayTargets,
    IReadOnlyList<HardwareTargetConfiguration> HardwareTargets,
    IReadOnlyList<FunctionBindingConfiguration> FunctionBindings)
{
    /// <summary>Current persistable schema version (004.2+). Migrations may advance this later.</summary>
    public const int CurrentSchemaVersion = 1;
}
