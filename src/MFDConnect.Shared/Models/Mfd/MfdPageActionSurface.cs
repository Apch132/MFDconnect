namespace MFDConnect.Shared.Models.Mfd;

/// <summary>Actions a page publishes for contextual OSB binding.</summary>
public sealed record MfdPageActionSurface(
    MfdPageKey Page,
    IReadOnlyList<MfdPageAction> Actions)
{
    public void EnsureHardwareFree()
    {
        foreach (var action in Actions)
        {
            action.EnsureHardwareFree();
        }
    }
}
