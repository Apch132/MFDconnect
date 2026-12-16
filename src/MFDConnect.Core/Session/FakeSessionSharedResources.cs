using MFDConnect.Shared.Contracts;
using MFDConnect.Shared.Models.Session;

namespace MFDConnect.Core.Session;

/// <summary>
/// In-memory fake shared resources (SimConnect / catalogues placeholders). No SDK.
/// </summary>
public sealed class FakeSessionSharedResources : ISessionSharedResources
{
    public FakeSessionSharedResources(IReadOnlyList<string> resourceKeys, string label = "Fake shared session resources")
    {
        ResourceKeys = resourceKeys ?? throw new ArgumentNullException(nameof(resourceKeys));
        Label = label;
        IsReady = true;
    }

    public string Label { get; }

    public bool IsReady { get; }

    public IReadOnlyList<string> ResourceKeys { get; }

    public SessionSharedResourcesSnapshot ToSnapshot() =>
        new(Label, IsReady, ResourceKeys);

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;
}

/// <summary>Creates <see cref="FakeSessionSharedResources"/>. Test hooks via properties.</summary>
public sealed class FakeSessionSharedResourceFactory : ISessionSharedResourceFactory
{
    /// <summary>When set, CreateAsync throws this exception (shared-resource failure policy).</summary>
    public Exception? FailWith { get; set; }

    public TimeSpan CreationDelay { get; set; }

    public Task<ISessionSharedResources> CreateAsync(SessionPlan plan, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(plan);
        return CreateCoreAsync(plan, cancellationToken);
    }

    private async Task<ISessionSharedResources> CreateCoreAsync(SessionPlan plan, CancellationToken cancellationToken)
    {
        if (CreationDelay > TimeSpan.Zero)
        {
            await Task.Delay(CreationDelay, cancellationToken).ConfigureAwait(false);
        }

        cancellationToken.ThrowIfCancellationRequested();

        if (FailWith is not null)
        {
            throw FailWith;
        }

        return new FakeSessionSharedResources(plan.RequiredSharedResourceKeys);
    }
}
