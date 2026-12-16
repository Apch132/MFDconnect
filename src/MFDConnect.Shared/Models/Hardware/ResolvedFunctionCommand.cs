namespace MFDConnect.Shared.Models.Hardware;

/// <summary>
/// Resolved application command from a physical event. Does not execute the action.
/// </summary>
public sealed record ResolvedFunctionCommand(
    string FunctionId,
    string DeviceId,
    string PhysicalCommandId,
    string? InstanceId,
    FunctionTriggerKind Trigger,
    double? AxisNormalizedValue,
    SwitchLogicalPosition? SwitchPosition,
    bool IsValid,
    string? RejectionReason);
