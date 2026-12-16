namespace MFDConnect.Shared.Models.Keymap;

/// <summary>
/// Named set of bindings. V1 activates a single global profile at a time.
/// </summary>
public sealed record KeymapProfile(
    KeymapProfileId Id,
    string Name,
    int SchemaVersion,
    IReadOnlyList<KeymapBinding> Bindings,
    string? DisplayName = null,
    DateTimeOffset? CreatedAtUtc = null,
    DateTimeOffset? UpdatedAtUtc = null,
    IReadOnlyDictionary<string, string>? Metadata = null)
{
    public IReadOnlyDictionary<string, string> EffectiveMetadata =>
        Metadata ?? new Dictionary<string, string>(StringComparer.Ordinal);

    public string EffectiveDisplayName =>
        string.IsNullOrWhiteSpace(DisplayName) ? Name : DisplayName;
}
