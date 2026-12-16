using MFDConnect.Shared.Models.Mfd;

namespace MFDConnect.Shared.Models.Builder;

/// <summary>
/// Declarative MFD page composition. Optional <see cref="RuntimePageKey"/> bridges to the
/// existing provisional page enum during migration — Runtime must still consume Builder ids.
/// </summary>
public sealed record BuilderPageDefinition(
    BuilderPageId Id,
    string Title,
    string ShortLabel,
    int Order = 0,
    bool IsEnabled = true,
    bool IsEntrypoint = false,
    MfdPageFamily Family = MfdPageFamily.Action,
    MfdPageKey? RuntimePageKey = null,
    BuilderSubPageId? DefaultSubPageId = null,
    BuilderVisibilityCondition? Visibility = null,
    IReadOnlyList<BuilderSubPageDefinition>? SubPages = null,
    IReadOnlyList<BuilderContentZoneDefinition>? ContentZones = null,
    IReadOnlyList<BuilderWidgetDefinition>? Widgets = null,
    IReadOnlyList<BuilderOsbSlotDefinition>? OsbSlots = null)
{
    public BuilderVisibilityCondition EffectiveVisibility =>
        Visibility ?? BuilderVisibilityCondition.Always;

    public IReadOnlyList<BuilderSubPageDefinition> EffectiveSubPages =>
        SubPages ?? Array.Empty<BuilderSubPageDefinition>();

    public IReadOnlyList<BuilderContentZoneDefinition> EffectiveContentZones =>
        ContentZones ?? Array.Empty<BuilderContentZoneDefinition>();

    public IReadOnlyList<BuilderWidgetDefinition> EffectiveWidgets =>
        Widgets ?? Array.Empty<BuilderWidgetDefinition>();

    public IReadOnlyList<BuilderOsbSlotDefinition> EffectiveOsbSlots =>
        OsbSlots ?? Array.Empty<BuilderOsbSlotDefinition>();
}
