namespace MFDConnect.Shared.Models.Builder;

/// <summary>Stable identity for a Builder definition document.</summary>
public readonly record struct BuilderDefinitionId(string Value)
{
    public static BuilderDefinitionId CreateNew() => new(Guid.NewGuid().ToString("N"));

    public override string ToString() => Value;
}

/// <summary>Stable identity for a Builder page.</summary>
public readonly record struct BuilderPageId(string Value)
{
    public override string ToString() => Value;
}

/// <summary>Stable identity for a Builder sub-page.</summary>
public readonly record struct BuilderSubPageId(string Value)
{
    public override string ToString() => Value;
}

/// <summary>Stable identity for a Builder OSB slot (title + action binding).</summary>
public readonly record struct BuilderOsbSlotId(string Value)
{
    public override string ToString() => Value;
}

/// <summary>Stable identity for a Builder action (OSB / navigation target).</summary>
public readonly record struct BuilderActionId(string Value)
{
    public override string ToString() => Value;
}

/// <summary>Stable identity for a Builder content zone.</summary>
public readonly record struct BuilderContentZoneId(string Value)
{
    public override string ToString() => Value;
}

/// <summary>Stable identity for a Builder widget placement.</summary>
public readonly record struct BuilderWidgetId(string Value)
{
    public override string ToString() => Value;
}
