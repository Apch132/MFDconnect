using System.Text.Json.Serialization;

namespace MFDConnect.Persistence.Serialization;

/// <summary>
/// Versioned on-disk document for <see cref="Shared.Models.Configuration.LauncherConfiguration"/>.
/// Readable JSON; schemaVersion enables future migrations without changing callers.
/// </summary>
internal sealed class LauncherConfigurationDocument
{
    [JsonPropertyName("schemaVersion")]
    public int SchemaVersion { get; set; }

    [JsonPropertyName("configurationId")]
    public string ConfigurationId { get; set; } = "";

    [JsonPropertyName("displayName")]
    public string DisplayName { get; set; } = "";

    [JsonPropertyName("profile")]
    public ProfileDocument Profile { get; set; } = new();

    [JsonPropertyName("instances")]
    public List<InstanceDocument> Instances { get; set; } = [];

    [JsonPropertyName("displayTargets")]
    public List<DisplayTargetDocument> DisplayTargets { get; set; } = [];

    [JsonPropertyName("hardwareTargets")]
    public List<HardwareTargetDocument> HardwareTargets { get; set; } = [];

    [JsonPropertyName("bindings")]
    public List<BindingDocument> Bindings { get; set; } = [];
}

internal sealed class ProfileDocument
{
    [JsonPropertyName("activeUxProfileId")]
    public string ActiveUxProfileId { get; set; } = "";

    [JsonPropertyName("uxProfiles")]
    public List<UxProfileDocument> UxProfiles { get; set; } = [];
}

internal sealed class UxProfileDocument
{
    [JsonPropertyName("id")]
    public string Id { get; set; } = "";

    [JsonPropertyName("name")]
    public string Name { get; set; } = "";

    [JsonPropertyName("theme")]
    public string Theme { get; set; } = "";

    [JsonPropertyName("brightnessMode")]
    public string BrightnessMode { get; set; } = "";
}

internal sealed class InstanceDocument
{
    [JsonPropertyName("id")]
    public string Id { get; set; } = "";

    [JsonPropertyName("displayName")]
    public string DisplayName { get; set; } = "";

    [JsonPropertyName("displayOrder")]
    public int DisplayOrder { get; set; }

    [JsonPropertyName("isEnabled")]
    public bool IsEnabled { get; set; }

    [JsonPropertyName("displayTargetId")]
    public string? DisplayTargetId { get; set; }

    [JsonPropertyName("hardwareTargetId")]
    public string? HardwareTargetId { get; set; }

    [JsonPropertyName("calibration")]
    public CalibrationDocument Calibration { get; set; } = new();

    [JsonPropertyName("initialDestination")]
    public DestinationDocument InitialDestination { get; set; } = new();

    [JsonPropertyName("uxProfileOverrideId")]
    public string? UxProfileOverrideId { get; set; }

    [JsonPropertyName("displayMode")]
    public string? DisplayMode { get; set; }
}

internal sealed class CalibrationDocument
{
    [JsonPropertyName("offsetX")]
    public int OffsetX { get; set; }

    [JsonPropertyName("offsetY")]
    public int OffsetY { get; set; }

    [JsonPropertyName("width")]
    public int Width { get; set; }

    [JsonPropertyName("height")]
    public int Height { get; set; }

    [JsonPropertyName("safeInset")]
    public int? SafeInset { get; set; }

    [JsonPropertyName("state")]
    public string State { get; set; } = "";
}

internal sealed class DestinationDocument
{
    [JsonPropertyName("kind")]
    public string Kind { get; set; } = "";

    [JsonPropertyName("key")]
    public string Key { get; set; } = "";

    [JsonPropertyName("displayName")]
    public string? DisplayName { get; set; }
}

internal sealed class DisplayTargetDocument
{
    [JsonPropertyName("id")]
    public string Id { get; set; } = "";

    [JsonPropertyName("displayName")]
    public string DisplayName { get; set; } = "";

    [JsonPropertyName("associationMode")]
    public string AssociationMode { get; set; } = "";

    [JsonPropertyName("externalId")]
    public string? ExternalId { get; set; }

    [JsonPropertyName("windowsDisplayNumber")]
    public int? WindowsDisplayNumber { get; set; }

    [JsonPropertyName("expectedWidth")]
    public int? ExpectedWidth { get; set; }

    [JsonPropertyName("expectedHeight")]
    public int? ExpectedHeight { get; set; }

    [JsonPropertyName("appliedGeometry")]
    public CalibrationDocument? AppliedGeometry { get; set; }
}

internal sealed class HardwareTargetDocument
{
    [JsonPropertyName("id")]
    public string Id { get; set; } = "";

    [JsonPropertyName("displayName")]
    public string DisplayName { get; set; } = "";

    [JsonPropertyName("hardwareKind")]
    public string HardwareKind { get; set; } = "";

    [JsonPropertyName("associationMode")]
    public string AssociationMode { get; set; } = "";

    [JsonPropertyName("externalId")]
    public string? ExternalId { get; set; }
}

internal sealed class BindingDocument
{
    [JsonPropertyName("id")]
    public string Id { get; set; } = "";

    [JsonPropertyName("functionId")]
    public string FunctionId { get; set; } = "";

    [JsonPropertyName("physicalCommandId")]
    public string PhysicalCommandId { get; set; } = "";
}
