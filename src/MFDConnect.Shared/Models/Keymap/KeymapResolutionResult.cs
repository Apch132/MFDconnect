namespace MFDConnect.Shared.Models.Keymap;

/// <summary>
/// Result of resolving a physical input through the Keymap.
/// Carries a Builder FunctionId only — never a page or UI component reference.
/// </summary>
public sealed record KeymapResolutionResult(
    KeymapResolutionStatus Status,
    PhysicalInputId PhysicalInputId,
    string? FunctionId,
    KeymapBindingId? BindingId = null,
    KeymapBindingOrigin? Origin = null,
    int? Priority = null,
    string? RejectionReason = null,
    bool UsedFallback = false)
{
    public string? MatchedSubPageId { get; init; }

    public bool IsResolved =>
        Status is KeymapResolutionStatus.Resolved or KeymapResolutionStatus.Fallback
        && !string.IsNullOrWhiteSpace(FunctionId);

    public static KeymapResolutionResult Resolved(
        PhysicalInputId physicalInputId,
        string functionId,
        KeymapBindingId bindingId,
        KeymapBindingOrigin origin,
        int priority,
        bool usedFallback = false) =>
        new(
            Status: usedFallback ? KeymapResolutionStatus.Fallback : KeymapResolutionStatus.Resolved,
            PhysicalInputId: physicalInputId,
            FunctionId: functionId,
            BindingId: bindingId,
            Origin: origin,
            Priority: priority,
            UsedFallback: usedFallback);

    public static KeymapResolutionResult Unbound(PhysicalInputId physicalInputId, string? reason = null) =>
        new(
            Status: KeymapResolutionStatus.Unbound,
            PhysicalInputId: physicalInputId,
            FunctionId: null,
            RejectionReason: reason ?? "No binding for physical input.");

    public static KeymapResolutionResult Disabled(PhysicalInputId physicalInputId, KeymapBindingId bindingId) =>
        new(
            Status: KeymapResolutionStatus.Disabled,
            PhysicalInputId: physicalInputId,
            FunctionId: null,
            BindingId: bindingId,
            RejectionReason: "Binding is disabled.");

    public static KeymapResolutionResult Conflict(PhysicalInputId physicalInputId, string reason) =>
        new(
            Status: KeymapResolutionStatus.Conflict,
            PhysicalInputId: physicalInputId,
            FunctionId: null,
            RejectionReason: reason);

    public static KeymapResolutionResult Invalid(PhysicalInputId physicalInputId, string reason) =>
        new(
            Status: KeymapResolutionStatus.Invalid,
            PhysicalInputId: physicalInputId,
            FunctionId: null,
            RejectionReason: reason);
}
