using MFDConnect.Shared.Contracts;
using MFDConnect.Shared.Models.Keymap;

namespace MFDConnect.Core.Keymap;

/// <summary>In-memory embedded Keymap source for tests and store-less hosts.</summary>
public sealed class InMemoryKeymapDefinitionSource : IKeymapDefinitionSource
{
    private readonly Func<KeymapDefinition> _factory;

    public InMemoryKeymapDefinitionSource(Func<KeymapDefinition>? factory = null)
    {
        _factory = factory ?? DefaultKeymapDefinitionFactory.Create;
    }

    public KeymapDefinition Load() => _factory();
}
