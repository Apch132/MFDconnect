using System.Collections.Concurrent;
using MFDConnect.Shared.Contracts;
using MFDConnect.Shared.Models.SimConnectCatalog;

namespace MFDConnect.Core.SimConnectCatalog;

/// <summary>
/// Thread-safe catalogue availability + capability tracker (009.4).
/// Optional SimVar failures stay isolated — never invent live zeros.
/// </summary>
public sealed class SimVarAvailabilityTracker : ISimVarAvailabilityTracker
{
    private readonly object _gate = new();
    private readonly ConcurrentDictionary<string, SimVarAvailabilityState> _states =
        new(StringComparer.OrdinalIgnoreCase);

    private AircraftCapabilitySnapshot _capabilities;

    public SimVarAvailabilityTracker(TimeProvider? time = null)
    {
        var utc = (time ?? TimeProvider.System).GetUtcNow();
        _capabilities = AircraftCapabilitySnapshot.Empty(utc);
    }

    public IReadOnlyDictionary<string, SimVarAvailabilityState> Snapshot =>
        new Dictionary<string, SimVarAvailabilityState>(_states, StringComparer.OrdinalIgnoreCase);

    public AircraftCapabilitySnapshot Capabilities
    {
        get
        {
            lock (_gate)
            {
                return _capabilities;
            }
        }
    }

    public event EventHandler? Changed;

    public void ObserveReceived(string id, string simVarName, DateTimeOffset utcNow, int? channelIndex = null) =>
        Set(id, simVarName, SimVarAvailabilityStatus.Available, utcNow, null, channelIndex);

    public void ObserveUnsupported(string id, string simVarName, DateTimeOffset utcNow, int? channelIndex = null) =>
        Set(id, simVarName, SimVarAvailabilityStatus.Unsupported, utcNow, null, channelIndex);

    public void ObserveTimedOut(
        string id,
        string simVarName,
        DateTimeOffset utcNow,
        string? detail = null,
        int? channelIndex = null)
    {
        var message = string.IsNullOrWhiteSpace(detail)
            ? SimVarAvailabilityState.FormatNamedTimeout(id, simVarName)
            : detail;
        Set(id, simVarName, SimVarAvailabilityStatus.TimedOut, utcNow, message, channelIndex);
    }

    public void ObserveFaulted(
        string id,
        string simVarName,
        DateTimeOffset utcNow,
        string detail,
        int? channelIndex = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(detail);
        Set(id, simVarName, SimVarAvailabilityStatus.Faulted, utcNow, detail, channelIndex);
    }

    public void ObserveStale(string id, string simVarName, DateTimeOffset utcNow, int? channelIndex = null) =>
        Set(id, simVarName, SimVarAvailabilityStatus.Stale, utcNow, null, channelIndex);

    public void UpdateCapabilities(AircraftCapabilitySnapshot capabilities)
    {
        ArgumentNullException.ThrowIfNull(capabilities);
        lock (_gate)
        {
            _capabilities = capabilities;
        }

        Changed?.Invoke(this, EventArgs.Empty);
    }

    public void Reset(DateTimeOffset utcNow)
    {
        _states.Clear();
        lock (_gate)
        {
            _capabilities = AircraftCapabilitySnapshot.Empty(utcNow);
        }

        Changed?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>
    /// Builds a capability snapshot from identity + engine counts and current availability map.
    /// Groups with any Available cell → Available; only TimedOut/Faulted/Unsupported → Partial.
    /// </summary>
    public static AircraftCapabilitySnapshot BuildCapabilities(
        ISimVarCatalog catalog,
        IReadOnlyDictionary<string, SimVarAvailabilityState> states,
        string? aircraftTitle,
        string? atcId,
        int? engineCount,
        int? engineType,
        DateTimeOffset utcNow,
        int? fuelTankCount = null,
        int? electricalCircuitCount = null,
        int? payloadStationCount = null)
    {
        ArgumentNullException.ThrowIfNull(catalog);
        ArgumentNullException.ThrowIfNull(states);

        var available = new HashSet<SimVarFunctionalGroup>();
        var partial = new HashSet<SimVarFunctionalGroup>();

        foreach (var group in catalog.Groups)
        {
            var defs = catalog.ByGroup(group);
            if (defs.Count == 0)
            {
                continue;
            }

            var anyAvailable = false;
            var anyProblem = false;
            var anyObserved = false;

            foreach (var def in defs)
            {
                var matching = states.Values.Where(s =>
                    string.Equals(s.Id, def.Id, StringComparison.OrdinalIgnoreCase));
                foreach (var state in matching)
                {
                    anyObserved = true;
                    switch (state.Status)
                    {
                        case SimVarAvailabilityStatus.Available:
                        case SimVarAvailabilityStatus.Stale:
                            anyAvailable = true;
                            break;
                        case SimVarAvailabilityStatus.Unsupported:
                        case SimVarAvailabilityStatus.TimedOut:
                        case SimVarAvailabilityStatus.Faulted:
                            anyProblem = true;
                            break;
                    }
                }
            }

            if (!anyObserved)
            {
                continue;
            }

            if (anyAvailable && anyProblem)
            {
                partial.Add(group);
            }
            else if (anyAvailable)
            {
                available.Add(group);
            }
            else if (anyProblem)
            {
                partial.Add(group);
            }
        }

        return new AircraftCapabilitySnapshot(
            AircraftTitle: aircraftTitle,
            AtcId: atcId,
            EngineCount: engineCount,
            EngineType: engineType,
            FuelTankCount: fuelTankCount,
            ElectricalCircuitCount: electricalCircuitCount,
            PayloadStationCount: payloadStationCount,
            AvailableGroups: available,
            PartialGroups: partial,
            ObservedAtUtc: utcNow);
    }

    private void Set(
        string id,
        string simVarName,
        SimVarAvailabilityStatus status,
        DateTimeOffset utcNow,
        string? fault,
        int? channelIndex)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(id);
        ArgumentException.ThrowIfNullOrWhiteSpace(simVarName);

        var key = channelIndex is null ? id : $"{id}#{channelIndex.Value}";
        _states[key] = new SimVarAvailabilityState(id, simVarName, status, utcNow, fault, channelIndex);
        Changed?.Invoke(this, EventArgs.Empty);
    }
}
