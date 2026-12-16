namespace MFDConnect.Shared.Contracts;

/// <summary>
/// Per-instance registration of operational <see cref="IMfdNavigationService"/> endpoints.
/// UI registers on workspace load; Core bridge dispatches OSB actions here.
/// </summary>
public interface IMfdNavigationEndpointRegistry
{
    void Register(string instanceId, IMfdNavigationService navigation);

    void Unregister(string instanceId, IMfdNavigationService navigation);

    bool TryGet(string instanceId, out IMfdNavigationService navigation);

    IReadOnlyList<string> RegisteredInstanceIds { get; }
}
