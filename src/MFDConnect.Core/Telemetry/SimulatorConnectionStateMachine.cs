using MFDConnect.Shared.Models.Telemetry;

namespace MFDConnect.Core.Telemetry;

/// <summary>
/// Pure transition table for <see cref="SimulatorConnectionState"/> (docs/simconnect.md §7).
/// </summary>
public static class SimulatorConnectionStateMachine
{
    private static readonly IReadOnlyDictionary<SimulatorConnectionState, SimulatorConnectionState[]> Allowed =
        new Dictionary<SimulatorConnectionState, SimulatorConnectionState[]>
        {
            [SimulatorConnectionState.Stopped] =
            [
                SimulatorConnectionState.Starting,
            ],
            [SimulatorConnectionState.Starting] =
            [
                SimulatorConnectionState.WaitingForSimulator,
                SimulatorConnectionState.Connecting,
                SimulatorConnectionState.Stopping,
                SimulatorConnectionState.Faulted,
            ],
            [SimulatorConnectionState.WaitingForSimulator] =
            [
                SimulatorConnectionState.Connecting,
                SimulatorConnectionState.Stopping,
                SimulatorConnectionState.Faulted,
            ],
            [SimulatorConnectionState.Connecting] =
            [
                SimulatorConnectionState.Connected,
                SimulatorConnectionState.WaitingForSimulator,
                SimulatorConnectionState.Stopping,
                SimulatorConnectionState.Faulted,
            ],
            [SimulatorConnectionState.Connected] =
            [
                SimulatorConnectionState.Degraded,
                SimulatorConnectionState.Reconnecting,
                SimulatorConnectionState.Stopping,
                SimulatorConnectionState.Faulted,
            ],
            [SimulatorConnectionState.Degraded] =
            [
                SimulatorConnectionState.Connected,
                SimulatorConnectionState.Reconnecting,
                SimulatorConnectionState.Stopping,
                SimulatorConnectionState.Faulted,
            ],
            [SimulatorConnectionState.Reconnecting] =
            [
                SimulatorConnectionState.Connected,
                SimulatorConnectionState.Degraded,
                SimulatorConnectionState.WaitingForSimulator,
                SimulatorConnectionState.Stopping,
                SimulatorConnectionState.Faulted,
            ],
            [SimulatorConnectionState.Stopping] =
            [
                SimulatorConnectionState.Stopped,
                SimulatorConnectionState.Faulted,
            ],
            [SimulatorConnectionState.Faulted] =
            [
                SimulatorConnectionState.Stopping,
                SimulatorConnectionState.Stopped,
            ],
        };

    public static bool CanTransition(SimulatorConnectionState from, SimulatorConnectionState to)
    {
        if (from == to)
        {
            return false;
        }

        return Allowed.TryGetValue(from, out var targets) && targets.Contains(to);
    }

    public static IReadOnlyList<SimulatorConnectionState> GetAllowedTargets(SimulatorConnectionState from) =>
        Allowed.TryGetValue(from, out var targets) ? targets : [];

    /// <summary>
    /// Validates a transition. Throws <see cref="InvalidOperationException"/> when forbidden.
    /// </summary>
    public static void EnsureTransition(SimulatorConnectionState from, SimulatorConnectionState to)
    {
        if (!CanTransition(from, to))
        {
            throw new InvalidOperationException(
                $"Illegal simulator connection transition: {from} → {to}.");
        }
    }
}
