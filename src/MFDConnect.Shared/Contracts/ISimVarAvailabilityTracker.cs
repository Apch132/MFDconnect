using MFDConnect.Shared.Models.SimConnectCatalog;

namespace MFDConnect.Shared.Contracts;

/// <summary>
/// Tracks per-SimVar availability and aircraft capability without inventing values.
/// </summary>
public interface ISimVarAvailabilityTracker
{
    IReadOnlyDictionary<string, SimVarAvailabilityState> Snapshot { get; }

    AircraftCapabilitySnapshot Capabilities { get; }

    event EventHandler? Changed;

    void ObserveReceived(string id, string simVarName, DateTimeOffset utcNow, int? channelIndex = null);

    void ObserveUnsupported(string id, string simVarName, DateTimeOffset utcNow, int? channelIndex = null);

    void ObserveTimedOut(string id, string simVarName, DateTimeOffset utcNow, string? detail = null, int? channelIndex = null);

    void ObserveFaulted(string id, string simVarName, DateTimeOffset utcNow, string detail, int? channelIndex = null);

    void ObserveStale(string id, string simVarName, DateTimeOffset utcNow, int? channelIndex = null);

    void UpdateCapabilities(AircraftCapabilitySnapshot capabilities);

    void Reset(DateTimeOffset utcNow);
}
