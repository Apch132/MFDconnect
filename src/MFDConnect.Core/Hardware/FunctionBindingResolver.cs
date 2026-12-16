using MFDConnect.Shared.Contracts;
using MFDConnect.Shared.Models.Configuration;
using MFDConnect.Shared.Models.Hardware;

namespace MFDConnect.Core.Hardware;

/// <summary>
/// Pure function→physical binding resolution. Does not execute application actions.
/// </summary>
public sealed class FunctionBindingResolver : IFunctionBindingResolver
{
    public ResolvedFunctionCommand Resolve(
        HardwareInputEvent inputEvent,
        IReadOnlyList<FunctionBindingConfiguration> bindings,
        string? instanceId = null)
    {
        ArgumentNullException.ThrowIfNull(inputEvent);
        ArgumentNullException.ThrowIfNull(bindings);

        if (string.IsNullOrWhiteSpace(inputEvent.ControlId))
        {
            return Reject(inputEvent, instanceId, FunctionTriggerKind.Press, "Event has no physical control id.");
        }

        var trigger = MapTrigger(inputEvent);
        var matches = bindings
            .Where(b => string.Equals(b.PhysicalCommandId, inputEvent.ControlId, StringComparison.OrdinalIgnoreCase))
            .ToList();

        if (matches.Count == 0)
        {
            return Reject(inputEvent, instanceId, trigger, "No binding for physical command.");
        }

        if (matches.Count > 1)
        {
            return Reject(inputEvent, instanceId, trigger, "Conflicting bindings for the same physical command.");
        }

        var binding = matches[0];
        double? axis = inputEvent is AxisChangedEvent axisEvent ? axisEvent.NormalizedValue : null;
        SwitchLogicalPosition? switchPos = inputEvent is SwitchPositionChangedEvent switchEvent
            ? switchEvent.Position
            : null;

        return new ResolvedFunctionCommand(
            FunctionId: binding.FunctionId,
            DeviceId: inputEvent.DeviceId,
            PhysicalCommandId: binding.PhysicalCommandId,
            InstanceId: instanceId,
            Trigger: trigger,
            AxisNormalizedValue: axis,
            SwitchPosition: switchPos,
            IsValid: true,
            RejectionReason: null);
    }

    private static FunctionTriggerKind MapTrigger(HardwareInputEvent inputEvent) =>
        inputEvent switch
        {
            ButtonPressedEvent => FunctionTriggerKind.Press,
            ButtonReleasedEvent => FunctionTriggerKind.Release,
            AxisChangedEvent => FunctionTriggerKind.Axis,
            SwitchPositionChangedEvent => FunctionTriggerKind.SwitchPosition,
            EncoderSteppedEvent => FunctionTriggerKind.EncoderStep,
            _ => FunctionTriggerKind.Press,
        };

    private static ResolvedFunctionCommand Reject(
        HardwareInputEvent inputEvent,
        string? instanceId,
        FunctionTriggerKind trigger,
        string reason) =>
        new(
            FunctionId: string.Empty,
            DeviceId: inputEvent.DeviceId,
            PhysicalCommandId: inputEvent.ControlId ?? string.Empty,
            InstanceId: instanceId,
            Trigger: trigger,
            AxisNormalizedValue: null,
            SwitchPosition: null,
            IsValid: false,
            RejectionReason: reason);
}
