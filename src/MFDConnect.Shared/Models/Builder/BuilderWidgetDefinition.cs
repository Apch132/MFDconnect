namespace MFDConnect.Shared.Models.Builder;

/// <summary>
/// Widget placement inside a content zone. Parameters are opaque tokens for later UI modules —
/// no XAML / WinUI types here.
/// </summary>
public sealed record BuilderWidgetDefinition(
    BuilderWidgetId Id,
    BuilderWidgetKind Kind,
    BuilderContentZoneId ZoneId,
    string DisplayName,
    int Order = 0,
    bool IsEnabled = true,
    BuilderVisibilityCondition? Visibility = null,
    IReadOnlyDictionary<string, string>? Parameters = null)
{
    public BuilderVisibilityCondition EffectiveVisibility =>
        Visibility ?? BuilderVisibilityCondition.Always;

    public IReadOnlyDictionary<string, string> EffectiveParameters =>
        Parameters ?? new Dictionary<string, string>(StringComparer.Ordinal);
}
