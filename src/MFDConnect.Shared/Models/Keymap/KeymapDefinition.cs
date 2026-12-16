namespace MFDConnect.Shared.Models.Keymap;

/// <summary>
/// Root Keymap document — Runtime projection of physical input → Builder function associations.
/// Official user configuration source is <c>MfdLayoutDefinition</c> (013.6 freeze); this document
/// remains the Runtime contract and may still be persisted as a projected artefact.
/// Schema / document version is independent of <see cref="MFDConnect.Shared.ProductInfo.Version"/>.
/// </summary>
public sealed record KeymapDefinition(
    KeymapDefinitionId Id,
    string DisplayName,
    int SchemaVersion,
    KeymapProfileId ActiveProfileId,
    IReadOnlyList<KeymapProfile> Profiles,
    IReadOnlyList<PhysicalInputDescriptor> PhysicalInputs,
    IReadOnlyDictionary<string, string>? Metadata = null)
{
    /// <summary>Current domain / persistence document version (not the product version).</summary>
    public const int CurrentSchemaVersion = 1;

    public IReadOnlyDictionary<string, string> EffectiveMetadata =>
        Metadata ?? new Dictionary<string, string>(StringComparer.Ordinal);

    public bool TryGetActiveProfile(out KeymapProfile profile)
    {
        foreach (var candidate in Profiles)
        {
            if (candidate.Id.Equals(ActiveProfileId))
            {
                profile = candidate;
                return true;
            }
        }

        profile = null!;
        return false;
    }

    public KeymapProfile RequireActiveProfile()
    {
        if (TryGetActiveProfile(out var profile))
        {
            return profile;
        }

        throw new InvalidOperationException(
            $"Active Keymap profile '{ActiveProfileId}' was not found in definition '{Id}'.");
    }
}
