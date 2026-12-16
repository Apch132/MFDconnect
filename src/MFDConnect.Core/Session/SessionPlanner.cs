using MFDConnect.Shared.Contracts;
using MFDConnect.Shared.Models.Configuration;
using MFDConnect.Shared.Models.Display;
using MFDConnect.Shared.Models.Session;

namespace MFDConnect.Core.Session;

/// <summary>
/// Builds a <see cref="SessionPlan"/> without side effects.
/// Resolves display placement for each launchable instance (PhysicalD1 or DesktopFallback).
/// </summary>
public sealed class SessionPlanner : ISessionPlanner
{
    public static readonly string SharedSimConnectKey = "simconnect-shared";
    public static readonly string SharedCataloguesKey = "catalogues-shared";
    public static readonly string SharedUxProfileKey = "ux-profile-global";

    private readonly IDisplayProvider _displayProvider;
    private readonly IDisplayTargetResolver _resolver;

    public SessionPlanner(IDisplayProvider displayProvider, IDisplayTargetResolver resolver)
    {
        _displayProvider = displayProvider ?? throw new ArgumentNullException(nameof(displayProvider));
        _resolver = resolver ?? throw new ArgumentNullException(nameof(resolver));
    }

    public SessionPlan BuildPlan(LauncherConfiguration configuration, SessionStartValidationResult validation)
    {
        ArgumentNullException.ThrowIfNull(configuration);
        ArgumentNullException.ThrowIfNull(validation);

        if (!validation.IsAllowed)
        {
            throw new InvalidOperationException("Cannot build a session plan from a denied validation result.");
        }

        var launchableIds = validation.LaunchableInstanceIds.ToHashSet();
        var profile = configuration.UxProfiles.First(p => p.Id == configuration.ActiveUxProfileId);
        var observed = _displayProvider.GetDisplays();
        var resolved = _resolver.ResolveAll(configuration, observed)
            .ToDictionary(r => r.TargetId);

        var planWarnings = validation.Warnings.ToList();
        var planned = new List<PlannedMfdInstance>();

        foreach (var instance in configuration.Instances
            .Where(i => launchableIds.Contains(i.Id))
            .OrderBy(i => i.DisplayOrder)
            .ThenBy(i => i.Id.Value, StringComparer.Ordinal))
        {
            var targetId = instance.DisplayTargetId!.Value;
            resolved.TryGetValue(targetId, out var resolution);
            var ready = resolution?.IsResolved == true;
            if (!ready)
            {
                planWarnings.Add(new ConfigurationValidationIssue(
                    ValidationSeverity.Warning,
                    "display.placement",
                    resolution?.Error ?? "Display target could not be resolved for placement.",
                    instance.Id.Value));
            }

            if (resolution is not null)
            {
                foreach (var warning in resolution.Warnings)
                {
                    planWarnings.Add(new ConfigurationValidationIssue(
                        ValidationSeverity.Warning,
                        "display.resolution",
                        warning,
                        instance.Id.Value));
                }
            }

            if (resolution is not null && resolution.Bounds is { } bounds)
            {
                var allowManual = resolution.Placement?.AllowManualMove
                    ?? instance.DisplayMode == MfdDisplayMode.DesktopFallback;
                var placement = WindowPlacementProposal
                    .ForMode(instance.DisplayMode, bounds, allowManual, instance.Calibration)
                    .WithCalibration(instance.Calibration);
                resolution = resolution with { Placement = placement };
            }
            else if (resolution is not null && resolution.Placement is not null)
            {
                resolution = resolution with
                {
                    Placement = resolution.Placement.WithCalibration(instance.Calibration),
                };
            }

            planned.Add(new PlannedMfdInstance(
                ConfigurationInstanceId: instance.Id,
                DisplayName: instance.DisplayName,
                DisplayOrder: instance.DisplayOrder,
                DisplayTargetId: targetId,
                HardwareTargetId: instance.HardwareTargetId!.Value,
                Calibration: instance.Calibration,
                InitialDestination: instance.InitialDestination,
                EffectiveUxProfileId: instance.UxProfileOverrideId ?? configuration.ActiveUxProfileId,
                ResolvedTarget: resolution,
                IsPlacementReady: ready,
                DisplayMode: instance.DisplayMode));
        }

        return new SessionPlan(
            ConfigurationId: configuration.Id,
            ActiveUxProfileId: configuration.ActiveUxProfileId,
            ActiveUxProfileName: profile.Name,
            Instances: planned,
            RequiredSharedResourceKeys:
            [
                SharedSimConnectKey,
                SharedCataloguesKey,
                SharedUxProfileKey,
            ],
            Warnings: planWarnings);
    }
}
