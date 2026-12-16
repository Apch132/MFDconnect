using MFDConnect.Shared.Models.SimConnectCatalog;

namespace MFDConnect.SimConnect;

/// <summary>
/// Abstraction over the Microsoft Flight Simulator SimConnect transport.
/// Real: <see cref="SimConnectNetSession"/> · Tests: <see cref="ScriptedSimConnectSession"/>.
/// </summary>
internal interface ISimConnectSession : IAsyncDisposable
{
    bool IsConnected { get; }

    /// <summary>Multi-cadence catalogue metrics when the session hosts a collector; otherwise null.</summary>
    SimConnectCollectionMetrics? CollectionMetrics => null;

    /// <summary>TEMPORARY (016.7.1A) — bag / residual probe when the session hosts a collector.</summary>
    MFDConnect.Shared.Models.Telemetry.TelemetryBagProbeSnapshot? CaptureBagProbe() => null;

    /// <summary>TEMPORARY (016.7.1A) — dump bag snapshot to a file path; null when unsupported.</summary>
    string? DumpTelemetryBag(string directory) => null;

    event EventHandler? Disconnected;

    /// <summary>Raised when the transport reports a native / SDK error (bounded message).</summary>
    event EventHandler<string>? TransportError;

    Task ConnectAsync(CancellationToken cancellationToken = default);

    Task DisconnectAsync(CancellationToken cancellationToken = default);

    Task<SimConnectAircraftSample?> TryReadSampleAsync(CancellationToken cancellationToken = default);
}

internal interface ISimConnectSessionFactory
{
    ISimConnectSession Create(SimConnectTelemetryOptions options);
}
