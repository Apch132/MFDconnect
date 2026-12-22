using MFDConnect.Shared.Contracts;
using MFDConnect.Shared.Models.Builder;
using MFDConnect.Shared.Models.Keymap;
using MFDConnect.Shared.Models.LayoutBuilder;
using MFDConnect.Shared.Models.Mfd;

namespace MFDConnect.Core.Navigation;

/// <summary>Combine the active profile with the page's actual, possibly contextual menu.</summary>
public static class MfdOsbRoutes
{
    public const string CivilPrefix = "civil.";
    public static string CivilId(MfdPageKey page) => CivilPrefix + page;
    public static string Assignment(string page, string? scope, int hid) => $"{page}/{scope}/{hid}";
    public sealed record Choice(int Hid, string Label, string Function, MfdPageKey? Target = null);

    // Default locations only. The profile always wins. Top1 / Top9 are HOME / BACK.
    public static IReadOnlyList<Choice> CivilChoices(MfdPageKey page) => page switch
    {
        MfdPageKey.Home => [
            new(1,"MAP","civil.map",MfdPageKey.Map), new(3,"FPL","civil.fpl",MfdPageKey.FlightPlan),
            new(5,"NRST","civil.wpt",MfdPageKey.Waypoints), new(7,"RADIO","civil.radio",MfdPageKey.Radios),
            new(9,"AP","civil.ap",MfdPageKey.Autopilot), new(31,"ENG","civil.engine",MfdPageKey.Engine),
            new(29,"SYS","civil.systems",MfdPageKey.Systems), new(27,"CHK","civil.checklist",MfdPageKey.Checklist),
            new(25,"RDR","civil.radar",MfdPageKey.Radar), new(12,"PiP","civil.pip"), new(14,"SVS","civil.svs"),
            new(18,"RNG −","civil.less"), new(20,"RNG +","civil.more")],
        MfdPageKey.Systems => [new(1,"ELEC","civil.elec",MfdPageKey.Electrical),
            new(3,"HYD","civil.hyd",MfdPageKey.Hydraulics), new(5,"GEAR","civil.gear",MfdPageKey.Gear),
            new(7,"FUEL","civil.fuel",MfdPageKey.Fuel)],
        MfdPageKey.Engine => [new(38,"FUEL","civil.fuel",MfdPageKey.Fuel),
            new(36,"PERF","civil.perf",MfdPageKey.Performance)],
        MfdPageKey.Performance => [new(1,"FUEL","civil.fuel",MfdPageKey.Fuel)],
        // Preserve persisted function ids and the existing WPT page key (NRST now).
        MfdPageKey.FlightPlan => [new(31,"PREV","civil.up"),new(29,"NEXT","civil.down"),
            new(25,"D→","civil.direct"),new(12,"MAP","civil.map",MfdPageKey.Map),
            new(14,"PROC","civil.proc"),new(18,"NRST","civil.wpt",MfdPageKey.Waypoints),
            new(20,"ACT LEG","civil.activate")],
        MfdPageKey.Waypoints => [new(31,"PREV","civil.up"),new(29,"NEXT","civil.down"),
            new(25,"TUNE","civil.tune"),new(12,"MAP","civil.map",MfdPageKey.Map),
            new(14,"RADIO","civil.radio",MfdPageKey.Radios),new(18,"FPL","civil.fpl",MfdPageKey.FlightPlan),
            new(20,"D→","civil.direct")],
        _ => []
    };

    public static BuilderRuntimeOsbSurface CivilSurface(IBuilderRuntimeCatalog builder, MfdPageKey key, string? scope)
    {
        var surface = key != MfdPageKey.Home && builder.TryGetOsbSurfaceByRuntimeKey(key, null, out var native)
            ? native : BuilderRuntimeOsbSurface.Empty;
        return surface with { PageId = CivilId(key), RuntimePageKey = key, SubPageId = scope };
    }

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
        BuilderRuntimeOsbView? displacedFlir = null;
        MfdBezelGeometry.Button? spare = null;
        bool civil = surface.PageId.StartsWith(CivilPrefix, StringComparison.Ordinal);
        var extras = civil ? CivilChoices(surface.RuntimePageKey!.Value) : Array.Empty<Choice>();
        foreach (var b in MfdBezelGeometry.Buttons)
        {
            var id = CarrierAceHidLayout.ToPhysicalInputId(b.Hid);
            var result = resolve(id);
            if (!civil && surface.RuntimePageKey == MfdPageKey.Hud)
            {
                var slot = surface.Slots.FirstOrDefault(s => s.Edge == b.Edge && s.Index == b.Index);
                if (slot == null && result.Status == KeymapResolutionStatus.Unbound &&
                    (spare == null || (b.Edge == BuilderOsbEdge.Bottom && spare.Edge != BuilderOsbEdge.Bottom)))
                    spare = b;
                // A custom HOME/BACK reservation takes priority. Explicitly
                // empty (unassigned) positions must remain empty.
                if (slot?.FunctionId == MfdNavigationFunctionIds.HudFlir && IsLocal(slot) && result.IsResolved &&
                    MfdContextualNavigationRules.IsGlobalNavigationFunction(result.FunctionId!))
                    displacedFlir = slot;
            }
            if (civil && result.IsResolved)
            {
                if (result.FunctionId == EmptyFunction) continue;
                if (extras.FirstOrDefault(x => x.Function == result.FunctionId) is { } extra)
                {
                    slots.Add(new($"profile.{b.Hid}", b.Edge,b.Index,extra.Label,extra.Function,extra.Label,
                        BuilderActionKind.Direct,extra.Function,null,null,true,extra.Function));
                    continue;
                }
            }
            if (result.Status == KeymapResolutionStatus.Unbound ||
                (result.IsResolved && surface.RuntimePageKey != MfdPageKey.Home &&
                 MfdModuleNavigationRules.IsModuleOpenFunction(result.FunctionId!)))
            {
                // ENGINE uses only the owner's resolved assignments. An empty OSB stays empty.
                if (surface.RuntimePageKey == MfdPageKey.Home || (!civil && surface.RuntimePageKey == MfdPageKey.Engine)) continue;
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

        if (displacedFlir != null && spare != null && !claimed.Contains(HudActionIds.Flir))
            local.Add(displacedFlir with { Edge = spare.Edge, Index = spare.Index });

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

            // The HUD descriptor can move in an existing custom layout.
            // Never replace a different action at its default location.
            bySlot.TryGetValue((slot.Edge, slot.Index), out var action);
            if (surface.RuntimePageKey == MfdPageKey.Hud)
            {
                if (slot.FunctionId == MfdNavigationFunctionIds.HudFlir)
                    action = actions.FirstOrDefault(a => a.ActionId == HudActionIds.Flir);
                else if (action?.ActionId == HudActionIds.Flir)
                    return slot;
            }
            if (action == null)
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
