using MFDConnect.Core.Navigation;
using MFDConnect.Shared.Models.LayoutBuilder;
using MFDConnect.Shared.Models.Mfd;
using MFDConnect.Shared.Contracts;
using MFDConnect.Shared.Models.Keymap;

namespace MFDConnect.Core.Keymap;

/// <summary>
/// Resolves physical input → Builder FunctionId.
/// Does not invoke pages, UI components, or Hardware SDK types.
/// </summary>
public sealed class KeymapResolver : IKeymapResolver
{
    private readonly IKeymapRuntimeService? _runtime;

    public KeymapResolver(IKeymapRuntimeService? runtime = null)
    {
        _runtime = runtime;
    }

    public KeymapResolutionResult Resolve(
        PhysicalInputId physicalInputId,
        string? activePageId = null,
        string? activeSubPageId = null)
    {
        if (_runtime is null || !_runtime.IsLoaded)
        {
            return KeymapResolutionResult.Invalid(
                physicalInputId,
                "Keymap runtime is not loaded.");
        }

        return Resolve(_runtime.Definition, physicalInputId, activePageId, activeSubPageId);
    }

    public KeymapResolutionResult Resolve(
        KeymapDefinition definition,
        PhysicalInputId physicalInputId,
        string? activePageId = null,
        string? activeSubPageId = null)
    {
        ArgumentNullException.ThrowIfNull(definition);

        if (physicalInputId.IsEmpty)
        {
            return KeymapResolutionResult.Invalid(physicalInputId, "Physical input id is empty.");
        }

        if (!definition.TryGetActiveProfile(out var profile))
        {
            return KeymapResolutionResult.Invalid(
                physicalInputId,
                $"Active profile '{definition.ActiveProfileId}' was not found.");
        }

        static int Specificity(KeymapBinding b) =>
            b.Context.IsGlobal ? 0 : string.IsNullOrWhiteSpace(b.Context.SubPageId) ? 1 : 2;

        IEnumerable<KeymapBinding> bindings = profile.Bindings;
        // Project a scoped override as a normal candidate. Dedicated controls stay global.
        if (activePageId?.StartsWith(MfdOsbRoutes.CivilPrefix,StringComparison.Ordinal) == true
            && Enum.TryParse<MfdPageKey>(activePageId[MfdOsbRoutes.CivilPrefix.Length..], out var key)
            && CarrierAceHidLayout.TryGetHidIndex(physicalInputId) is int hid
            && CarrierAceHidLayout.IsPeripheralOsb(hid)
            && !profile.Bindings.Any(b => b.Context.IsGlobal && b.PhysicalInputId.Equals(physicalInputId)))
        {
            var slot = MfdOsbRoutes.Assignment(activePageId,activeSubPageId,hid);
            var command = profile.EffectiveMetadata.GetValueOrDefault(slot)
                ?? MfdOsbRoutes.CivilChoices(key).FirstOrDefault(c => c.Hid == hid)?.Function;
            if (command != null && definition.PhysicalInputs.FirstOrDefault(p => p.Id.Equals(physicalInputId)) is { } input)
                bindings = bindings.Append(new KeymapBinding(new KeymapBindingId("layout-" + slot),
                    physicalInputId,input.Kind,command,new KeymapBindingContext(PageId:activePageId,
                        SubPageId:activeSubPageId), Origin:KeymapBindingOrigin.UserProfile));
        }

        var candidates = bindings
            .Where(b => b.PhysicalInputId.Equals(physicalInputId))
            .Where(b => b.Context.Matches(activePageId, activeSubPageId))
            .OrderByDescending(Specificity)
            .ThenByDescending(b => b.Priority)
            .ThenBy(b => b.Id.Value, StringComparer.OrdinalIgnoreCase)
            .ToList();

        if (candidates.Count == 0)
        {
            return KeymapResolutionResult.Unbound(physicalInputId);
        }

        // Same priority + same specificity → conflict
        var best = candidates[0];
        var ties = candidates
            .Where(c => Specificity(c) == Specificity(best) && c.Priority == best.Priority)
            .ToList();

        if (ties.Count > 1)
        {
            return KeymapResolutionResult.Conflict(
                physicalInputId,
                $"Conflicting bindings at priority {best.Priority} for '{physicalInputId}'.");
        }

        if (!best.IsEnabled)
        {
            return KeymapResolutionResult.Disabled(physicalInputId, best.Id);
        }

        // Preserve page-wide legacy MAP bindings in other menus, but let a scoped
        // move retire the old physical key in this menu only (including its flag).
        if (activePageId == "page.map" && activeSubPageId is not null &&
            best.Context.SubPageId is null && best.FunctionId.StartsWith("mfd.map.", StringComparison.Ordinal)
            && profile.Bindings.Any(b => b.IsEnabled && b.Context.SubPageId == activeSubPageId
                && b.Context.Matches(activePageId, activeSubPageId) && b.FunctionId == best.FunctionId))
            return KeymapResolutionResult.Unbound(physicalInputId);

        var usedFallback = best.Origin is KeymapBindingOrigin.Fallback or KeymapBindingOrigin.Migration;
        return KeymapResolutionResult.Resolved(
            physicalInputId,
            best.FunctionId,
            best.Id,
            best.Origin,
            best.Priority,
            usedFallback) with { MatchedSubPageId = best.Context.SubPageId };
    }
}
