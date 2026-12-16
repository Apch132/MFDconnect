using MFDConnect.Shared.Models.Session;

namespace MFDConnect.Shared.Contracts;

/// <summary>
/// Shared session resources (future: SimConnect, catalogues). Fake/placeholder in 004.4.
/// </summary>
public interface ISessionSharedResources : IAsyncDisposable
{
    string Label { get; }

    bool IsReady { get; }

    IReadOnlyList<string> ResourceKeys { get; }

    SessionSharedResourcesSnapshot ToSnapshot();
}

/// <summary>Creates shared resources for a planned session.</summary>
public interface ISessionSharedResourceFactory
{
    Task<ISessionSharedResources> CreateAsync(SessionPlan plan, CancellationToken cancellationToken);
}
