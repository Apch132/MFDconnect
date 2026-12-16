using MFDConnect.Shared.Contracts;
using MFDConnect.Shared.Models.Configuration;
using MFDConnect.Shared.Models.Display;

namespace MFDConnect.Core.Display;

/// <summary>
/// Deterministic, conservative display-target resolution.
/// Does not mutate configuration or create windows.
/// </summary>
public sealed class DisplayTargetResolver : IDisplayTargetResolver
{
    public ResolvedDisplayTarget Resolve(
        DisplayTargetConfiguration target,
        IReadOnlyList<DisplayInfo> observedDisplays,
        IReadOnlyList<DisplayTargetConfiguration> allTargets)
    {
        ArgumentNullException.ThrowIfNull(target);
        ArgumentNullException.ThrowIfNull(observedDisplays);
        ArgumentNullException.ThrowIfNull(allTargets);

        var warnings = new List<string>();
        var available = observedDisplays.Where(d => d.IsAvailable).ToList();

        var duplicateExternal = allTargets
            .Where(t => t.Id != target.Id
                && !string.IsNullOrWhiteSpace(t.ExternalId)
                && string.Equals(t.ExternalId, target.ExternalId, StringComparison.OrdinalIgnoreCase))
            .ToList();
        if (duplicateExternal.Count > 0)
        {
            warnings.Add("Multiple display targets share the same persisted identity.");
        }

        // 1. Persisted stable identity
        if (!string.IsNullOrWhiteSpace(target.ExternalId))
        {
            var byId = available
                .Where(d => string.Equals(d.Id, target.ExternalId, StringComparison.OrdinalIgnoreCase))
                .ToList();

            if (byId.Count == 1)
            {
                return Success(
                    target,
                    byId[0],
                    target.AssociationMode == AssociationMode.Manual
                        ? DisplayResolutionMethod.ManualAssociation
                        : DisplayResolutionMethod.PersistedIdentity,
                    target.AssociationMode == AssociationMode.Manual ? "high-manual" : "high-persisted",
                    warnings,
                    allowManualMove: target.AssociationMode == AssociationMode.Manual
                        || byId[0].Classification == D1Classification.Generic);
            }

            if (byId.Count == 0)
            {
                warnings.Add("Previously associated display identity is absent.");
            }
        }

        // 2. Manual Windows display number (explicit user intent)
        if (target.AssociationMode == AssociationMode.Manual
            && target.WindowsDisplayNumber is int manualNumber)
        {
            var byNumber = available.Where(d => d.WindowsDisplayNumber == manualNumber).ToList();
            if (byNumber.Count == 1)
            {
                return Success(
                    target,
                    byNumber[0],
                    DisplayResolutionMethod.WindowsDisplayNumber,
                    "medium-manual-number",
                    warnings,
                    allowManualMove: true);
            }

            if (byNumber.Count == 0)
            {
                warnings.Add($"Windows display number {manualNumber} not found among observed displays.");
            }
            else
            {
                warnings.Add($"Windows display number {manualNumber} is ambiguous.");
            }
        }

        // 3. Automatic — confirmed unique (none expected without EDID; kept for completeness)
        if (target.AssociationMode is AssociationMode.Automatic or AssociationMode.Unresolved)
        {
            var confirmed = available.Where(d => d.Classification == D1Classification.Confirmed).ToList();
            if (confirmed.Count == 1)
            {
                return Success(
                    target,
                    confirmed[0],
                    DisplayResolutionMethod.ConfirmedD1,
                    "high-confirmed",
                    warnings,
                    allowManualMove: false);
            }

            if (confirmed.Count > 1)
            {
                warnings.Add("Multiple confirmed D1 displays — no automatic association.");
            }

            // 4. Automatic — unique probable
            var probable = available.Where(d => d.Classification == D1Classification.Probable).ToList();
            if (probable.Count == 1)
            {
                return Success(
                    target,
                    probable[0],
                    DisplayResolutionMethod.UniqueProbableD1,
                    "medium-probable",
                    warnings,
                    allowManualMove: false);
            }

            if (probable.Count > 1)
            {
                warnings.Add("Multiple probable D1 displays — no automatic association.");
            }
        }

        if (available.Count == 0)
        {
            warnings.Add("No compatible display is available.");
        }

        return new ResolvedDisplayTarget(
            TargetId: target.Id,
            ObservedDisplay: null,
            Method: DisplayResolutionMethod.Unresolved,
            Confidence: "none",
            Bounds: null,
            DpiScaleX: 1.0,
            DpiScaleY: 1.0,
            Placement: null,
            Warnings: warnings,
            Error: "Display target could not be resolved.");
    }

    public IReadOnlyList<ResolvedDisplayTarget> ResolveAll(
        LauncherConfiguration configuration,
        IReadOnlyList<DisplayInfo> observedDisplays)
    {
        ArgumentNullException.ThrowIfNull(configuration);
        ArgumentNullException.ThrowIfNull(observedDisplays);

        var results = configuration.DisplayTargets
            .Select(t => Resolve(t, observedDisplays, configuration.DisplayTargets))
            .ToList();

        var claimed = results
            .Where(r => r.IsResolved)
            .GroupBy(r => r.ObservedDisplay!.Id, StringComparer.OrdinalIgnoreCase)
            .Where(g => g.Count() > 1)
            .ToList();

        if (claimed.Count == 0)
        {
            return results;
        }

        return results.Select(r =>
        {
            if (r.ObservedDisplay is null)
            {
                return r;
            }

            if (claimed.Any(g => string.Equals(g.Key, r.ObservedDisplay.Id, StringComparison.OrdinalIgnoreCase)))
            {
                var warnings = r.Warnings.Append("Two or more instances target the same display.").ToList();
                return r with { Warnings = warnings };
            }

            return r;
        }).ToList();
    }

    private static ResolvedDisplayTarget Success(
        DisplayTargetConfiguration target,
        DisplayInfo display,
        DisplayResolutionMethod method,
        string confidence,
        List<string> warnings,
        bool allowManualMove)
    {
        var placement = WindowPlacementProposal.ForDisplay(display.Bounds, allowManualMove);
        if (placement.GeometryMismatch)
        {
            warnings.Add(
                $"Display bounds {display.BoundsWidth}×{display.BoundsHeight} differ from nominal D1 768×1024 — window still covers full monitor bounds; viewport stays calibrated.");
        }

        return new ResolvedDisplayTarget(
            TargetId: target.Id,
            ObservedDisplay: display,
            Method: method,
            Confidence: confidence,
            Bounds: display.Bounds,
            DpiScaleX: display.DpiScaleX,
            DpiScaleY: display.DpiScaleY,
            Placement: placement,
            Warnings: warnings,
            Error: null);
    }
}
