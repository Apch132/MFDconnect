using MFDConnect.Shared.Models.Builder;
using MFDConnect.Shared.Models.Mfd;

namespace MFDConnect.Persistence.Serialization;

/// <summary>
/// Maps persistence DTOs ↔ domain Builder models. Persistence types stay internal.
/// </summary>
internal static class BuilderDefinitionDocumentMapper
{
    public static BuilderDefinition ToModel(BuilderDefinitionDocument document)
    {
        ArgumentNullException.ThrowIfNull(document);

        var pages = document.Pages
            .OrderBy(p => p.Order)
            .ThenBy(p => p.Id, StringComparer.Ordinal)
            .Select(ToPage)
            .ToArray();

        var actions = document.Actions
            .OrderBy(a => a.Id, StringComparer.Ordinal)
            .Select(ToAction)
            .ToArray();

        IReadOnlyDictionary<string, string>? metadata = null;
        if (document.Metadata is { Count: > 0 })
        {
            metadata = document.Metadata
                .OrderBy(kv => kv.Key, StringComparer.Ordinal)
                .ToDictionary(kv => kv.Key, kv => kv.Value, StringComparer.Ordinal);
        }

        return new BuilderDefinition(
            Id: new BuilderDefinitionId(document.BuilderId),
            DisplayName: document.DisplayName,
            SchemaVersion: document.DocumentVersion,
            RootPageId: new BuilderPageId(document.RootPageId),
            Pages: pages,
            Actions: actions,
            Metadata: metadata);
    }

    public static BuilderDefinitionDocument ToDocument(BuilderDefinition definition)
    {
        ArgumentNullException.ThrowIfNull(definition);

        return new BuilderDefinitionDocument
        {
            DocumentVersion = definition.SchemaVersion,
            BuilderId = definition.Id.Value,
            DisplayName = definition.DisplayName,
            RootPageId = definition.RootPageId.Value,
            Pages = definition.Pages
                .OrderBy(p => p.Order)
                .ThenBy(p => p.Id.Value, StringComparer.Ordinal)
                .Select(ToPageDocument)
                .ToList(),
            Actions = definition.Actions
                .OrderBy(a => a.Id.Value, StringComparer.Ordinal)
                .Select(ToActionDocument)
                .ToList(),
            Metadata = definition.EffectiveMetadata.Count == 0
                ? null
                : definition.EffectiveMetadata
                    .OrderBy(kv => kv.Key, StringComparer.Ordinal)
                    .ToDictionary(kv => kv.Key, kv => kv.Value, StringComparer.Ordinal),
        };
    }

    private static BuilderPageDefinition ToPage(BuilderPageDocument page) =>
        new(
            Id: new BuilderPageId(page.Id),
            Title: page.Title,
            ShortLabel: page.ShortLabel,
            Order: page.Order,
            IsEnabled: page.IsEnabled,
            IsEntrypoint: page.IsEntrypoint,
            Family: ParseEnum(page.Family, MfdPageFamily.Action),
            RuntimePageKey: ParseNullableEnum<MfdPageKey>(page.RuntimePageKey),
            DefaultSubPageId: string.IsNullOrWhiteSpace(page.DefaultSubPageId)
                ? null
                : new BuilderSubPageId(page.DefaultSubPageId),
            Visibility: ToVisibility(page.Visibility),
            SubPages: page.SubPages?.Select(ToSubPage).ToArray(),
            ContentZones: page.Zones?.Select(ToZone).ToArray(),
            Widgets: page.Widgets?.Select(ToWidget).ToArray(),
            OsbSlots: page.OsbSlots?.Select(ToOsb).ToArray());

    private static BuilderPageDocument ToPageDocument(BuilderPageDefinition page) =>
        new()
        {
            Id = page.Id.Value,
            Title = page.Title,
            ShortLabel = page.ShortLabel,
            Order = page.Order,
            IsEnabled = page.IsEnabled,
            IsEntrypoint = page.IsEntrypoint,
            Family = page.Family.ToString(),
            RuntimePageKey = page.RuntimePageKey?.ToString(),
            DefaultSubPageId = page.DefaultSubPageId?.Value,
            Visibility = ToVisibilityDocument(page.Visibility),
            SubPages = page.EffectiveSubPages
                .OrderBy(s => s.Order)
                .ThenBy(s => s.Id.Value, StringComparer.Ordinal)
                .Select(ToSubPageDocument)
                .ToList(),
            Zones = page.EffectiveContentZones
                .OrderBy(z => z.Order)
                .ThenBy(z => z.Id.Value, StringComparer.Ordinal)
                .Select(ToZoneDocument)
                .ToList(),
            Widgets = page.EffectiveWidgets
                .OrderBy(w => w.Order)
                .ThenBy(w => w.Id.Value, StringComparer.Ordinal)
                .Select(ToWidgetDocument)
                .ToList(),
            OsbSlots = page.EffectiveOsbSlots
                .OrderBy(s => s.Edge)
                .ThenBy(s => s.Index)
                .Select(ToOsbDocument)
                .ToList(),
        };

