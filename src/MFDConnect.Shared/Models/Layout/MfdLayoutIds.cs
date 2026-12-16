namespace MFDConnect.Shared.Models.Layout;

/// <summary>Stable identity for an MFD layout definition document.</summary>
public readonly record struct MfdLayoutDefinitionId(string Value)
{
    public static MfdLayoutDefinitionId CreateNew() => new(Guid.NewGuid().ToString("N"));

    public override string ToString() => Value;
}

/// <summary>Stable identity for a single layout slot / assignment.</summary>
public readonly record struct MfdLayoutSlotId(string Value)
{
    public static MfdLayoutSlotId CreateNew() => new(Guid.NewGuid().ToString("N"));

    public override string ToString() => Value;
}

/// <summary>Stable identity for a layout zone (primary / secondary / navigation).</summary>
public readonly record struct MfdLayoutZoneId(string Value)
{
    public override string ToString() => Value;
}
