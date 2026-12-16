using MFDConnect.Shared.Models.Keymap;
using MFDConnect.Shared.Models.Layout;

namespace MFDConnect.Persistence.Serialization;

/// <summary>
/// Persistence schema gate for MFD layout documents.
/// </summary>
internal static class MfdLayoutDefinitionSchema
{
    public const int CurrentSchemaVersion = MfdLayoutDefinition.CurrentSchemaVersion;

    public static bool IsSupported(int schemaVersion) =>
        schemaVersion == CurrentSchemaVersion;

    public static MfdLayoutDefinitionDocument PrepareForRead(MfdLayoutDefinitionDocument document)
    {
        ArgumentNullException.ThrowIfNull(document);

        document.PhysicalInputs ??= [];
        document.NavigationSlots ??= [];
        document.PageAssignments ??= [];
        document.FunctionAssignments ??= [];
        document.Zones ??= [];
        document.Metadata ??= new Dictionary<string, string>(StringComparer.Ordinal);

        foreach (var input in document.PhysicalInputs)
        {
            input.Metadata ??= new Dictionary<string, string>(StringComparer.Ordinal);
        }

        foreach (var zone in document.Zones)
        {
            zone.PhysicalInputIds ??= [];
        }

        return document;
    }
}

/// <summary>Maps persistence DTOs ↔ domain layout models.</summary>
internal static class MfdLayoutDefinitionDocumentMapper
{
    public static MfdLayoutDefinition ToModel(MfdLayoutDefinitionDocument document)
    {
        ArgumentNullException.ThrowIfNull(document);

        if (string.IsNullOrWhiteSpace(document.DefinitionId))
        {
            throw new InvalidOperationException("MFD layout definitionId is missing.");
        }

        IReadOnlyDictionary<string, string>? metadata = null;
        if (document.Metadata is { Count: > 0 })
        {
            metadata = document.Metadata
                .OrderBy(kv => kv.Key, StringComparer.Ordinal)
                .ToDictionary(kv => kv.Key, kv => kv.Value, StringComparer.Ordinal);
        }

        return new MfdLayoutDefinition(
            Id: new MfdLayoutDefinitionId(document.DefinitionId),
            DisplayName: document.DisplayName ?? string.Empty,
            SchemaVersion: document.SchemaVersion,
            PhysicalInputs: document.PhysicalInputs.Select(ToPhysicalInput).ToArray(),
            NavigationSlots: document.NavigationSlots.Select(ToNavigation).ToArray(),
            PageAssignments: document.PageAssignments.Select(ToPage).ToArray(),
            FunctionAssignments: document.FunctionAssignments.Select(ToFunction).ToArray(),
            Zones: document.Zones.Select(ToZone).ToArray(),
            Metadata: metadata);
    }

    public static MfdLayoutDefinitionDocument ToDocument(
        MfdLayoutDefinition definition,
        DateTimeOffset? writtenAtUtc = null)
    {
        ArgumentNullException.ThrowIfNull(definition);

        return new MfdLayoutDefinitionDocument
        {
            SchemaVersion = definition.SchemaVersion,
            DefinitionId = definition.Id.Value,
            DisplayName = definition.DisplayName,
            PhysicalInputs = definition.PhysicalInputs
                .OrderBy(p => p.Id.Value, StringComparer.OrdinalIgnoreCase)
                .Select(ToPhysicalInputDocument)
                .ToList(),
            NavigationSlots = definition.NavigationSlots
                .OrderBy(n => n.Id.Value, StringComparer.Ordinal)
                .Select(ToNavigationDocument)
                .ToList(),
            PageAssignments = definition.PageAssignments
                .OrderBy(p => p.Id.Value, StringComparer.Ordinal)
                .Select(ToPageDocument)
                .ToList(),
            FunctionAssignments = definition.FunctionAssignments
                .OrderBy(f => f.Id.Value, StringComparer.Ordinal)
                .Select(ToFunctionDocument)
                .ToList(),
            Zones = definition.EffectiveZones
                .OrderBy(z => z.Order)
                .ThenBy(z => z.Id.Value, StringComparer.Ordinal)
                .Select(ToZoneDocument)
                .ToList(),
            Metadata = definition.EffectiveMetadata.Count == 0
                ? null
                : definition.EffectiveMetadata
                    .OrderBy(kv => kv.Key, StringComparer.Ordinal)
                    .ToDictionary(kv => kv.Key, kv => kv.Value, StringComparer.Ordinal),
            WrittenAtUtc = writtenAtUtc ?? DateTimeOffset.UtcNow,
        };
    }

