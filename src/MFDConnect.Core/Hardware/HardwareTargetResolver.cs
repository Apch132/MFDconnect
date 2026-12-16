using MFDConnect.Shared.Contracts;
using MFDConnect.Shared.Models.Configuration;
using MFDConnect.Shared.Models.Hardware;

namespace MFDConnect.Core.Hardware;

/// <summary>
/// Deterministic, conservative hardware-target resolution.
/// Does not mutate configuration or open HID handles.
/// </summary>
public sealed class HardwareTargetResolver : IHardwareTargetResolver
{
    public ResolvedHardwareTarget Resolve(
        HardwareTargetConfiguration target,
        IReadOnlyList<ObservedHardwareDevice> observedDevices,
        IReadOnlyList<HardwareTargetConfiguration> allTargets)
    {
        ArgumentNullException.ThrowIfNull(target);
        ArgumentNullException.ThrowIfNull(observedDevices);
        ArgumentNullException.ThrowIfNull(allTargets);

        var warnings = new List<string>();
        var present = observedDevices.Where(d => d.IsPresent).ToList();

        var duplicateExternal = allTargets
            .Where(t => t.Id != target.Id
                && !string.IsNullOrWhiteSpace(t.ExternalId)
                && string.Equals(t.ExternalId, target.ExternalId, StringComparison.OrdinalIgnoreCase))
            .ToList();
        if (duplicateExternal.Count > 0)
        {
            warnings.Add("Multiple hardware targets share the same persisted identity.");
        }

        // 1. Persisted stable identity
        if (!string.IsNullOrWhiteSpace(target.ExternalId))
        {
            var byId = present
                .Where(d => string.Equals(d.Id, target.ExternalId, StringComparison.OrdinalIgnoreCase)
                    || string.Equals(d.Identity.PersistenceKey, target.ExternalId, StringComparison.OrdinalIgnoreCase))
                .ToList();

            if (byId.Count == 1)
            {
                return Success(
                    target,
                    byId[0],
                    target.AssociationMode == AssociationMode.Manual
                        ? HardwareResolutionMethod.ManualAssociation
                        : HardwareResolutionMethod.PersistedIdentity,
                    target.AssociationMode == AssociationMode.Manual ? "high-manual" : "high-persisted",
                    warnings);
            }

            if (byId.Count == 0)
            {
                warnings.Add("Previously associated hardware identity is absent.");
            }
            else
            {
                warnings.Add("Persisted hardware identity is ambiguous.");
            }
        }

        // 2. Manual association without a unique automatic fallback
        if (target.AssociationMode == AssociationMode.Manual
            && string.IsNullOrWhiteSpace(target.ExternalId))
        {
            warnings.Add("Manual association requires a persisted device identity.");
        }

            // 3–4. Automatic — unique confirmed / unique physical MFD
        if (target.AssociationMode is AssociationMode.Automatic or AssociationMode.Unresolved)
        {
            var confirmed = present.Where(d => d.Classification == HardwareClassification.Confirmed).ToList();
            if (confirmed.Count == 1)
            {
                return Success(
                    target,
                    confirmed[0],
                    HardwareResolutionMethod.UniqueConfirmed,
                    "high-confirmed",
                    warnings);
            }

            if (confirmed.Count > 1)
            {
                warnings.Add("Multiple confirmed MFD devices — no automatic association.");
            }

            var physical = present
                .Where(d => d.Classification == HardwareClassification.PhysicalMfd)
                .ToList();
            if (physical.Count == 1)
            {
                return Success(
                    target,
                    physical[0],
                    HardwareResolutionMethod.UniqueProbable,
                    "medium-physical-mfd",
                    warnings);
            }

            if (physical.Count > 1)
            {
                warnings.Add("Multiple physical MFD devices — no automatic association.");
            }
        }

        if (present.Count == 0)
        {
            warnings.Add("No compatible hardware device is available.");
        }

        return new ResolvedHardwareTarget(
            TargetId: target.Id,
            ObservedDevice: null,
            Method: HardwareResolutionMethod.Unresolved,
            Confidence: "none",
            Capabilities: null,
            Warnings: warnings,
            Error: "Hardware target could not be resolved.");
    }

    public IReadOnlyList<ResolvedHardwareTarget> ResolveAll(
        LauncherConfiguration configuration,
        IReadOnlyList<ObservedHardwareDevice> observedDevices)
    {
        ArgumentNullException.ThrowIfNull(configuration);
        ArgumentNullException.ThrowIfNull(observedDevices);

        var results = configuration.HardwareTargets
            .Select(t => Resolve(t, observedDevices, configuration.HardwareTargets))
            .ToList();

        var claimed = results
            .Where(r => r.IsResolved)
            .GroupBy(r => r.ObservedDevice!.Id, StringComparer.OrdinalIgnoreCase)
            .Where(g => g.Count() > 1)
            .ToList();

        if (claimed.Count == 0)
        {
            return results;
        }

        return results.Select(r =>
        {
            if (r.ObservedDevice is null)
            {
                return r;
            }

            if (claimed.Any(g => string.Equals(g.Key, r.ObservedDevice.Id, StringComparison.OrdinalIgnoreCase)))
            {
                var warnings = r.Warnings.Append("Two or more instances target the same hardware device.").ToList();
                return r with
                {
                    Warnings = warnings,
                    Error = r.Error ?? "Duplicate hardware assignment.",
                    Method = HardwareResolutionMethod.Unresolved,
                    ObservedDevice = null,
                    Confidence = "none",
                };
            }

            return r;
        }).ToList();
    }

    private static ResolvedHardwareTarget Success(
        HardwareTargetConfiguration target,
        ObservedHardwareDevice device,
        HardwareResolutionMethod method,
        string confidence,
        List<string> warnings)
    {
        if (device.Capabilities.Knowledge == HardwareCapabilityKnowledge.Divergent)
        {
            warnings.Add("Observed capabilities diverge from the expected MFD profile.");
        }

        if (device.Capabilities.Knowledge == HardwareCapabilityKnowledge.Incompatible)
        {
            warnings.Add("Observed capabilities are incompatible with the expected MFD profile.");
        }

        return new ResolvedHardwareTarget(
            TargetId: target.Id,
            ObservedDevice: device,
            Method: method,
            Confidence: confidence,
            Capabilities: device.Capabilities,
            Warnings: warnings,
            Error: null);
    }
}
