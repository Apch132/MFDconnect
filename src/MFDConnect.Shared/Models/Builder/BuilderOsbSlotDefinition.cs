namespace MFDConnect.Shared.Models.Builder;

/// <summary>
/// Softkey title + action binding for one bezel edge index (1–9).
/// Physical HID mapping belongs to Keymap Builder (013), not here.
/// </summary>
public sealed record BuilderOsbSlotDefinition(
    BuilderOsbSlotId Id,
    BuilderOsbEdge Edge,
    int Index,
    string Title,
    BuilderActionId? ActionId = null,
    bool IsEnabled = true,
    BuilderVisibilityCondition? Visibility = null)
{
    public BuilderVisibilityCondition EffectiveVisibility =>
        Visibility ?? BuilderVisibilityCondition.Always;
}
