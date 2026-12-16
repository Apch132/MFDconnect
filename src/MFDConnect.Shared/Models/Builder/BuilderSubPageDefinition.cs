namespace MFDConnect.Shared.Models.Builder;

/// <summary>Sub-page surface under a parent Builder page.</summary>
public sealed record BuilderSubPageDefinition(
    BuilderSubPageId Id,
    BuilderPageId ParentPageId,
    string Title,
    string ShortLabel,
    int Order = 0,
    bool IsEnabled = true,
    BuilderVisibilityCondition? Visibility = null,
    IReadOnlyList<BuilderContentZoneDefinition>? ContentZones = null,
    IReadOnlyList<BuilderWidgetDefinition>? Widgets = null,
    IReadOnlyList<BuilderOsbSlotDefinition>? OsbSlots = null)
{
    public BuilderVisibilityCondition EffectiveVisibility =>
        Visibility ?? BuilderVisibilityCondition.Always;

    public IReadOnlyList<BuilderContentZoneDefinition> EffectiveContentZones =>
        ContentZones ?? Array.Empty<BuilderContentZoneDefinition>();

    public IReadOnlyList<BuilderWidgetDefinition> EffectiveWidgets =>
        Widgets ?? Array.Empty<BuilderWidgetDefinition>();

    public IReadOnlyList<BuilderOsbSlotDefinition> EffectiveOsbSlots =>
        OsbSlots ?? Array.Empty<BuilderOsbSlotDefinition>();
}
