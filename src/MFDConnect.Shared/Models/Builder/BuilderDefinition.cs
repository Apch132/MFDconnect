namespace MFDConnect.Shared.Models.Builder;

/// <summary>
/// Root Builder document describing the Runtime MFD experience.
/// Not a graphical editor model — declarative composition only.
/// Schema / document version is independent of <see cref="MFDConnect.Shared.ProductInfo.Version"/>.
/// </summary>
public sealed record BuilderDefinition(
    BuilderDefinitionId Id,
    string DisplayName,
    int SchemaVersion,
    BuilderPageId RootPageId,
    IReadOnlyList<BuilderPageDefinition> Pages,
    IReadOnlyList<BuilderActionDefinition> Actions,
    IReadOnlyDictionary<string, string>? Metadata = null)
{
    /// <summary>Current domain / persistence document version (not the product version).</summary>
    public const int CurrentSchemaVersion = 1;

    public IReadOnlyDictionary<string, string> EffectiveMetadata =>
        Metadata ?? new Dictionary<string, string>(StringComparer.Ordinal);
}
