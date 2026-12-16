using MFDConnect.Shared.Contracts;
using MFDConnect.Shared.Models.Builder;
using MFDConnect.Shared.Models.Keymap;
using MFDConnect.Shared.Models.LayoutBuilder;
using MFDConnect.Shared.Models.Mfd;

namespace MFDConnect.Core.Navigation;

/// <summary>Combine the active profile with the page's actual, possibly contextual menu.</summary>
public static class MfdOsbRoutes
{
    public const string EmptyFunction = "mfd.osb.empty";

    public static string? Scope(MfdPageKey? page, string? activeMenu, string? builderSubPage) =>
        page == MfdPageKey.Map ? activeMenu ?? MapActionIds.Contexts.Main : builderSubPage;

    public static bool IsLocal(BuilderRuntimeOsbView slot) =>
        slot.IsVisible && slot.IsEnabled && slot.IsAvailable
        && !string.IsNullOrWhiteSpace(slot.FunctionId)
        && !MfdContextualNavigationRules.IsGlobalNavigationFunction(slot.FunctionId)
        && !MfdModuleNavigationRules.IsModuleOpenFunction(slot.FunctionId);

    public static BuilderRuntimeOsbSurface Project(
        BuilderRuntimeOsbSurface surface, IBuilderRuntimeCatalog builder,
        Func<PhysicalInputId, KeymapResolutionResult> resolve)
    {
        var slots = new List<BuilderRuntimeOsbView>();
        var local = new List<BuilderRuntimeOsbView>();
        var claimed = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var b in MfdBezelGeometry.Buttons)
        {
            var id = CarrierAceHidLayout.ToPhysicalInputId(b.Hid);
            var result = resolve(id);
            if (result.Status == KeymapResolutionStatus.Unbound ||
                (result.IsResolved && surface.RuntimePageKey != MfdPageKey.Home &&
                 MfdModuleNavigationRules.IsModuleOpenFunction(result.FunctionId!)))
            {
                // ENGINE uses only the owner's resolved assignments. An empty OSB stays empty.
                if (surface.RuntimePageKey is MfdPageKey.Home or MfdPageKey.Engine) continue;
                var fallback = surface.Slots.FirstOrDefault(s => s.Edge == b.Edge && s.Index == b.Index);
                if (fallback is not null && IsLocal(fallback)) local.Add(fallback);
                continue;
            }

            if (surface.RuntimePageKey == MfdPageKey.Map && result.IsResolved
                && result.MatchedSubPageId is { } scope && result.FunctionId!.StartsWith("mfd.map.", StringComparison.Ordinal))
            {
                var logicalId = result.FunctionId[4..];
                var choice = MapOsbMenus.Choices(scope).FirstOrDefault(a => a.ActionId == logicalId);
                if (choice is null) continue;
                claimed.Add(logicalId);
                var state = surface.Slots.FirstOrDefault(s => s.PageActionId == logicalId);
                if (state is { IsEnabled: false }) continue;
                var text = state?.ActionLabel ?? choice.Label;
                slots.Add(new($"profile.{b.Hid}", b.Edge, b.Index, text, logicalId, text,
                    BuilderActionKind.Direct, result.FunctionId, null, null, true, logicalId));
                continue;
            }

            if (!result.IsResolved || !builder.TryGetActionByFunctionId(result.FunctionId!, out var action)
                || !action.IsEnabled || !action.IsVisible) continue;

            if (surface.RuntimePageKey == MfdPageKey.Map && action.PageActionId is not null
                && surface.Slots.FirstOrDefault(s => s.Edge == b.Edge && s.Index == b.Index) is { } link
                && IsLocal(link) && MapOsbMenus.IsMenuLink(link.PageActionId))
            {
                local.Add(link);
                continue;
            }

            if (surface.RuntimePageKey == MfdPageKey.Radar &&
                surface.Slots.Any(s => s.PageActionId == action.PageActionId && !s.IsEnabled)) continue;
            var label = action.Label;
            if (action.FunctionId?.StartsWith("mfd.engine.", StringComparison.Ordinal) == true)
            {
                if (surface.RuntimePageKey != MfdPageKey.Engine) continue;
                var state = surface.Slots.FirstOrDefault(s => s.PageActionId == action.PageActionId);
                if (state is not { IsEnabled:true, IsVisible:true, IsAvailable:true }) continue;
                label = state.ActionLabel ?? action.Label;
            }
            if (action.TargetPageId is { } target)
            {
                if (!builder.TryGetPage(target, out var page) || !page.IsEnabled) continue;
                label = action.FunctionId == MfdNavigationFunctionIds.PageWeather ? "WX"
                    : page.RuntimePageKey == MfdPageKey.Engine ? "ENG" : page.ShortLabel;
            }
            slots.Add(new BuilderRuntimeOsbView($"profile.{b.Hid}", b.Edge, b.Index, label,
                action.ActionId, label, action.Kind, action.FunctionId, action.TargetPageId,
                action.TargetSubPageId, true, action.PageActionId, action.Parameters, StateKey: action.StateKey));
            if (action.PageActionId is { } logical) claimed.Add(logical);
        }