    private static PhysicalInputDescriptor ToPhysicalInput(PhysicalInputDocument document)
    {
        if (string.IsNullOrWhiteSpace(document.Id))
        {
            throw new InvalidOperationException("Physical input id is missing.");
        }

        if (!Enum.TryParse<PhysicalInputKind>(document.Kind, ignoreCase: true, out var kind))
        {
            throw new InvalidOperationException($"Unknown physical input kind '{document.Kind}'.");
        }

        IReadOnlyDictionary<string, string>? metadata = null;
        if (document.Metadata is { Count: > 0 })
        {
            metadata = document.Metadata
                .OrderBy(kv => kv.Key, StringComparer.Ordinal)
                .ToDictionary(kv => kv.Key, kv => kv.Value, StringComparer.Ordinal);
        }

        return new PhysicalInputDescriptor(
            new PhysicalInputId(document.Id),
            kind,
            document.DisplayName ?? string.Empty,
            document.BezelIndex,
            metadata);
    }

    private static PhysicalInputDocument ToPhysicalInputDocument(PhysicalInputDescriptor input) =>
        new()
        {
            Id = input.Id.Value,
            Kind = input.Kind.ToString(),
            DisplayName = input.DisplayName,
            BezelIndex = input.BezelIndex,
            Metadata = input.EffectiveMetadata.Count == 0
                ? null
                : input.EffectiveMetadata
                    .OrderBy(kv => kv.Key, StringComparer.Ordinal)
                    .ToDictionary(kv => kv.Key, kv => kv.Value, StringComparer.Ordinal),
        };

    private static MfdLayoutNavigationSlot ToNavigation(MfdLayoutNavigationSlotDocument document) =>
        new(
            new MfdLayoutSlotId(document.Id),
            new PhysicalInputId(document.PhysicalInputId),
            document.FunctionId,
            document.IsEnabled,
            document.Priority);

    private static MfdLayoutNavigationSlotDocument ToNavigationDocument(MfdLayoutNavigationSlot slot) =>
        new()
        {
            Id = slot.Id.Value,
            PhysicalInputId = slot.PhysicalInputId.Value,
            FunctionId = slot.FunctionId,
            IsEnabled = slot.IsEnabled,
            Priority = slot.Priority,
        };

    private static MfdLayoutPageAssignment ToPage(MfdLayoutPageAssignmentDocument document) =>
        new(
            new MfdLayoutSlotId(document.Id),
            new PhysicalInputId(document.PhysicalInputId),
            document.PageId,
            document.PageFunctionId,
            document.IsEnabled,
            document.Priority);

    private static MfdLayoutPageAssignmentDocument ToPageDocument(MfdLayoutPageAssignment assignment) =>
        new()
        {
            Id = assignment.Id.Value,
            PhysicalInputId = assignment.PhysicalInputId.Value,
            PageId = assignment.PageId,
            PageFunctionId = assignment.PageFunctionId,
            IsEnabled = assignment.IsEnabled,
            Priority = assignment.Priority,
        };

    private static MfdLayoutFunctionAssignment ToFunction(MfdLayoutFunctionAssignmentDocument document) =>
        new(
            new MfdLayoutSlotId(document.Id),
            new PhysicalInputId(document.PhysicalInputId),
            document.PageId,
            document.FunctionId,
            document.SubPageId,
            document.IsEnabled,
            document.Priority);

    private static MfdLayoutFunctionAssignmentDocument ToFunctionDocument(MfdLayoutFunctionAssignment assignment) =>
        new()
        {
            Id = assignment.Id.Value,
            PhysicalInputId = assignment.PhysicalInputId.Value,
            PageId = assignment.PageId,
            FunctionId = assignment.FunctionId,
            SubPageId = assignment.SubPageId,
            IsEnabled = assignment.IsEnabled,
            Priority = assignment.Priority,
        };

    private static MfdLayoutZoneDefinition ToZone(MfdLayoutZoneDocument document)
    {
        if (!Enum.TryParse<MfdLayoutZoneKind>(document.Kind, ignoreCase: true, out var kind))
        {
            throw new InvalidOperationException($"Unknown layout zone kind '{document.Kind}'.");
        }

        return new MfdLayoutZoneDefinition(
            new MfdLayoutZoneId(document.Id),
            kind,
            document.DisplayName ?? string.Empty,
            document.PhysicalInputIds.Select(id => new PhysicalInputId(id)).ToArray(),
            document.Order);
    }

    private static MfdLayoutZoneDocument ToZoneDocument(MfdLayoutZoneDefinition zone) =>
        new()
        {
            Id = zone.Id.Value,
            Kind = zone.Kind.ToString(),
            DisplayName = zone.DisplayName,
            PhysicalInputIds = zone.EffectivePhysicalInputIds.Select(id => id.Value).ToList(),
            Order = zone.Order,
        };
}
