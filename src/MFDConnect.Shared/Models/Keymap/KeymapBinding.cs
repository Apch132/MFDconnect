namespace MFDConnect.Shared.Models.Keymap;

/// <summary>
/// Single Keymap rule: physical input → Builder FunctionId.
/// Never references a page component or UI control directly.
/// </summary>
public sealed record KeymapBinding(
    KeymapBindingId Id,
    PhysicalInputId PhysicalInputId,
    PhysicalInputKind InputKind,
    string FunctionId,
    KeymapBindingContext Context,
    bool IsEnabled = true,
    int Priority = 0,
    KeymapBindingOrigin Origin = KeymapBindingOrigin.Default,
    IReadOnlyDictionary<string, string>? Parameters = null)
{
    public IReadOnlyDictionary<string, string> EffectiveParameters =>
        Parameters ?? new Dictionary<string, string>(StringComparer.Ordinal);

    /// <summary>Composite key for duplicate detection within a profile.</summary>
    public string ConflictKey =>
        $"{PhysicalInputId.Value}|{Context.StableKey}|{Priority}".ToLowerInvariant();
}