    private static BuilderSubPageDefinition ToSubPage(BuilderSubPageDocument sub) =>
        new(
            Id: new BuilderSubPageId(sub.Id),
            ParentPageId: new BuilderPageId(sub.ParentPageId),
            Title: sub.Title,
            ShortLabel: sub.ShortLabel,
            Order: sub.Order,
            IsEnabled: sub.IsEnabled,
            Visibility: ToVisibility(sub.Visibility),
            ContentZones: sub.Zones?.Select(ToZone).ToArray(),
            Widgets: sub.Widgets?.Select(ToWidget).ToArray(),
            OsbSlots: sub.OsbSlots?.Select(ToOsb).ToArray());

    private static BuilderSubPageDocument ToSubPageDocument(BuilderSubPageDefinition sub) =>
        new()
        {
            Id = sub.Id.Value,
            ParentPageId = sub.ParentPageId.Value,
            Title = sub.Title,
            ShortLabel = sub.ShortLabel,
            Order = sub.Order,
            IsEnabled = sub.IsEnabled,
            Visibility = ToVisibilityDocument(sub.Visibility),
            Zones = sub.EffectiveContentZones
                .OrderBy(z => z.Order)
                .ThenBy(z => z.Id.Value, StringComparer.Ordinal)
                .Select(ToZoneDocument)
                .ToList(),
            Widgets = sub.EffectiveWidgets
                .OrderBy(w => w.Order)
                .ThenBy(w => w.Id.Value, StringComparer.Ordinal)
                .Select(ToWidgetDocument)
                .ToList(),
            OsbSlots = sub.EffectiveOsbSlots
                .OrderBy(s => s.Edge)
                .ThenBy(s => s.Index)
                .Select(ToOsbDocument)
                .ToList(),
        };

    private static BuilderActionDefinition ToAction(BuilderActionDocument action) =>
        new(
            Id: new BuilderActionId(action.Id),
            Label: action.Label,
            Kind: ParseEnum(action.Kind, BuilderActionKind.Direct),
            FunctionId: action.FunctionId,
            TargetPageId: string.IsNullOrWhiteSpace(action.TargetPageId)
                ? null
                : new BuilderPageId(action.TargetPageId),
            TargetSubPageId: string.IsNullOrWhiteSpace(action.TargetSubPageId)
                ? null
                : new BuilderSubPageId(action.TargetSubPageId),
            IsEnabled: action.IsEnabled,
            PageActionId: action.PageActionId,
            Parameters: action.Parameters,
            Visibility: ToVisibility(action.Visibility),
            StateKey: action.StateKey);

    private static BuilderActionDocument ToActionDocument(BuilderActionDefinition action) =>
        new()
        {
            Id = action.Id.Value,
            Label = action.Label,
            Kind = action.Kind.ToString(),
            FunctionId = action.FunctionId,
            TargetPageId = action.TargetPageId?.Value,
            TargetSubPageId = action.TargetSubPageId?.Value,
            IsEnabled = action.IsEnabled,
            PageActionId = action.PageActionId,
            Parameters = action.EffectiveParameters.Count == 0
                ? null
                : action.EffectiveParameters
                    .OrderBy(kv => kv.Key, StringComparer.Ordinal)
                    .ToDictionary(kv => kv.Key, kv => kv.Value, StringComparer.Ordinal),
            Visibility = ToVisibilityDocument(action.Visibility),
            StateKey = action.StateKey,
        };

    private static BuilderContentZoneDefinition ToZone(BuilderZoneDocument zone) =>
        new(
            Id: new BuilderContentZoneId(zone.Id),
            Kind: ParseEnum(zone.Kind, BuilderContentZoneKind.Main),
            DisplayName: zone.DisplayName,
            Order: zone.Order,
            IsEnabled: zone.IsEnabled,
            Visibility: ToVisibility(zone.Visibility));

