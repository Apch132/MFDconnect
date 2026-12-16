using MFDConnect.Shared.Models.Keymap;

namespace MFDConnect.Shared.Models.Layout;

/// <summary>
/// Logical bezel zone for future UI rendering.
/// Does not drive Runtime HID resolution — projection uses assignments only.
/// </summary>
public sealed record MfdLayoutZoneDefinition(
    MfdLayoutZoneId Id,
    MfdLayoutZoneKind Kind,
    string DisplayName,
    IReadOnlyList<PhysicalInputId> PhysicalInputIds,
    int Order = 0)
{
    public IReadOnlyList<PhysicalInputId> EffectivePhysicalInputIds =>
        PhysicalInputIds ?? Array.Empty<PhysicalInputId>();
}
