using MFDConnect.Shared.Models.Builder;
using MFDConnect.Shared.Models.Mfd;

namespace MFDConnect.Core.Builder;

internal static class HudFlirBindings
{
    // Upgrade the in-memory page descriptor only. Never write a device profile.
    internal static BuilderDefinition Upgrade(BuilderDefinition source)
    {
        var hud = source.Pages.FirstOrDefault(p => p.RuntimePageKey == MfdPageKey.Hud);
        if (hud == null || source.Actions.Any(a => a.FunctionId == MfdNavigationFunctionIds.HudFlir ||
                                                   a.Id.Value == "action.hud.flir")) return source;
        var defaults = DefaultBuilderDefinitionFactory.Create();
        var action = defaults.Actions.Single(a => a.FunctionId == MfdNavigationFunctionIds.HudFlir);
        var slot = defaults.Pages.Single(p => p.RuntimePageKey == MfdPageKey.Hud)
            .EffectiveOsbSlots.Single(s => s.ActionId == action.Id);
        var slots = hud.EffectiveOsbSlots.ToList();
        if (slots.Any(s => s.Id == slot.Id || (s.Edge == slot.Edge && s.Index == slot.Index)))
        {
            slot = (from edge in new[] { BuilderOsbEdge.Bottom, BuilderOsbEdge.Right, BuilderOsbEdge.Left, BuilderOsbEdge.Top }
                    from index in Enumerable.Range(1, 9)
                    where !slots.Any(s => s.Edge == edge && s.Index == index)
                    select slot with { Id = new($"slot.hud.flir.{index}"), Edge = edge, Index = index })
                   .FirstOrDefault(candidate => slots.All(s => s.Id != candidate.Id));
        }
        if (slot != null) slots.Add(slot);
        return source with
        {
            Actions = source.Actions.Append(action).ToArray(),
            Pages = source.Pages.Select(p => p == hud ? p with { OsbSlots = slots } : p).ToArray()
        };
    }
}
