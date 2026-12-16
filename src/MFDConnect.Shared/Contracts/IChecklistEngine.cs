using MFDConnect.Shared.Models.Checklist;

namespace MFDConnect.Shared.Contracts;

/// <summary>
/// Checklist engine — catalogue, session progression, manual validation (010.1).
/// Independent of WinUI and SimConnect. Business rules live here, not in ViewModels.
/// </summary>
public interface IChecklistEngine
{
    ChecklistCatalog Catalog { get; }

    ChecklistDefinition? SelectedDefinition { get; }

    ChecklistSession? Session { get; }

    ChecklistAvailabilitySnapshot Availability { get; }

    ChecklistProgress Progress { get; }

    /// <summary>Cursor index into the catalogue list (LIST section selection).</summary>
    int ListCursorIndex { get; }

    /// <summary>Raised after any catalogue / selection / session mutation.</summary>
    event EventHandler? Changed;

    void LoadCatalog(ChecklistCatalog catalog);

    /// <summary>Apply a confirmed native snapshot without resetting the selected procedure or row.</summary>
    void ApplyNativeSnapshot(ChecklistCatalog catalog);

    bool Select(string checklistId);

    /// <summary>Select the checklist under the current list cursor.</summary>
    bool SelectCurrent();

    bool MoveListCursor(int delta);

    /// <summary>Move the step cursor without changing any completion state.</summary>
    bool MoveStepCursor(int delta);

    /// <summary>Check or uncheck only the selected row. Null toggles the row.</summary>
    bool SetCurrentStepChecked(bool? value = null);

    /// <summary>Start or resume the selected checklist session.</summary>
    bool Start();

    /// <summary>Manually complete the active step.</summary>
    bool CompleteActiveStep();

    /// <summary>Skip the active step when it is optional.</summary>
    bool SkipActiveStep();

    /// <summary>Return to the previous step (re-activates it).</summary>
    bool PreviousStep();

    /// <summary>Clear the session back to NotStarted for the current selection.</summary>
    void Reset();
}

/// <summary>
/// Future persistence contract for checklist session progress.
/// 010.1 keeps sessions in memory only — no disk store is registered.
/// </summary>
public interface IChecklistSessionStore
{
    Task SaveAsync(ChecklistSession session, CancellationToken cancellationToken = default);

    Task<ChecklistSession?> LoadAsync(string checklistId, CancellationToken cancellationToken = default);

    Task ClearAsync(string checklistId, CancellationToken cancellationToken = default);
}

/// <summary>
/// Future assisted / automatic validation contract.
/// 010.1 does not evaluate telemetry — manual validation remains the only active behaviour.
/// </summary>
public interface IChecklistAssistedValidationContract
{
    ChecklistValidationMode Mode { get; }

    bool TrySuggestCompletion(
        ChecklistDefinition definition,
        ChecklistStepDefinition step,
        out string? reason);
}
