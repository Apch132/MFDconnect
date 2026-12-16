using MFDConnect.Shared.Models.Checklist;
using MFDConnect.Shared.Presentation;

namespace MFDConnect.Shared.Models.Mfd;

/// <summary>
/// Presentation snapshot for the CHECKLIST page (010.1).
/// Built by Core from <see cref="Contracts.IChecklistEngine"/> — no business rules in the ViewModel.
/// </summary>
public sealed record ChecklistPresentation(
    ChecklistSection Section,
    string SectionLabel,
    string StatusLabel,
    string SourceLabel,
    string? SelectedChecklistId,
    string? SelectedChecklistTitle,
    int ListCursorIndex,
    ChecklistSessionState SessionState,
    ChecklistProgress Progress,
    IReadOnlyList<SystemsDisplayRow> ListRows,
    IReadOnlyList<SystemsDisplayRow> ActiveRows,
    IReadOnlyList<SystemsDisplayRow> StatusRows);
