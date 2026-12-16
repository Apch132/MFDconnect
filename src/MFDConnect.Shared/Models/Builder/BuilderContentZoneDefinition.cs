namespace MFDConnect.Shared.Models.Builder;

/// <summary>Named content zone that widgets attach to.</summary>
public sealed record BuilderContentZoneDefinition(
    BuilderContentZoneId Id,
    BuilderContentZoneKind Kind,
    string DisplayName,
    int Order = 0,
    bool IsEnabled = true,
    BuilderVisibilityCondition? Visibility = null)
{
    public BuilderVisibilityCondition EffectiveVisibility =>
        Visibility ?? BuilderVisibilityCondition.Always;
}
