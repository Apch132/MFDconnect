namespace MFDConnect.Shared.Models.Keymap;

/// <summary>Stable identity for a Keymap definition document.</summary>
public readonly record struct KeymapDefinitionId(string Value)
{
    public static KeymapDefinitionId CreateNew() => new(Guid.NewGuid().ToString("N"));

    public override string ToString() => Value;
}

/// <summary>Stable identity for a Keymap profile.</summary>
public readonly record struct KeymapProfileId(string Value)
{
    public static KeymapProfileId CreateNew() => new(Guid.NewGuid().ToString("N"));

    public override string ToString() => Value;
}

/// <summary>Stable identity for a single Keymap binding rule.</summary>
public readonly record struct KeymapBindingId(string Value)
{
    public static KeymapBindingId CreateNew() => new(Guid.NewGuid().ToString("N"));

    public override string ToString() => Value;
}

/// <summary>
/// Stable physical input identity — independent of HID enumeration order,
/// UI labels, commercial names, and dynamic list positions.
/// Must remain valid across restarts and persistence.
/// </summary>
public readonly record struct PhysicalInputId(string Value) : IEquatable<PhysicalInputId>
{
    public bool IsEmpty => string.IsNullOrWhiteSpace(Value);

    public override string ToString() => Value;

    public bool Equals(PhysicalInputId other) =>
        string.Equals(Value, other.Value, StringComparison.OrdinalIgnoreCase);

    public override int GetHashCode() =>
        StringComparer.OrdinalIgnoreCase.GetHashCode(Value ?? string.Empty);
}
