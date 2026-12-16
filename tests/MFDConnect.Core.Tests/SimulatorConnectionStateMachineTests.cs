using MFDConnect.Core.Telemetry;
using MFDConnect.Shared.Models.Telemetry;

namespace MFDConnect.Core.Tests;

public sealed class SimulatorConnectionStateMachineTests
{
    public static TheoryData<SimulatorConnectionState, SimulatorConnectionState> AllowedTransitions =>
        new()
        {
            { SimulatorConnectionState.Stopped, SimulatorConnectionState.Starting },
            { SimulatorConnectionState.Starting, SimulatorConnectionState.WaitingForSimulator },
            { SimulatorConnectionState.Starting, SimulatorConnectionState.Connecting },
            { SimulatorConnectionState.Starting, SimulatorConnectionState.Stopping },
            { SimulatorConnectionState.Starting, SimulatorConnectionState.Faulted },
            { SimulatorConnectionState.WaitingForSimulator, SimulatorConnectionState.Connecting },
            { SimulatorConnectionState.WaitingForSimulator, SimulatorConnectionState.Stopping },
            { SimulatorConnectionState.WaitingForSimulator, SimulatorConnectionState.Faulted },
            { SimulatorConnectionState.Connecting, SimulatorConnectionState.Connected },
            { SimulatorConnectionState.Connecting, SimulatorConnectionState.WaitingForSimulator },
            { SimulatorConnectionState.Connecting, SimulatorConnectionState.Stopping },
            { SimulatorConnectionState.Connecting, SimulatorConnectionState.Faulted },
            { SimulatorConnectionState.Connected, SimulatorConnectionState.Degraded },
            { SimulatorConnectionState.Connected, SimulatorConnectionState.Reconnecting },
            { SimulatorConnectionState.Connected, SimulatorConnectionState.Stopping },
            { SimulatorConnectionState.Connected, SimulatorConnectionState.Faulted },
            { SimulatorConnectionState.Degraded, SimulatorConnectionState.Connected },
            { SimulatorConnectionState.Degraded, SimulatorConnectionState.Reconnecting },
            { SimulatorConnectionState.Degraded, SimulatorConnectionState.Stopping },
            { SimulatorConnectionState.Degraded, SimulatorConnectionState.Faulted },
            { SimulatorConnectionState.Reconnecting, SimulatorConnectionState.Connected },
            { SimulatorConnectionState.Reconnecting, SimulatorConnectionState.Degraded },
            { SimulatorConnectionState.Reconnecting, SimulatorConnectionState.WaitingForSimulator },
            { SimulatorConnectionState.Reconnecting, SimulatorConnectionState.Stopping },
            { SimulatorConnectionState.Reconnecting, SimulatorConnectionState.Faulted },
            { SimulatorConnectionState.Stopping, SimulatorConnectionState.Stopped },
            { SimulatorConnectionState.Stopping, SimulatorConnectionState.Faulted },
            { SimulatorConnectionState.Faulted, SimulatorConnectionState.Stopping },
            { SimulatorConnectionState.Faulted, SimulatorConnectionState.Stopped },
        };

    public static TheoryData<SimulatorConnectionState, SimulatorConnectionState> ForbiddenTransitions =>
        new()
        {
            { SimulatorConnectionState.Stopped, SimulatorConnectionState.Connected },
            { SimulatorConnectionState.Connected, SimulatorConnectionState.Starting },
            { SimulatorConnectionState.Stopped, SimulatorConnectionState.Stopping },
            { SimulatorConnectionState.Connected, SimulatorConnectionState.WaitingForSimulator },
            { SimulatorConnectionState.Faulted, SimulatorConnectionState.Connected },
            { SimulatorConnectionState.Stopped, SimulatorConnectionState.Stopped },
        };

    [Theory]
    [MemberData(nameof(AllowedTransitions))]
    public void CanTransition_AllowsDocumentedEdges(SimulatorConnectionState from, SimulatorConnectionState to)
    {
        Assert.True(SimulatorConnectionStateMachine.CanTransition(from, to));
        SimulatorConnectionStateMachine.EnsureTransition(from, to);
    }

    [Theory]
    [MemberData(nameof(ForbiddenTransitions))]
    public void CanTransition_RejectsForbiddenEdges(SimulatorConnectionState from, SimulatorConnectionState to)
    {
        Assert.False(SimulatorConnectionStateMachine.CanTransition(from, to));
        Assert.Throws<InvalidOperationException>(() =>
            SimulatorConnectionStateMachine.EnsureTransition(from, to));
    }

    [Fact]
    public void GetAllowedTargets_Stopped_OnlyStarting()
    {
        Assert.Equal(
            [SimulatorConnectionState.Starting],
            SimulatorConnectionStateMachine.GetAllowedTargets(SimulatorConnectionState.Stopped));
    }
}
