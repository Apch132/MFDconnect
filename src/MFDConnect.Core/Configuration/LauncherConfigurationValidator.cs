using MFDConnect.Shared.Models.Configuration;

namespace MFDConnect.Core.Configuration;

/// <summary>
/// Structural and launch-readiness validation for <see cref="LauncherConfiguration"/>.
/// </summary>
public static class LauncherConfigurationValidator
{
    public static ConfigurationValidationResult Validate(LauncherConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(configuration);

        var issues = new List<ConfigurationValidationIssue>();

        ValidateIdentities(configuration, issues);
        ValidateUxProfiles(configuration, issues);
        ValidateDisplayTargets(configuration, issues);
        ValidateHardwareTargets(configuration, issues);
        ValidateInstances(configuration, issues);
        ValidateBindings(configuration, issues);
        ValidateLaunchReadiness(configuration, issues);

        var hasErrors = issues.Exists(i => i.Severity == ValidationSeverity.Error);
        var isLaunchable = !hasErrors
            && configuration.Instances.Any(i => i.IsEnabled)
            && configuration.Instances.Where(i => i.IsEnabled).All(IsInstanceLaunchReady);

        return new ConfigurationValidationResult(
            IsEditableValid: !hasErrors,
            IsLaunchable: isLaunchable,
            Issues: issues);
    }

    private static void ValidateIdentities(
        LauncherConfiguration configuration,
        List<ConfigurationValidationIssue> issues)
    {
        if (string.IsNullOrWhiteSpace(configuration.Id.Value))
        {
            issues.Add(Error("CFG_ID_EMPTY", "Configuration identity is empty."));
        }

        if (string.IsNullOrWhiteSpace(configuration.DisplayName))
        {
            issues.Add(Error("CFG_NAME_EMPTY", "Configuration display name is empty."));
        }

        if (configuration.SchemaVersion <= 0)
        {
            issues.Add(Error("CFG_SCHEMA_INVALID", "Configuration schema version must be positive."));
        }
    }

    private static void ValidateUxProfiles(
        LauncherConfiguration configuration,
        List<ConfigurationValidationIssue> issues)
    {
        var ids = new HashSet<string>(StringComparer.Ordinal);
        foreach (var profile in configuration.UxProfiles)
        {
            if (string.IsNullOrWhiteSpace(profile.Id.Value) || !ids.Add(profile.Id.Value))
            {
                issues.Add(Error("UX_ID_DUP", "UX profile identity must be unique and non-empty.", profile.Id.Value));
            }

            if (string.IsNullOrWhiteSpace(profile.Name))
            {
                issues.Add(Error("UX_NAME_EMPTY", "UX profile name is empty.", profile.Id.Value));
            }
        }

        if (configuration.UxProfiles.All(p => p.Id != configuration.ActiveUxProfileId))
        {
            issues.Add(Error(
                "UX_ACTIVE_MISSING",
                "Active UX profile is not present in the catalogue.",
                configuration.ActiveUxProfileId.Value));
        }
    }

    private static void ValidateDisplayTargets(
        LauncherConfiguration configuration,
        List<ConfigurationValidationIssue> issues)
    {
        var ids = new HashSet<string>(StringComparer.Ordinal);
        foreach (var target in configuration.DisplayTargets)
        {
            if (string.IsNullOrWhiteSpace(target.Id.Value) || !ids.Add(target.Id.Value))
            {
                issues.Add(Error("DSP_ID_DUP", "Display target identity must be unique and non-empty.", target.Id.Value));
            }

            if (string.IsNullOrWhiteSpace(target.DisplayName))
            {
                issues.Add(Error("DSP_NAME_EMPTY", "Display target name is empty.", target.Id.Value));
            }

            if (target.AppliedGeometry is { } geometry)
            {
                ValidateCalibration(geometry, target.Id.Value, issues);
            }
        }
    }

    private static void ValidateHardwareTargets(
        LauncherConfiguration configuration,
        List<ConfigurationValidationIssue> issues)
    {
        var ids = new HashSet<string>(StringComparer.Ordinal);
        foreach (var target in configuration.HardwareTargets)
        {
            if (string.IsNullOrWhiteSpace(target.Id.Value) || !ids.Add(target.Id.Value))
            {
                issues.Add(Error("HW_ID_DUP", "Hardware target identity must be unique and non-empty.", target.Id.Value));
            }

            if (string.IsNullOrWhiteSpace(target.DisplayName))
            {
                issues.Add(Error("HW_NAME_EMPTY", "Hardware target name is empty.", target.Id.Value));
            }
        }
    }

