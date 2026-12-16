namespace MFDConnect.Shared.Models.Telemetry;

/// <summary>
/// Generic command envelope — not an avionics command catalogue.
/// Concrete command ids are introduced in later steps.
/// </summary>
public sealed record SimulatorCommandRequest(
    string CommandId,
    IReadOnlyDictionary<string, string>? Arguments = null);
