using MFDConnect.Shared.Models.Builder;
using MFDConnect.Shared.Models.Mfd;

namespace MFDConnect.Core.Builder;

internal static class EngineBindings
{
    // Add command descriptors in memory only. Never write physical assignments or replace custom slots.
    internal static BuilderDefinition Upgrade(BuilderDefinition source)
    {
        var old = source.Pages.FirstOrDefault(p => p.RuntimePageKey == MfdPageKey.Engine);
        if (old is null) return source;
        var defaults = DefaultBuilderDefinitionFactory.Create();
        var actions = source.Actions.ToList();
        var slots = old.EffectiveOsbSlots.Where(s => s.ActionId?.Value != "action.engine.focus").ToList();
        foreach (var s in defaults.Pages.Single(p => p.RuntimePageKey == MfdPageKey.Engine).OsbSlots!)
        {
            var a = defaults.Actions.Single(x => x.Id == s.ActionId);
            if (a.FunctionId?.StartsWith("mfd.engine.", StringComparison.Ordinal) != true) continue;
            if (!actions.Any(x => x.FunctionId == a.FunctionId || x.Id == a.Id)) actions.Add(a);
            if (slots.Any(x => x.ActionId == a.Id)) continue;
            if (!slots.Any(x => x.Id == s.Id || (x.Edge == s.Edge && x.Index == s.Index)))
            {
                slots.Add(s);
                continue;
            }
            // Logical descriptors may move. Layout owns the actual physical inputs.
            var free = (from edge in new[] { BuilderOsbEdge.Left, BuilderOsbEdge.Right }
                        from index in Enumerable.Range(1, 9)
                        where !slots.Any(x => x.Edge == edge && x.Index == index)
                        select s with { Edge = edge, Index = index, Id = new($"slot.{a.Id.Value}.{index}") })
                       .FirstOrDefault(candidate => slots.All(x => x.Id != candidate.Id));
            if (free != null) slots.Add(free);
        }
        return source with
        {
            Actions = actions,
            Pages = source.Pages.Select(p =>
            p == old ? p with { OsbSlots = slots } : p).ToArray()
        };
    }
}