    private static BuilderZoneDocument ToZoneDocument(BuilderContentZoneDefinition zone) =>
        new()
        {
            Id = zone.Id.Value,
            Kind = zone.Kind.ToString(),
            DisplayName = zone.DisplayName,
            Order = zone.Order,
            IsEnabled = zone.IsEnabled,
            Visibility = ToVisibilityDocument(zone.Visibility),
        };

    private static BuilderWidgetDefinition ToWidget(BuilderWidgetDocument widget) =>
        new(
            Id: new BuilderWidgetId(widget.Id),
            Kind: ParseEnum(widget.Kind, BuilderWidgetKind.Unknown),
            ZoneId: new BuilderContentZoneId(widget.ZoneId),
            DisplayName: widget.DisplayName,
            Order: widget.Order,
            IsEnabled: widget.IsEnabled,
            Visibility: ToVisibility(widget.Visibility),
            Parameters: widget.Parameters);

    private static BuilderWidgetDocument ToWidgetDocument(BuilderWidgetDefinition widget) =>
        new()
        {
            Id = widget.Id.Value,
            Kind = widget.Kind.ToString(),
            ZoneId = widget.ZoneId.Value,
            DisplayName = widget.DisplayName,
            Order = widget.Order,
            IsEnabled = widget.IsEnabled,
            Visibility = ToVisibilityDocument(widget.Visibility),
            Parameters = widget.EffectiveParameters.Count == 0
                ? null
                : widget.EffectiveParameters
                    .OrderBy(kv => kv.Key, StringComparer.Ordinal)
                    .ToDictionary(kv => kv.Key, kv => kv.Value, StringComparer.Ordinal),
        };

    private static BuilderOsbSlotDefinition ToOsb(BuilderOsbSlotDocument slot) =>
        new(
            Id: new BuilderOsbSlotId(slot.Id),
            Edge: ParseEnum(slot.Edge, BuilderOsbEdge.Left),
            Index: slot.Index,
            Title: slot.Title,
            ActionId: string.IsNullOrWhiteSpace(slot.ActionId)
                ? null
                : new BuilderActionId(slot.ActionId),
            IsEnabled: slot.IsEnabled,
            Visibility: ToVisibility(slot.Visibility));

    private static BuilderOsbSlotDocument ToOsbDocument(BuilderOsbSlotDefinition slot) =>
        new()
        {
            Id = slot.Id.Value,
            Edge = slot.Edge.ToString(),
            Index = slot.Index,
            Title = slot.Title,
            ActionId = slot.ActionId?.Value,
            IsEnabled = slot.IsEnabled,
            Visibility = ToVisibilityDocument(slot.Visibility),
        };

    private static BuilderVisibilityCondition? ToVisibility(BuilderVisibilityDocument? document)
    {
        if (document is null || string.IsNullOrWhiteSpace(document.Kind))
        {
            return null;
        }

        var kind = ParseEnum(document.Kind, BuilderVisibilityKind.Always);
        if (kind == BuilderVisibilityKind.Always
            && document.ReferenceId is null
            && document.ExpectedValue is null
            && (document.Children is null || document.Children.Count == 0))
        {
            return null;
        }

        return new BuilderVisibilityCondition(
            kind,
            document.ReferenceId,
            document.ExpectedValue,
            document.Children?.Select(ToVisibility).Where(c => c is not null).Cast<BuilderVisibilityCondition>().ToArray());
    }

    private static BuilderVisibilityDocument? ToVisibilityDocument(BuilderVisibilityCondition? condition)
    {
        if (condition is null || condition.Kind == BuilderVisibilityKind.Always)
        {
            return null;
        }

        return new BuilderVisibilityDocument
        {
            Kind = condition.Kind.ToString(),
            ReferenceId = condition.ReferenceId,
            ExpectedValue = condition.ExpectedValue,
            Children = condition.Children?
                .Select(ToVisibilityDocument)
                .Where(c => c is not null)
                .Cast<BuilderVisibilityDocument>()
                .ToList(),
        };
    }

    private static TEnum ParseEnum<TEnum>(string? value, TEnum fallback)
        where TEnum : struct, Enum
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return fallback;
        }

        return Enum.TryParse(value, ignoreCase: true, out TEnum parsed) ? parsed : fallback;
    }

    private static TEnum? ParseNullableEnum<TEnum>(string? value)
        where TEnum : struct, Enum
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return null;
        }

        return Enum.TryParse(value, ignoreCase: true, out TEnum parsed) ? parsed : null;
    }
}
