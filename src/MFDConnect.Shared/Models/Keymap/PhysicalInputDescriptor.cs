namespace MFDConnect.Shared.Models.Keymap;

/// <summary>
/// Declares a known physical input for the V1 target hardware catalogue.
/// Descriptors are hardware-agnostic at the Runtime boundary — concrete HID
/// parsing remains in the Hardware layer.
/// </summary>
public sealed record PhysicalInputDescriptor(
    PhysicalInputId Id,
    PhysicalInputKind Kind,
    string DisplayName,
    int? BezelIndex = null,
    IReadOnlyDictionary<string, string>? Metadata = null)
{
    public IReadOnlyDictionary<string, string> EffectiveMetadata =>
        Metadata ?? new Dictionary<string, string>(StringComparer.Ordinal);
}
