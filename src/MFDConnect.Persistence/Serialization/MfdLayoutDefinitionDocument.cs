using System.Text.Json.Serialization;

namespace MFDConnect.Persistence.Serialization;

/// <summary>
/// Versioned on-disk MFD layout document. Mapped to domain models in the store.
/// </summary>
internal sealed class MfdLayoutDefinitionDocument
{
    [JsonPropertyName("schemaVersion")]
    public int SchemaVersion { get; set; }

    [JsonPropertyName("definitionId")]
    public string DefinitionId { get; set; } = "";

    [JsonPropertyName("displayName")]
    public string DisplayName { get; set; } = "";

    [JsonPropertyName("physicalInputs")]
    public List<PhysicalInputDocument> PhysicalInputs { get; set; } = [];

    [JsonPropertyName("navigationSlots")]
    public List<MfdLayoutNavigationSlotDocument> NavigationSlots { get; set; } = [];

    [JsonPropertyName("pageAssignments")]
    public List<MfdLayoutPageAssignmentDocument> PageAssignments { get; set; } = [];

    [JsonPropertyName("functionAssignments")]
    public List<MfdLayoutFunctionAssignmentDocument> FunctionAssignments { get; set; } = [];

    [JsonPropertyName("zones")]
    public List<MfdLayoutZoneDocument> Zones { get; set; } = [];

    [JsonPropertyName("metadata")]
    public Dictionary<string, string>? Metadata { get; set; }

    [JsonPropertyName("writtenAtUtc")]
    public DateTimeOffset? WrittenAtUtc { get; set; }
}

internal sealed class MfdLayoutNavigationSlotDocument
{
    [JsonPropertyName("id")]
    public string Id { get; set; } = "";

    [JsonPropertyName("physicalInputId")]
    public string PhysicalInputId { get; set; } = "";

    [JsonPropertyName("functionId")]
    public string FunctionId { get; set; } = "";

    [JsonPropertyName("isEnabled")]
    public bool IsEnabled { get; set; } = true;

    [JsonPropertyName("priority")]
    public int Priority { get; set; }
}

internal sealed class MfdLayoutPageAssignmentDocument
{
    [JsonPropertyName("id")]
    public string Id { get; set; } = "";

    [JsonPropertyName("physicalInputId")]
    public string PhysicalInputId { get; set; } = "";

    [JsonPropertyName("pageId")]
    public string PageId { get; set; } = "";

    [JsonPropertyName("pageFunctionId")]
    public string PageFunctionId { get; set; } = "";

    [JsonPropertyName("isEnabled")]
    public bool IsEnabled { get; set; } = true;

    [JsonPropertyName("priority")]
    public int Priority { get; set; }
}

internal sealed class MfdLayoutFunctionAssignmentDocument
{
    [JsonPropertyName("id")]
    public string Id { get; set; } = "";

    [JsonPropertyName("physicalInputId")]
    public string PhysicalInputId { get; set; } = "";

    [JsonPropertyName("pageId")]
    public string PageId { get; set; } = "";

    [JsonPropertyName("functionId")]
    public string FunctionId { get; set; } = "";

    [JsonPropertyName("subPageId")]
    public string? SubPageId { get; set; }

    [JsonPropertyName("isEnabled")]
    public bool IsEnabled { get; set; } = true;

    [JsonPropertyName("priority")]
    public int Priority { get; set; }
}

internal sealed class MfdLayoutZoneDocument
{
    [JsonPropertyName("id")]
    public string Id { get; set; } = "";

    [JsonPropertyName("kind")]
    public string Kind { get; set; } = "";

    [JsonPropertyName("displayName")]
    public string DisplayName { get; set; } = "";

    [JsonPropertyName("physicalInputIds")]
    public List<string> PhysicalInputIds { get; set; } = [];

    [JsonPropertyName("order")]
    public int Order { get; set; }
}
