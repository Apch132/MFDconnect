using MFDConnect.Shared.Models.Keymap;

namespace MFDConnect.Shared.Contracts;

/// <summary>
/// Internal Keymap assignment engine (013.4 residual — frozen 013.6 temporary gateway).
/// Official Launcher user model is <see cref="IMfdLayoutService"/>; Keymap is a Runtime projection.
/// Retained for migration / regression tests — must not be the product configuration surface.
/// Owns learn-by-press sessions, conflict detection, persistence, and Runtime reload.
/// Never configures the MFD Runtime UI and never chooses a FunctionId from a key alone.
/// </summary>
public interface IKeymapAssignmentService
{
    KeymapAssignmentDiagnostics Diagnostics { get; }

    KeymapAssignmentSessionState? ActiveSession { get; }

    bool IsSessionActive { get; }

    event EventHandler<KeymapAssignmentEventArgs>? AssignmentStarted;

    event EventHandler<KeymapAssignmentEventArgs>? InputCaptured;

    event EventHandler<KeymapAssignmentEventArgs>? CandidateReady;

    event EventHandler<KeymapAssignmentEventArgs>? ConflictDetected;

    event EventHandler<KeymapAssignmentEventArgs>? AssignmentCommitted;

    event EventHandler<KeymapAssignmentEventArgs>? AssignmentCancelled;

    event EventHandler<KeymapAssignmentEventArgs>? AssignmentTimedOut;

    event EventHandler<KeymapAssignmentEventArgs>? AssignmentFailed;

    event EventHandler? DiagnosticsChanged;

    /// <summary>
    /// Primary API — assigns a selected Builder FunctionId onto a physical input.
    /// Orientation is deliberately function → physical (not the reverse).
    /// </summary>
    Task<KeymapAssignmentResult> AssignFunctionToPhysicalInputAsync(
        string functionId,
        PhysicalInputId physicalInputId,
        KeymapBindingContext? context = null,
        KeymapAssignmentReplaceStrategy strategy = KeymapAssignmentReplaceStrategy.ReplaceExistingBinding,
        int priority = 0,
        IReadOnlyDictionary<string, string>? parameters = null,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Opens a learn-by-press session for a previously selected FunctionId.
    /// Capture of the physical input happens afterwards — never the reverse.
    /// </summary>
    KeymapAssignmentResult BeginAssignment(
        string functionId,
        KeymapBindingContext? context = null,
        TimeSpan? timeout = null,
        KeymapAssignmentReplaceStrategy preferredStrategy = KeymapAssignmentReplaceStrategy.ReplaceExistingBinding,
        bool replaceExistingSession = false,
        int priority = 0,
        IReadOnlyDictionary<string, string>? parameters = null);

    /// <summary>Manual / test capture path (same rules as learn-by-press HID capture).</summary>
    KeymapAssignmentResult CapturePhysicalInput(PhysicalInputId physicalInputId);

    /// <summary>Confirm the current candidate and persist + reload Runtime.</summary>
    Task<KeymapAssignmentResult> ConfirmAssignmentAsync(
        KeymapAssignmentReplaceStrategy? strategy = null,
        CancellationToken cancellationToken = default);

    /// <summary>Cancel the active session without persisting.</summary>
    KeymapAssignmentResult CancelAssignment(string? reason = null);

    Task<KeymapAssignmentResult> UnassignFunctionFromPhysicalInputAsync(
        string functionId,
        PhysicalInputId physicalInputId,
        KeymapBindingContext? context = null,
        CancellationToken cancellationToken = default);

    Task<KeymapAssignmentResult> RestoreDefaultBindingAsync(
        PhysicalInputId physicalInputId,
        KeymapBindingContext? context = null,
        CancellationToken cancellationToken = default);

    Task<KeymapAssignmentResult> RestoreDefaultProfileAsync(
        CancellationToken cancellationToken = default);

    Task<KeymapAssignmentResult> ResetSingleFunctionAsync(
        string functionId,
        KeymapBindingContext? context = null,
        CancellationToken cancellationToken = default);
}
