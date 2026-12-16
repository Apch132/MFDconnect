using MFDConnect.Shared.Models.Keymap;

namespace MFDConnect.Shared.Models.Layout;

/// <summary>
/// Official user configuration source for the MFD bezel (013.5+).
/// The Runtime still consumes a projected <see cref="KeymapDefinition"/> —
/// this document is what the Launcher edits and persists.
/// Schema / document version is independent of <see cref="MFDConnect.Shared.ProductInfo.Version"/>.
/// </summary>
public sealed record MfdLayoutDefinition(
    MfdLayoutDefinitionId Id,
    string DisplayName,
    int SchemaVersion,
    IReadOnlyList<PhysicalInputDescriptor> PhysicalInputs,
    IReadOnlyList<MfdLayoutNavigationSlot> NavigationSlots,
    IReadOnlyList<MfdLayoutPageAssignment> PageAssignments,
    IReadOnlyList<MfdLayoutFunctionAssignment> FunctionAssignments,
    IReadOnlyList<MfdLayoutZoneDefinition>? Zones = null,
    IReadOnlyDictionary<string, string>? Metadata = null)
{
    /// <summary>Current domain / persistence document version (not the product version).</summary>
    public const int CurrentSchemaVersion = 1;

    public IReadOnlyList<MfdLayoutZoneDefinition> EffectiveZones =>
        Zones ?? Array.Empty<MfdLayoutZoneDefinition>();

    public IReadOnlyDictionary<string, string> EffectiveMetadata =>
        Metadata ?? new Dictionary<string, string>(StringComparer.Ordinal);

    public int AssignmentCount =>
        NavigationSlots.Count + PageAssignments.Count + FunctionAssignments.Count;
}
