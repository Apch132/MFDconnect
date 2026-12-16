namespace MFDConnect.Shared.Models.Session;

/// <summary>Stable identity for a runtime session (not collection order).</summary>
public readonly record struct SessionId(string Value)
{
    public static SessionId CreateNew() => new(Guid.NewGuid().ToString("N"));

    public override string ToString() => Value;
}

/// <summary>Stable identity for one MFD runtime instance.</summary>
public readonly record struct MfdRuntimeInstanceId(string Value)
{
    public static MfdRuntimeInstanceId CreateNew() => new(Guid.NewGuid().ToString("N"));

    public override string ToString() => Value;
}
