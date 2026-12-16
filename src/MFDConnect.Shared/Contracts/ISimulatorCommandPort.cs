using MFDConnect.Shared.Models.Telemetry;

namespace MFDConnect.Shared.Contracts;

/// <summary>
/// Minimal future write port toward the simulator.
/// UI must never call the SDK; intents flow ViewModel → Core → this port → adapter.
/// </summary>
public interface ISimulatorCommandPort
{
    Task<SimulatorCommandResult> ExecuteAsync(
        SimulatorCommandRequest request,
        CancellationToken cancellationToken = default);
}
