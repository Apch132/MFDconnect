using MFDConnect.Shared.Contracts;
using MFDConnect.Shared.Models.Session;

namespace MFDConnect.Core.Session;

/// <summary>
/// Placeholder shared-resource bag used while MFD windows are created before telemetry start.
/// Keeps window creation independent of SimConnect / provider state.
/// </summary>
public sealed class BootstrapSessionSharedResources : ISessionSharedResources
{
    public BootstrapSessionSharedResources(IReadOnlyList<string> resourceKeys)
    {
        ResourceKeys = resourceKeys ?? throw new ArgumentNullException(nameof(resourceKeys));
    }

    public string Label => "Bootstrap (windows-first)";

    public bool IsReady => true;

    public IReadOnlyList<string> ResourceKeys { get; }

    public SessionSharedResourcesSnapshot ToSnapshot() =>
        new(Label, IsReady, ResourceKeys);

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;
}
