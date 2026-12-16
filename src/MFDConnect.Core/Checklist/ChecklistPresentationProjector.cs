using MFDConnect.Shared.Contracts;
using MFDConnect.Shared.Models.Checklist;
using MFDConnect.Shared.Models.Mfd;
using MFDConnect.Shared.Presentation;

namespace MFDConnect.Core.Checklist;

/// <summary>
/// Projects <see cref="IChecklistEngine"/> state into page presentation rows (010.1).
/// </summary>
public static class ChecklistPresentationProjector
{
    public static ChecklistPresentation Project(IChecklistEngine engine, ChecklistSection section)
    {
        ArgumentNullException.ThrowIfNull(engine);

        var availability = engine.Availability;
        var progress = engine.Progress;
        var selected = engine.SelectedDefinition;
        var session = engine.Session;

        bool native = engine.Catalog.Id == "msfs.native";
        var listRows = native ? NativeList(engine) : BuildListRows(engine);
        var activeRows = native ? NativeActive(selected, session) : BuildActiveRows(engine, selected, session, progress);
        var statusRows = native ? NativeStatus(engine, progress) : BuildStatusRows(engine, availability, progress, selected, session);

        return new ChecklistPresentation(
            Section: section,
            SectionLabel: section switch
            {
                ChecklistSection.Active => native ? selected?.Title ?? "CHECKLIST" : "ACTIVE",
                ChecklistSection.Status => "STATUS",
                _ => "LIST",
            },
            StatusLabel: native ? NativeFooter(engine,section,progress) : availability.StatusLabel,
            SourceLabel: availability.SourceLabel,
            SelectedChecklistId: selected?.Id,
            SelectedChecklistTitle: selected?.Title,
            ListCursorIndex: engine.ListCursorIndex,
            SessionState: availability.SessionState,
            Progress: progress,
            ListRows: listRows,
            ActiveRows: activeRows,
            StatusRows: statusRows);
    }

    private const int VisibleRows = 8;
    private static int WindowStart(int count,int cursor) =>
        Math.Clamp(cursor - VisibleRows / 2, 0, Math.Max(0,count - VisibleRows));

    private static IReadOnlyList<SystemsDisplayRow> NativeList(IChecklistEngine engine)
    {
        var definitions = engine.Catalog.Definitions;
        if (definitions.Count == 0)
            return [SystemsAvailability.Text("CHECKLIST",engine.Catalog.SourceLabel == "LOADING" ? "LOADING" : "NO SOURCE")];
        int start = WindowStart(definitions.Count,engine.ListCursorIndex);
        var rows = new List<SystemsDisplayRow>();
        for (int i = start; i < Math.Min(definitions.Count,start + VisibleRows); i++)
        {
            var def = definitions[i];
            rows.Add(SystemsAvailability.Text((i == engine.ListCursorIndex ? "› " : "  ") + def.Title,
                def.Steps.Count + " ITEMS"));
        }
        return rows;
    }

    private static IReadOnlyList<SystemsDisplayRow> NativeActive(ChecklistDefinition? selected,ChecklistSession? session)
    {
        if (selected is null)
            return [SystemsAvailability.Text("CHECKLIST","NO PROCEDURE")];
        int cursor = Math.Clamp(session?.ActiveStepIndex ?? 0,0,selected.Steps.Count-1);
        int start = WindowStart(selected.Steps.Count,cursor);
        var rows = new List<SystemsDisplayRow>();
        for (int i = start; i < Math.Min(selected.Steps.Count,start + VisibleRows); i++)
        {
            var step = selected.Steps[i];
            var state = session?.Steps[i].State ?? ChecklistStepState.Pending;
            string marker = state switch { ChecklistStepState.Completed => "[X]", ChecklistStepState.Skipped => "[-]", ChecklistStepState.Unknown => "[?]", _ => "[ ]" };
            rows.Add(SystemsAvailability.Text((i == cursor ? "› " : "  ") + marker + " " + step.Label,
                string.IsNullOrWhiteSpace(step.ExpectedValue) ? "—" : step.ExpectedValue));
        }
        return rows;
    }