    private static void ValidateInstances(
        LauncherConfiguration configuration,
        List<ConfigurationValidationIssue> issues)
    {
        var ids = new HashSet<string>(StringComparer.Ordinal);
        var displayIds = configuration.DisplayTargets.Select(t => t.Id).ToHashSet();
        var hardwareIds = configuration.HardwareTargets.Select(t => t.Id).ToHashSet();
        var uxIds = configuration.UxProfiles.Select(p => p.Id).ToHashSet();

        foreach (var instance in configuration.Instances)
        {
            if (string.IsNullOrWhiteSpace(instance.Id.Value) || !ids.Add(instance.Id.Value))
            {
                issues.Add(Error("MFD_ID_DUP", "MFD instance identity must be unique and non-empty.", instance.Id.Value));
            }

            if (string.IsNullOrWhiteSpace(instance.DisplayName))
            {
                issues.Add(Error("MFD_NAME_EMPTY", "MFD instance name is empty.", instance.Id.Value));
            }

            ValidateCalibration(instance.Calibration, instance.Id.Value, issues);

            if (instance.InitialDestination is null
                || string.IsNullOrWhiteSpace(instance.InitialDestination.Key))
            {
                issues.Add(Error("MFD_DEST_INVALID", "Initial destination key is required.", instance.Id.Value));
            }

            if (instance.DisplayTargetId is { } displayId && !displayIds.Contains(displayId))
            {
                issues.Add(Error(
                    "MFD_DISPLAY_MISSING",
                    "Instance references a display target that does not exist.",
                    instance.Id.Value));
            }

            if (instance.HardwareTargetId is { } hardwareId && !hardwareIds.Contains(hardwareId))
            {
                issues.Add(Error(
                    "MFD_HARDWARE_MISSING",
                    "Instance references a hardware target that does not exist.",
                    instance.Id.Value));
            }

            if (instance.UxProfileOverrideId is { } overrideId && !uxIds.Contains(overrideId))
            {
                issues.Add(Error(
                    "MFD_UX_MISSING",
                    "Instance references a UX profile that does not exist.",
                    instance.Id.Value));
            }

            if (instance.IsEnabled && !IsInstanceLaunchReady(instance))
            {
                issues.Add(Warning(
                    "MFD_INCOMPLETE",
                    "Enabled instance is incomplete and not launchable.",
                    instance.Id.Value));
            }
        }
    }

    private static void ValidateBindings(
        LauncherConfiguration configuration,
        List<ConfigurationValidationIssue> issues)
    {
        var ids = new HashSet<string>(StringComparer.Ordinal);
        var functionKeys = new HashSet<string>(StringComparer.Ordinal);
        var commandKeys = new HashSet<string>(StringComparer.Ordinal);

        foreach (var binding in configuration.FunctionBindings)
        {
            if (string.IsNullOrWhiteSpace(binding.Id.Value) || !ids.Add(binding.Id.Value))
            {
                issues.Add(Error("BIND_ID_DUP", "Function binding identity must be unique and non-empty.", binding.Id.Value));
            }

            if (string.IsNullOrWhiteSpace(binding.FunctionId) || string.IsNullOrWhiteSpace(binding.PhysicalCommandId))
            {
                issues.Add(Error("BIND_EMPTY", "Function binding requires function and physical command ids.", binding.Id.Value));
                continue;
            }

            if (!functionKeys.Add(binding.FunctionId))
            {
                issues.Add(Error(
                    "BIND_FUNCTION_CONFLICT",
                    $"Function '{binding.FunctionId}' is mapped more than once.",
                    binding.Id.Value));
            }

            if (!commandKeys.Add(binding.PhysicalCommandId))
            {
                issues.Add(Warning(
                    "BIND_COMMAND_SHARED",
                    $"Physical command '{binding.PhysicalCommandId}' is mapped more than once.",
                    binding.Id.Value));
            }
        }
    }

    private static void ValidateLaunchReadiness(
        LauncherConfiguration configuration,
        List<ConfigurationValidationIssue> issues)
    {
        if (!configuration.Instances.Any(i => i.IsEnabled))
        {
            issues.Add(Warning("LAUNCH_NO_INSTANCE", "No enabled MFD instance — configuration is not launchable."));
        }
    }

    private static void ValidateCalibration(
        D1CalibrationConfiguration calibration,
        string targetId,
        List<ConfigurationValidationIssue> issues)
    {
        if (calibration.Width <= 0 || calibration.Height <= 0)
        {
            issues.Add(Error("CAL_SIZE_INVALID", "Calibration width and height must be positive.", targetId));
        }

        if (calibration.State == CalibrationState.Nominal && !calibration.MatchesNominalGeometry)
        {
            issues.Add(Warning(
                "CAL_NOMINAL_MISMATCH",
                "Calibration marked Nominal but geometry differs from doctrine defaults.",
                targetId));
        }
    }

    private static bool IsInstanceLaunchReady(MfdInstanceConfiguration instance) =>
        instance.IsEnabled
        && instance.DisplayTargetId is not null
        && instance.HardwareTargetId is not null
        && instance.Calibration.Width > 0
        && instance.Calibration.Height > 0
        && !string.IsNullOrWhiteSpace(instance.InitialDestination.Key);

    private static ConfigurationValidationIssue Error(string code, string message, string? targetId = null) =>
        new(ValidationSeverity.Error, code, message, targetId);

    private static ConfigurationValidationIssue Warning(string code, string message, string? targetId = null) =>
        new(ValidationSeverity.Warning, code, message, targetId);
}
