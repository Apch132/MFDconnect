using MFDConnect.Shared.Models.Builder;
using MFDConnect.Shared.Models.Mfd;
using static MFDConnect.Shared.Models.Mfd.MfdNavigationFunctionIds;

namespace MFDConnect.Core.Navigation;

// Owned by one view model. Only navigation state lives here, never aircraft samples.
public sealed class EngineSelection
{
    private static readonly string[] Ids = [Engine1, Engine2, Engine3, Engine4];
    public int Count { get; private set; }
    public int Index { get; private set; }
    public bool Systems { get; private set; }
    private int _generation;
    private PropulsionFamily _family;
    public void Observe(int generation, PropulsionFamily family, int count)
    {
        Count = count is >= 1 and <= 4 ? count : 0;
        if (_generation != generation || family != _family || Count == 0)
        {
            Index = 0;
            Systems = false;
        }
        if (Index >= Count) Index = 0;
        _generation = generation;
        _family = family;
    }
    public bool Invoke(string id)
    {
        if (Count == 0) return false;
        if (id == EngineSystems) { Systems = !Systems; return true; }
        if (id == "engine.return-main" && Systems) { Systems = false; return true; }
        int index = Array.IndexOf(Ids, id);
        if ((uint)index >= Count) return false;
        Index = index;
        return true;
    }
    public IReadOnlyList<MfdContextualPageAction> Actions()
    {
        List<MfdContextualPageAction> actions = [];
        for (int i = 0; i < Count; i++) actions.Add(new(Ids[i], $"ENG{i + 1}", BuilderOsbEdge.Left, 1 + i * 2));
        if (Count > 0) actions.Add(new(EngineSystems, Systems ? "MAIN" : "SYS", BuilderOsbEdge.Right, 1));
        return actions;
    }
}
