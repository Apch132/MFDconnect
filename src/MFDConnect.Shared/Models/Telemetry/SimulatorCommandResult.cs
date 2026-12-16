namespace MFDConnect.Shared.Models.Telemetry;

/// <summary>
/// Explicit command outcome. Unsupported / unavailable must never be reported as success.
/// </summary>
public sealed record SimulatorCommandResult(
    SimulatorCommandOutcome Outcome,
    string Message,
    string? CommandId = null)
{
    public bool Succeeded => Outcome == SimulatorCommandOutcome.Accepted;

    public static SimulatorCommandResult Accepted(string commandId, string message = "Accepted") =>
        new(SimulatorCommandOutcome.Accepted, message, commandId);

    public static SimulatorCommandResult Rejected(string commandId, string message) =>
        new(SimulatorCommandOutcome.Rejected, message, commandId);

    public static SimulatorCommandResult Unsupported(string commandId, string message = "Unsupported") =>
        new(SimulatorCommandOutcome.Unsupported, message, commandId);

    public static SimulatorCommandResult Cancelled(string commandId, string message = "Cancelled") =>
        new(SimulatorCommandOutcome.Cancelled, message, commandId);

    public static SimulatorCommandResult Failed(string commandId, string message) =>
        new(SimulatorCommandOutcome.Failed, message, commandId);
}
