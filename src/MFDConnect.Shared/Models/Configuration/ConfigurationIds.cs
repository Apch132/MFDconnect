namespace MFDConnect.Shared.Models.Configuration;

/// <summary>Stable identity for a launcher configuration aggregate.</summary>
public readonly record struct ConfigurationId(string Value)
{
    public static ConfigurationId CreateNew() => new(Guid.NewGuid().ToString("N"));

    public override string ToString() => Value;
}

/// <summary>Stable identity for an MFD instance configuration.</summary>
public readonly record struct MfdInstanceId(string Value)
{
    public static MfdInstanceId CreateNew() => new(Guid.NewGuid().ToString("N"));

    public override string ToString() => Value;
}

/// <summary>Stable identity for a display target configuration.</summary>
public readonly record struct DisplayTargetId(string Value)
{
    public static DisplayTargetId CreateNew() => new(Guid.NewGuid().ToString("N"));

    public override string ToString() => Value;
}

/// <summary>Stable identity for a hardware target configuration.</summary>
public readonly record struct HardwareTargetId(string Value)
{
    public static HardwareTargetId CreateNew() => new(Guid.NewGuid().ToString("N"));

    public override string ToString() => Value;
}

/// <summary>Stable identity for a global UX profile configuration.</summary>
public readonly record struct UxProfileId(string Value)
{
    public static UxProfileId CreateNew() => new(Guid.NewGuid().ToString("N"));

    public override string ToString() => Value;
}

/// <summary>Stable identity for a function → physical command binding.</summary>
public readonly record struct FunctionBindingId(string Value)
{
    public static FunctionBindingId CreateNew() => new(Guid.NewGuid().ToString("N"));

    public override string ToString() => Value;
}