    private static IReadOnlyList<SystemsDisplayRow> NativeStatus(IChecklistEngine engine,ChecklistProgress progress) =>
        [
            SystemsAvailability.Text("SOURCE",engine.Catalog.SourceLabel),
            SystemsAvailability.Text("PROCEDURES",engine.Catalog.Definitions.Count.ToString()),
            SystemsAvailability.Text("VALIDATED",$"{progress.CompletedCount}/{progress.TotalSteps}"),
            SystemsAvailability.Text("MODE",engine.Catalog.Version=="2"?"NATIVE MANUAL":"LOCAL MANUAL"),
            SystemsAvailability.Text("MSFS SYNC",engine.Catalog.Version=="2"?engine.Catalog.NativeCommandStatus:"READ ONLY"),
        ];

    private static string NativeFooter(IChecklistEngine engine,ChecklistSection section,ChecklistProgress progress)
    {
        if (engine.Catalog.Definitions.Count == 0)
            return engine.Catalog.SourceLabel == "LOADING" ? "WAITING FOR MSFS" : "CHECKLIST UNAVAILABLE";
        return section switch
        {
            ChecklistSection.List => $"{engine.ListCursorIndex+1}/{engine.Catalog.Definitions.Count}  ·  UP/DOWN  SELECT",
            ChecklistSection.Active => $"{progress.CompletedCount}/{progress.TotalSteps} CHECKED  ·  UP/DOWN  SELECT",
            _ => engine.Catalog.Version=="2"?"MSFS CHECKLIST SYNC":"LOCAL CHECKS ONLY",
        };
    }

    private static IReadOnlyList<SystemsDisplayRow> BuildListRows(IChecklistEngine engine)
    {
        var catalog = engine.Catalog;
        if (catalog.Definitions.Count == 0)
        {
            return
            [
                SystemsAvailability.Text("CATALOGUE", "Empty", isAvailable: false),
                SystemsAvailability.Text("SOURCE", catalog.SourceLabel),
            ];
        }

        var rows = new List<SystemsDisplayRow>
        {
            SystemsAvailability.Text("SOURCE", catalog.SourceLabel),
            SystemsAvailability.Text("COUNT", catalog.Definitions.Count.ToString()),
        };

        for (var i = 0; i < catalog.Definitions.Count; i++)
        {
            var def = catalog.Definitions[i];
            var marker = i == engine.ListCursorIndex ? ">" : " ";
            var selected = string.Equals(engine.SelectedDefinition?.Id, def.Id, StringComparison.Ordinal)
                ? "SEL"
                : "—";
            var demo = def.IsDemo ? "DEMO" : "—";
            rows.Add(SystemsAvailability.Text(
                $"{marker}{def.Category}",
                $"{def.Title} · {selected} · {demo} · {def.Steps.Count} steps"));
        }

        return rows;
    }

