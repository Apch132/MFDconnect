using MFDConnect.Shared.Contracts;
using MFDConnect.Shared.Models.Session;

namespace MFDConnect.Core.Session;

/// <summary>
/// Session-owned shared resources that bind the singleton <see cref="ITelemetryProvider"/>
/// lifecycle to session Start/Stop. Does not dispose the DI-owned provider.
/// </summary>
public sealed class TelemetrySessionSharedResources : ISessionSharedResources
{
    private readonly ITelemetryProvider _telemetry;
    private int _disposed;

    public TelemetrySessionSharedResources(
        IReadOnlyList<string> resourceKeys,
        ITelemetryProvider telemetry,
        string label = "Shared telemetry session")
    {
        ResourceKeys = resourceKeys ?? throw new ArgumentNullException(nameof(resourceKeys));
        _telemetry = telemetry ?? throw new ArgumentNullException(nameof(telemetry));
        Label = label;
        IsReady = true;
    }

    /// <summary>The shared provider held by this session bag (same singleton as DI).</summary>
    public ITelemetryProvider Telemetry => _telemetry;

    public string Label { get; }

    public bool IsReady { get; }

    public IReadOnlyList<string> ResourceKeys { get; }

    public SessionSharedResourcesSnapshot ToSnapshot() =>
        new(Label, IsReady, ResourceKeys);

    public async ValueTask DisposeAsync()
    {
        if (Interlocked.Exchange(ref _disposed, 1) != 0)
        {
            return;
        }

        try
        {
            await _telemetry.StopAsync().ConfigureAwait(false);
        }
        catch
        {
            // Best-effort stop; DI still owns provider disposal.
        }
    }
}

/// <summary>
/// Creates session shared resources and starts the singleton <see cref="ITelemetryProvider"/>.
/// WaitingForSimulator is a valid outcome — session may Run while telemetry waits.
/// </summary>
public sealed class TelemetrySessionSharedResourceFactory : ISessionSharedResourceFactory
{
    private readonly ITelemetryProvider _telemetry;

    public TelemetrySessionSharedResourceFactory(ITelemetryProvider telemetry)
    {
        _telemetry = telemetry ?? throw new ArgumentNullException(nameof(telemetry));
    }

    public Task<ISessionSharedResources> CreateAsync(SessionPlan plan, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(plan);
        return CreateCoreAsync(plan, cancellationToken);
    }

    private async Task<ISessionSharedResources> CreateCoreAsync(SessionPlan plan, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        // Start the shared connection once for the session. Absence of MSFS does not throw.
        await _telemetry.StartAsync(cancellationToken).ConfigureAwait(false);

        return new TelemetrySessionSharedResources(plan.RequiredSharedResourceKeys, _telemetry);
    }
}
