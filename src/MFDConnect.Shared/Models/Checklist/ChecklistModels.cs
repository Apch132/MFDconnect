namespace MFDConnect.Shared.Models.Checklist;

/// <summary>Step lifecycle within a checklist session (010.1).</summary>
public enum ChecklistStepState
{
    Pending = 0,
    Active = 1,
    Completed = 2,
    Skipped = 3,
    Unknown = 4,
}

/// <summary>Session lifecycle for a selected checklist (010.1).</summary>
public enum ChecklistSessionState
{
    NotStarted = 0,
    InProgress = 1,
    Completed = 2,
}

/// <summary>
/// Future validation modes — only <see cref="Manual"/> is active in 010.1.
/// </summary>
public enum ChecklistValidationMode
{
    Manual = 0,
    Assisted = 1,
    Automatic = 2,
}

/// <summary>
/// Optional future binding for telemetry-assisted validation.
/// No SimConnect rules are evaluated in 010.1.
/// </summary>
public sealed record ChecklistValidationBinding(
    string? ExpectedStateHint = null,
    TimeSpan? Timeout = null,
    string? TelemetryHintKey = null);

/// <summary>Ordered step definition inside a checklist.</summary>
public sealed record ChecklistStepDefinition(
    string Id,
    string Label,
    string? ExpectedValue = null,
    string? Notes = null,
    bool IsOptional = false,
    ChecklistValidationBinding? ValidationBinding = null)
{
    public bool? NativeChecked { get; init; }
    public bool NativeSkipped { get; init; }
}

/// <summary>Immutable checklist definition (catalogue entry).</summary>
public sealed record ChecklistDefinition(
    string Id,
    string Title,
    string Category,
    IReadOnlyList<ChecklistStepDefinition> Steps,
    string? Description = null,
    string? AircraftApplicability = null,
    bool IsDemo = false);

/// <summary>Versioned catalogue of checklist definitions.</summary>
public sealed record ChecklistCatalog(
    string Id,
    string Title,
    string SourceLabel,
    IReadOnlyList<ChecklistDefinition> Definitions,
    string Version = "1")
{
    public string? NativeToken { get; init; }
    public string NativeCommandStatus { get; init; } = "NONE";
}

/// <summary>Runtime state of one step inside an active session.</summary>
public sealed record ChecklistStepRuntime(
    string StepId,
    ChecklistStepState State);

/// <summary>In-memory session for a selected checklist (010.1 — no disk persistence).</summary>
public sealed record ChecklistSession(
    string ChecklistId,
    ChecklistSessionState State,
    IReadOnlyList<ChecklistStepRuntime> Steps,
    int ActiveStepIndex,
    DateTimeOffset? StartedAtUtc,
    DateTimeOffset? CompletedAtUtc);

/// <summary>Progress counters derived from a session.</summary>
public sealed record ChecklistProgress(
    int TotalSteps,
    int CompletedCount,
    int SkippedCount,
    int PendingCount,
    int ActiveIndex,
    double FractionComplete);

/// <summary>
/// Explicit availability / readiness snapshot for the checklist surface (010.1).
/// </summary>
public sealed record ChecklistAvailabilitySnapshot(
    bool CatalogAvailable,
    bool CatalogEmpty,
    bool HasInvalidDefinition,
    bool HasSelection,
    ChecklistSessionState SessionState,
    string SourceLabel,
    string StatusLabel);
