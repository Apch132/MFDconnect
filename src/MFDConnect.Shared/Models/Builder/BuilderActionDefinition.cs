namespace MFDConnect.Shared.Models.Builder;

/// <summary>
/// Named action that OSB slots (and menus) may reference.
/// Function ids are applicative — never HID / CarrierAce button numbers.
/// <see cref="PageActionId"/> is the Runtime ViewModel invoke token (legacy action id).
/// </summary>
public sealed record BuilderActionDefinition(
    BuilderActionId Id,
    string Label,
    BuilderActionKind Kind,
    string? FunctionId = null,
    BuilderPageId? TargetPageId = null,
    BuilderSubPageId? TargetSubPageId = null,
    bool IsEnabled = true,
    string? PageActionId = null,
    IReadOnlyDictionary<string, string>? Parameters = null,
    BuilderVisibilityCondition? Visibility = null,
    string? StateKey = null)
{
    public IReadOnlyDictionary<string, string> EffectiveParameters =>
        Parameters ?? new Dictionary<string, string>(StringComparer.Ordinal);

    public BuilderVisibilityCondition EffectiveVisibility =>
        Visibility ?? BuilderVisibilityCondition.Always;

    public void EnsureHardwareFree()
    {
        if (LooksLikeHardwareToken(Id.Value)
            || LooksLikeHardwareToken(Label)
            || (!string.IsNullOrWhiteSpace(FunctionId) && LooksLikeHardwareToken(FunctionId))
            || (!string.IsNullOrWhiteSpace(PageActionId) && LooksLikeHardwareToken(PageActionId))
            || (!string.IsNullOrWhiteSpace(StateKey) && LooksLikeHardwareToken(StateKey)))
        {
            throw new InvalidOperationException(
                $"Builder action '{Id.Value}' must not encode physical HID / OSB button numbers.");
        }

        foreach (var pair in EffectiveParameters)
        {
            if (LooksLikeHardwareToken(pair.Key) || LooksLikeHardwareToken(pair.Value))
            {
                throw new InvalidOperationException(
                    $"Builder action '{Id.Value}' parameters must not encode physical HID / OSB button numbers.");
            }
        }
    }

    private static bool LooksLikeHardwareToken(string value) =>
        value.Contains("hid", StringComparison.OrdinalIgnoreCase)
        || value.Contains("carrierace", StringComparison.OrdinalIgnoreCase)
        || value.Contains("button.", StringComparison.OrdinalIgnoreCase)
        || value.Contains("Top1", StringComparison.OrdinalIgnoreCase)
        || value.Contains("Left1", StringComparison.OrdinalIgnoreCase)
        || value.Contains("Right1", StringComparison.OrdinalIgnoreCase);
}