    private static IReadOnlyList<SystemsDisplayRow> BuildActiveRows(
        IChecklistEngine engine,
        ChecklistDefinition? selected,
        ChecklistSession? session,
        ChecklistProgress progress)
    {
        if (selected is null)
        {
            return
            [
                SystemsAvailability.Text("CHECKLIST", "None selected", isAvailable: false),
            ];
        }

        var rows = new List<SystemsDisplayRow>
        {
            SystemsAvailability.Text("CHECKLIST", selected.IsDemo ? $"DEMO / {selected.Title}" : selected.Title),
            SystemsAvailability.Text("SESSION", engine.Availability.SessionState.ToString()),
            SystemsAvailability.Text(
                "PROGRESS",
                $"{progress.CompletedCount + progress.SkippedCount}/{progress.TotalSteps} ({progress.FractionComplete:P0})"),
        };

        if (session is null || session.State == ChecklistSessionState.NotStarted)
        {
            rows.Add(SystemsAvailability.Text("STEP", "Not started — use START", isAvailable: false));
            return rows;
        }

        var activeIndex = session.ActiveStepIndex;
        if (activeIndex >= 0 && activeIndex < selected.Steps.Count)
        {
            var step = selected.Steps[activeIndex];
            var runtime = session.Steps[activeIndex];
            rows.Add(SystemsAvailability.Text("CURRENT", $"{activeIndex + 1}. {step.Label}"));
            rows.Add(SystemsAvailability.Text("STATE", runtime.State.ToString()));
            if (!string.IsNullOrWhiteSpace(step.ExpectedValue))
            {
                rows.Add(SystemsAvailability.Text("EXPECT", step.ExpectedValue));
            }

            if (step.IsOptional)
            {
                rows.Add(SystemsAvailability.Text("OPTIONAL", "Yes — SKIP allowed"));
            }

            if (!string.IsNullOrWhiteSpace(step.Notes))
            {
                rows.Add(SystemsAvailability.Text("NOTES", step.Notes));
            }
        }

        if (activeIndex > 0)
        {
            var prev = selected.Steps[activeIndex - 1];
            rows.Add(SystemsAvailability.Text("PREV", prev.Label));
        }

        if (activeIndex >= 0 && activeIndex + 1 < selected.Steps.Count)
        {
            var next = selected.Steps[activeIndex + 1];
            rows.Add(SystemsAvailability.Text("NEXT", next.Label));
        }

        rows.Add(SystemsAvailability.Text("MODE", "Manual validation only"));

        for (var i = 0; i < selected.Steps.Count; i++)
        {
            var step = selected.Steps[i];
            var state = session.Steps[i].State;
            var opt = step.IsOptional ? " (opt)" : "";
            rows.Add(SystemsAvailability.Text(
                $"S{i + 1}",
                $"{step.Label}{opt} · {state}"));
        }

        return rows;
    }

    private static IReadOnlyList<SystemsDisplayRow> BuildStatusRows(
        IChecklistEngine engine,
        ChecklistAvailabilitySnapshot availability,
        ChecklistProgress progress,
        ChecklistDefinition? selected,
        ChecklistSession? session)
    {
        return
        [
            SystemsAvailability.Text("SOURCE", availability.SourceLabel),
            SystemsAvailability.Text("CATALOGUE", availability.CatalogEmpty ? "Empty" : availability.CatalogAvailable ? "Available" : "Invalid"),
            SystemsAvailability.Text("DEFINITIONS", engine.Catalog.Definitions.Count.ToString()),
            SystemsAvailability.Text("SELECTED", selected?.Title ?? "—", isAvailable: selected is not null),
            SystemsAvailability.Text("SESSION", availability.SessionState.ToString()),
            SystemsAvailability.Text("STATUS", availability.StatusLabel),
            SystemsAvailability.Text("COMPLETED", progress.CompletedCount.ToString()),
            SystemsAvailability.Text("SKIPPED", progress.SkippedCount.ToString()),
            SystemsAvailability.Text("PENDING", progress.PendingCount.ToString()),
            SystemsAvailability.Text("TOTAL", progress.TotalSteps.ToString()),
            SystemsAvailability.Text(
                "STARTED",
                session?.StartedAtUtc is { } s ? s.ToString("u") : "—",
                isAvailable: session?.StartedAtUtc is not null),
            SystemsAvailability.Text(
                "FINISHED",
                session?.CompletedAtUtc is { } c ? c.ToString("u") : "—",
                isAvailable: session?.CompletedAtUtc is not null),
            SystemsAvailability.Text("VALIDATION", "Manual only"),
            SystemsAvailability.Text("PERSISTENCE", "In-memory session (010.1)"),
        ];
    }
}