        // A moved command no longer appears at its old default position.
        slots.AddRange(local.Where(s => s.PageActionId is null || !claimed.Contains(s.PageActionId)));
        return surface with { Slots = slots };
    }

    public static BuilderRuntimeOsbSurface OverlayContextualLabels(
        BuilderRuntimeOsbSurface surface,
        IReadOnlyList<MfdContextualPageAction> actions)
    {
        if (surface.RuntimePageKey == MfdPageKey.Engine)
        {
            // Logical action identity survives changes of page, edge and profile.
            return surface with { Slots = surface.Slots.Select(slot =>
            {
                if (slot.FunctionId?.StartsWith("mfd.engine.", StringComparison.Ordinal) != true) return slot;
                var live = actions.FirstOrDefault(a => a.ActionId == slot.FunctionId);
                return slot with { IsEnabled = slot.IsEnabled && live is { IsEnabled:true },
                    ActionLabel = live?.Label ?? "", Title = live?.Label ?? "" };
            }).ToArray() };
        }
        if (actions.Count == 0)
        {
            if (surface.RuntimePageKey != MfdPageKey.Map) return surface;
            // Navigation can precede provider registration. Keep the MAIN slot tokens
            // available until the page publishes its first live menu.
            actions = MapOsbMenus.Create(MapActionIds.Contexts.Main, 0);
        }

        var bySlot = actions.ToDictionary(
            a => (a.Edge, a.Index),
            a => a,
            EqualityComparer<(BuilderOsbEdge Edge, int Index)>.Default);

        var slots = surface.Slots.Select(slot =>
        {
            if (slot.FunctionId is not null
                && MfdContextualNavigationRules.IsGlobalNavigationFunction(slot.FunctionId))
            {
                return slot;
            }

            if (!bySlot.TryGetValue((slot.Edge, slot.Index), out var action))
            {
                // Clear Builder placeholders not claimed by the active contextual set
                // so MAP sub-contexts do not leak MAIN labels onto unused slots.
                if (surface.RuntimePageKey == MfdPageKey.Map
                    && slot.Edge is BuilderOsbEdge.Left or BuilderOsbEdge.Right)
                {
                    return slot with
                    {
                        Title = string.Empty,
                        ActionLabel = string.Empty,
                        IsEnabled = false,
                        StateKey = null,
                    };
                }

                return slot;
            }

            var label = string.IsNullOrWhiteSpace(action.StateLabel)
                ? action.Label
                : $"{action.Label} {action.StateLabel}";
            return slot with
            {
                Title = label,
                ActionLabel = label,
                IsEnabled = action.IsEnabled && action.IsImplemented && slot.IsEnabled,
                StateKey = action.StateKey ?? slot.StateKey,
                PageActionId = action.ActionId,
            };
        }).ToArray();

        return surface with { Slots = slots };
    }
}
