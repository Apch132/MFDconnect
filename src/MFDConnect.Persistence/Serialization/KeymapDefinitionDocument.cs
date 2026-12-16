using System.Text.Json.Serialization;

namespace MFDConnect.Persistence.Serialization;

/// <summary>
/// Versioned on-disk Keymap document. Not consumed by Runtime — mapped to domain models in the store.
/// </summary>
internal sealed class KeymapDefinitionDocument
{
    [JsonPropertyName("schemaVersion")]
    public int SchemaVersion { get; set; }

    [JsonPropertyName("definitionId")]
    public string DefinitionId { get; set; } = "";

    [JsonPropertyName("displayName")]
    public string DisplayName { get; set; } = "";

    [JsonPropertyName("activeProfileId")]
    public string ActiveProfileId { get; set; } = "";

    [JsonPropertyName("profiles")]
    public List<KeymapProfileDocument> Profiles { get; set; } = [];

    [JsonPropertyName("physicalInputs")]
    public List<PhysicalInputDocument> PhysicalInputs { get; set; } = [];

    [JsonPropertyName("metadata")]
    public Dictionary<string, string>? Metadata { get; set; }

    [JsonPropertyName("writtenAtUtc")]
    public DateTimeOffset? WrittenAtUtc { get; set; }
}

internal sealed class KeymapProfileDocument
{
    [JsonPropertyName("id")]
    public string Id { get; set; } = "";

    [JsonPropertyName("name")]
    public string Name { get; set; } = "";

    [JsonPropertyName("schemaVersion")]
    public int SchemaVersion { get; set; }

    [JsonPropertyName("displayName")]
    public string? DisplayName { get; set; }

    [JsonPropertyName("createdAtUtc")]
    public DateTimeOffset? CreatedAtUtc { get; set; }

    [JsonPropertyName("updatedAtUtc")]
    public DateTimeOffset? UpdatedAtUtc { get; set; }

    [JsonPropertyName("bindings")]
    public List<KeymapBindingDocument> Bindings { get; set; } = [];

    [JsonPropertyName("metadata")]
    public Dictionary<string, string>? Metadata { get; set; }
}

internal sealed class KeymapBindingDocument
{
    [JsonPropertyName("id")]
    public string Id { get; set; } = "";

    [JsonPropertyName("physicalInputId")]
    public string PhysicalInputId { get; set; } = "";

    [JsonPropertyName("inputKind")]
    public string InputKind { get; set; } = "";

    [JsonPropertyName("functionId")]
    public string FunctionId { get; set; } = "";

    [JsonPropertyName("context")]
    public KeymapBindingContextDocument? Context { get; set; }

    [JsonPropertyName("isEnabled")]
    public bool IsEnabled { get; set; } = true;

    [JsonPropertyName("priority")]
    public int Priority { get; set; }

    [JsonPropertyName("origin")]
    public string Origin { get; set; } = "";

    [JsonPropertyName("parameters")]
    public Dictionary<string, string>? Parameters { get; set; }
}

internal sealed class KeymapBindingContextDocument
{
    [JsonPropertyName("pageId")]
    public string? PageId { get; set; }

    [JsonPropertyName("subPageId")]
    public string? SubPageId { get; set; }
}

internal sealed class PhysicalInputDocument
{
    [JsonPropertyName("id")]
    public string Id { get; set; } = "";

    [JsonPropertyName("kind")]
    public string Kind { get; set; } = "";

    [JsonPropertyName("displayName")]
    public string DisplayName { get; set; } = "";

    [JsonPropertyName("bezelIndex")]
    public int? BezelIndex { get; set; }

    [JsonPropertyName("metadata")]
    public Dictionary<string, string>? Metadata { get; set; }
}
