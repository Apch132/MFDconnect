using System.Text.Json.Serialization;

namespace MFDConnect.Persistence.Serialization;

/// <summary>
/// Versioned on-disk Builder document. Not consumed by Runtime — mapped to domain models in the store.
/// </summary>
internal sealed class BuilderDefinitionDocument
{
    [JsonPropertyName("documentVersion")]
    public int DocumentVersion { get; set; }

    [JsonPropertyName("builderId")]
    public string BuilderId { get; set; } = "";

    [JsonPropertyName("displayName")]
    public string DisplayName { get; set; } = "";

    [JsonPropertyName("rootPageId")]
    public string RootPageId { get; set; } = "";

    [JsonPropertyName("pages")]
    public List<BuilderPageDocument> Pages { get; set; } = [];

    [JsonPropertyName("actions")]
    public List<BuilderActionDocument> Actions { get; set; } = [];

    [JsonPropertyName("metadata")]
    public Dictionary<string, string>? Metadata { get; set; }
}

internal sealed class BuilderPageDocument
{
    [JsonPropertyName("id")]
    public string Id { get; set; } = "";

    [JsonPropertyName("title")]
    public string Title { get; set; } = "";

    [JsonPropertyName("shortLabel")]
    public string ShortLabel { get; set; } = "";

    [JsonPropertyName("order")]
    public int Order { get; set; }

    [JsonPropertyName("isEnabled")]
    public bool IsEnabled { get; set; } = true;

    [JsonPropertyName("isEntrypoint")]
    public bool IsEntrypoint { get; set; }

    [JsonPropertyName("family")]
    public string? Family { get; set; }

    [JsonPropertyName("runtimePageKey")]
    public string? RuntimePageKey { get; set; }

    [JsonPropertyName("defaultSubPageId")]
    public string? DefaultSubPageId { get; set; }

    [JsonPropertyName("visibility")]
    public BuilderVisibilityDocument? Visibility { get; set; }

    [JsonPropertyName("subPages")]
    public List<BuilderSubPageDocument>? SubPages { get; set; }

    [JsonPropertyName("zones")]
    public List<BuilderZoneDocument>? Zones { get; set; }

    [JsonPropertyName("widgets")]
    public List<BuilderWidgetDocument>? Widgets { get; set; }

    [JsonPropertyName("osbSlots")]
    public List<BuilderOsbSlotDocument>? OsbSlots { get; set; }
}

internal sealed class BuilderSubPageDocument
{
    [JsonPropertyName("id")]
    public string Id { get; set; } = "";

    [JsonPropertyName("parentPageId")]
    public string ParentPageId { get; set; } = "";

    [JsonPropertyName("title")]
    public string Title { get; set; } = "";

    [JsonPropertyName("shortLabel")]
    public string ShortLabel { get; set; } = "";

    [JsonPropertyName("order")]
    public int Order { get; set; }

    [JsonPropertyName("isEnabled")]
    public bool IsEnabled { get; set; } = true;

    [JsonPropertyName("visibility")]
    public BuilderVisibilityDocument? Visibility { get; set; }

    [JsonPropertyName("zones")]
    public List<BuilderZoneDocument>? Zones { get; set; }

    [JsonPropertyName("widgets")]
    public List<BuilderWidgetDocument>? Widgets { get; set; }

    [JsonPropertyName("osbSlots")]
    public List<BuilderOsbSlotDocument>? OsbSlots { get; set; }
}

internal sealed class BuilderActionDocument
{
    [JsonPropertyName("id")]
    public string Id { get; set; } = "";

    [JsonPropertyName("label")]
    public string Label { get; set; } = "";

    [JsonPropertyName("kind")]
    public string Kind { get; set; } = "";

    [JsonPropertyName("functionId")]
    public string? FunctionId { get; set; }

    [JsonPropertyName("targetPageId")]
    public string? TargetPageId { get; set; }

    [JsonPropertyName("targetSubPageId")]
    public string? TargetSubPageId { get; set; }

    [JsonPropertyName("isEnabled")]
    public bool IsEnabled { get; set; } = true;

    [JsonPropertyName("pageActionId")]
    public string? PageActionId { get; set; }

    [JsonPropertyName("parameters")]
    public Dictionary<string, string>? Parameters { get; set; }

    [JsonPropertyName("visibility")]
    public BuilderVisibilityDocument? Visibility { get; set; }

    [JsonPropertyName("stateKey")]
    public string? StateKey { get; set; }
}

internal sealed class BuilderZoneDocument
{
    [JsonPropertyName("id")]
    public string Id { get; set; } = "";

    [JsonPropertyName("kind")]
    public string Kind { get; set; } = "";

    [JsonPropertyName("displayName")]
    public string DisplayName { get; set; } = "";

    [JsonPropertyName("order")]
    public int Order { get; set; }

    [JsonPropertyName("isEnabled")]
    public bool IsEnabled { get; set; } = true;

    [JsonPropertyName("visibility")]
    public BuilderVisibilityDocument? Visibility { get; set; }
}

internal sealed class BuilderWidgetDocument
{
    [JsonPropertyName("id")]
    public string Id { get; set; } = "";

    [JsonPropertyName("kind")]
    public string Kind { get; set; } = "";

    [JsonPropertyName("zoneId")]
    public string ZoneId { get; set; } = "";

    [JsonPropertyName("displayName")]
    public string DisplayName { get; set; } = "";

    [JsonPropertyName("order")]
    public int Order { get; set; }

    [JsonPropertyName("isEnabled")]
    public bool IsEnabled { get; set; } = true;

    [JsonPropertyName("visibility")]
    public BuilderVisibilityDocument? Visibility { get; set; }

    [JsonPropertyName("parameters")]
    public Dictionary<string, string>? Parameters { get; set; }
}

internal sealed class BuilderOsbSlotDocument
{
    [JsonPropertyName("id")]
    public string Id { get; set; } = "";

    [JsonPropertyName("edge")]
    public string Edge { get; set; } = "";

    [JsonPropertyName("index")]
    public int Index { get; set; }

    [JsonPropertyName("title")]
    public string Title { get; set; } = "";

    [JsonPropertyName("actionId")]
    public string? ActionId { get; set; }

    [JsonPropertyName("isEnabled")]
    public bool IsEnabled { get; set; } = true;

    [JsonPropertyName("visibility")]
    public BuilderVisibilityDocument? Visibility { get; set; }
}

internal sealed class BuilderVisibilityDocument
{
    [JsonPropertyName("kind")]
    public string Kind { get; set; } = "";

    [JsonPropertyName("referenceId")]
    public string? ReferenceId { get; set; }

    [JsonPropertyName("expectedValue")]
    public string? ExpectedValue { get; set; }

    [JsonPropertyName("children")]
    public List<BuilderVisibilityDocument>? Children { get; set; }
}
