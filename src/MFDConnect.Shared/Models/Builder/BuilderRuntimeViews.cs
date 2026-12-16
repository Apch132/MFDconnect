using MFDConnect.Shared.Models.Builder;
using MFDConnect.Shared.Models.Mfd;

namespace MFDConnect.Shared.Models.Builder;

/// <summary>Runtime projection of a named Builder action (navigation / local / contextual).</summary>
public sealed record BuilderRuntimeActionView(
    string ActionId,
    string Label,
    BuilderActionKind Kind,
    string? FunctionId,
    string? TargetPageId,
    string? TargetSubPageId,
    bool IsEnabled,
    string? PageActionId = null,
    IReadOnlyDictionary<string, string>? Parameters = null,
    BuilderVisibilityKind VisibilityKind = BuilderVisibilityKind.Always,
    bool IsVisible = true,
    string? StateKey = null)
{
    public IReadOnlyDictionary<string, string> EffectiveParameters =>
        Parameters ?? new Dictionary<string, string>(StringComparer.Ordinal);
}

/// <summary>Runtime projection of one OSB softkey from Builder definitions only.</summary>
public sealed record BuilderRuntimeOsbView(
    string SlotId,
    BuilderOsbEdge Edge,
    int Index,
    string Title,
    string? ActionId,
    string? ActionLabel,
    BuilderActionKind? ActionKind,
    string? FunctionId,
    string? TargetPageId,
    string? TargetSubPageId,
    bool IsEnabled,
    string? PageActionId = null,
    IReadOnlyDictionary<string, string>? Parameters = null,
    BuilderVisibilityKind VisibilityKind = BuilderVisibilityKind.Always,
    bool IsVisible = true,
    bool IsAvailable = true,
    string? StateKey = null)
{
    public IReadOnlyDictionary<string, string> EffectiveParameters =>
        Parameters ?? new Dictionary<string, string>(StringComparer.Ordinal);
}

/// <summary>Runtime projection of a content zone.</summary>
public sealed record BuilderRuntimeZoneView(
    string ZoneId,
    BuilderContentZoneKind Kind,
    string DisplayName,
    int Order,
    bool IsEnabled);

/// <summary>Runtime projection of a widget placement.</summary>
public sealed record BuilderRuntimeWidgetView(
    string WidgetId,
    BuilderWidgetKind Kind,
    string ZoneId,
    string DisplayName,
    int Order,
    bool IsEnabled,
    IReadOnlyDictionary<string, string> Parameters);

/// <summary>Runtime projection of a sub-page.</summary>
public sealed record BuilderRuntimeSubPageView(
    string SubPageId,
    string ParentPageId,
    string Title,
    string ShortLabel,
    int Order,
    bool IsEnabled,
    IReadOnlyList<BuilderRuntimeZoneView> Zones,
    IReadOnlyList<BuilderRuntimeWidgetView> Widgets,
    IReadOnlyList<BuilderRuntimeOsbView> OsbSlots);

/// <summary>
/// Runtime page view projected exclusively from <see cref="BuilderDefinition"/>.
/// </summary>
public sealed record BuilderRuntimePageView(
    string PageId,
    string Title,
    string ShortLabel,
    int Order,
    bool IsEnabled,
    bool IsEntrypoint,
    MfdPageFamily Family,
    MfdPageKey? RuntimePageKey,
    string? DefaultSubPageId,
    IReadOnlyList<BuilderRuntimeSubPageView> SubPages,
    IReadOnlyList<BuilderRuntimeZoneView> Zones,
    IReadOnlyList<BuilderRuntimeWidgetView> Widgets,
    IReadOnlyList<BuilderRuntimeOsbView> OsbSlots);

/// <summary>
/// Immutable Runtime OSB surface destined exclusively for UI consumption (012.3).
/// Carries labels · actions · visibility · availability · states · resolved parameters.
/// </summary>
public sealed record BuilderRuntimeOsbSurface(
    string PageId,
    string? SubPageId,
    string Title,
    string ShortLabel,
    MfdPageFamily Family,
    MfdPageKey? RuntimePageKey,
    bool IsFullyProjected,
    IReadOnlyList<BuilderRuntimeOsbView> Slots,
    IReadOnlyList<BuilderRuntimeActionView> Actions)
{
    public static BuilderRuntimeOsbSurface Empty { get; } = new(
        PageId: string.Empty,
        SubPageId: null,
        Title: string.Empty,
        ShortLabel: string.Empty,
        Family: MfdPageFamily.Action,
        RuntimePageKey: null,
        IsFullyProjected: false,
        Slots: Array.Empty<BuilderRuntimeOsbView>(),
        Actions: Array.Empty<BuilderRuntimeActionView>());

    /// <summary>Deterministic chrome hint built only from projected OSB slots (no legacy catalogue).</summary>
    public string FormatChromeHint()
    {
        if (Slots.Count == 0)
        {
            return "OSB —";
        }

        static string EdgeToken(BuilderOsbEdge edge) => edge switch
        {
            BuilderOsbEdge.Left => "L",
            BuilderOsbEdge.Right => "R",
            BuilderOsbEdge.Top => "T",
            BuilderOsbEdge.Bottom => "B",
            _ => "?",
        };

        var parts = Slots
            .Where(s => s.IsVisible)
            .OrderBy(s => s.Edge)
            .ThenBy(s => s.Index)
            .Select(s =>
            {
                var label = string.IsNullOrWhiteSpace(s.ActionLabel) ? s.Title : s.ActionLabel!;
                var avail = s.IsAvailable ? string.Empty : "*";
                return $"{EdgeToken(s.Edge)}{s.Index} {label}{avail}";
            });

        return "OSB " + string.Join(" · ", parts);
    }
}

/// <summary>Projection completeness counters for Builder Runtime diagnostics (012.3).</summary>
public sealed record BuilderRuntimeProjectionStats(
    int FullyProjectedPageCount,
    int HybridPageCount,
    int TemporaryGatewayCount,
    IReadOnlyList<string> FullyProjectedPageIds,
    IReadOnlyList<string> HybridPageIds);
