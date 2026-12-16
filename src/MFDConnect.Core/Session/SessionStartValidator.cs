using MFDConnect.Shared.Contracts;
using MFDConnect.Shared.Models.Configuration;
using MFDConnect.Shared.Models.Session;

namespace MFDConnect.Core.Session;

/// <summary>
/// Start validation: configuration must be launchable and have at least one launchable instance.
/// </summary>
public sealed class SessionStartValidator : ISessionStartValidator
{
    public SessionStartValidationResult Validate(
        LauncherConfiguration configuration,
        ConfigurationValidationResult configurationValidation)
    {
        ArgumentNullException.ThrowIfNull(configuration);
        ArgumentNullException.ThrowIfNull(configurationValidation);

        var errors = configurationValidation.Issues
            .Where(i => i.Severity == ValidationSeverity.Error)
            .ToList();
        var warnings = configurationValidation.Issues
            .Where(i => i.Severity == ValidationSeverity.Warning)
            .ToList();

        var enabled = configuration.Instances.Where(i => i.IsEnabled).ToList();
        var disabledOrIgnored = configuration.Instances
            .Where(i => !i.IsEnabled)
            .Select(i => i.Id)
            .ToList();

        var launchable = new List<MfdInstanceId>();
        foreach (var instance in enabled)
        {
            if (IsLaunchReady(instance))
            {
                launchable.Add(instance.Id);
            }
            else
            {
                disabledOrIgnored.Add(instance.Id);
            }
        }

        if (errors.Count > 0)
        {
            return new SessionStartValidationResult(
                IsAllowed: false,
                BlockingErrors: errors,
                Warnings: warnings,
                LaunchableInstanceIds: launchable,
                IgnoredOrDisabledInstanceIds: disabledOrIgnored,
                DenialReason: "Configuration has blocking validation errors.");
        }

        if (!configurationValidation.IsLaunchable || launchable.Count == 0)
        {
            return new SessionStartValidationResult(
                IsAllowed: false,
                BlockingErrors: errors,
                Warnings: warnings,
                LaunchableInstanceIds: launchable,
                IgnoredOrDisabledInstanceIds: disabledOrIgnored,
                DenialReason: "Blocked — configuration not launchable");
        }

        return new SessionStartValidationResult(
            IsAllowed: true,
            BlockingErrors: [],
            Warnings: warnings,
            LaunchableInstanceIds: launchable,
            IgnoredOrDisabledInstanceIds: disabledOrIgnored,
            DenialReason: null);
    }

    private static bool IsLaunchReady(MfdInstanceConfiguration instance) =>
        instance.DisplayTargetId is not null
        && instance.HardwareTargetId is not null
        && instance.Calibration.Width > 0
        && instance.Calibration.Height > 0
        && !string.IsNullOrWhiteSpace(instance.InitialDestination.Key);
}
