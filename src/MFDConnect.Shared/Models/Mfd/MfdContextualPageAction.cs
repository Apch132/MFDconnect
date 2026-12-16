using MFDConnect.Shared.Models.Builder;

namespace MFDConnect.Shared.Models.Mfd;

/// <summary>
/// Page-owned contextual OSB action (016.5). Declares label, bezel slot, and state —
/// never physical HID numbers. HOME/BACK remain global chrome outside this contract.
/// </summary>
public sealed record MfdContextualPageAction(
    string ActionId,
    string Label,
    BuilderOsbEdge Edge,
    int Index,
    string? StateKey = null,
    string? StateLabel = null,
    bool IsEnabled = true,
    bool IsImplemented = true)
{
    public void EnsureHardwareFree()
    {
        if (ActionId.Contains("hid", StringComparison.OrdinalIgnoreCase)
            || ActionId.Contains("carrierace", StringComparison.OrdinalIgnoreCase)
            || ActionId.Contains("button.", StringComparison.OrdinalIgnoreCase)
            || Label.Contains("Top1", StringComparison.OrdinalIgnoreCase)
            || Label.Contains("Left1", StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException(
                $"Contextual page action '{ActionId}' must not encode physical HID / OSB button numbers.");
        }
    }
}
