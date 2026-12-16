using MFDConnect.Shared.Contracts;
using MFDConnect.Shared.Models.Builder;

namespace MFDConnect.Core.Builder;

/// <summary>In-memory Builder source — default V1 catalogue (tests / embedded fallback path).</summary>
public sealed class InMemoryBuilderDefinitionSource : IBuilderDefinitionSource
{
    private readonly Func<BuilderDefinition> _factory;

    public InMemoryBuilderDefinitionSource(Func<BuilderDefinition>? factory = null)
    {
        _factory = factory ?? DefaultBuilderDefinitionFactory.Create;
    }

    public BuilderDefinition Load() => _factory();
}
