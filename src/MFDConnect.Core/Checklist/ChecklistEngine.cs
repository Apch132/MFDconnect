using MFDConnect.Shared.Contracts;
using MFDConnect.Shared.Models.Checklist;

namespace MFDConnect.Core.Checklist;

/// <summary>
/// In-memory checklist engine (010.1). Manual validation only — no SimConnect rules.
/// </summary>
public sealed class ChecklistEngine : IChecklistEngine
{
    private ChecklistCatalog _catalog;
    private string? _selectedId;
    private ChecklistSession? _session;
    private int _listCursorIndex;
    private readonly Dictionary<string,ChecklistSession> _nativeSessions = new(StringComparer.Ordinal);
    private bool NativeCatalog => _catalog.Id == "msfs.native";

    public ChecklistEngine()
        : this(DemoChecklistCatalog.Create())
    {
    }

    public ChecklistEngine(ChecklistCatalog catalog)
    {
        _catalog = catalog ?? throw new ArgumentNullException(nameof(catalog));
        _listCursorIndex = 0;
        if (_catalog.Definitions.Count > 0 && IsValidDefinition(_catalog.Definitions[0]))
        {
            _selectedId = _catalog.Definitions[0].Id;
        }
    }

    public ChecklistCatalog Catalog => _catalog;

    public ChecklistDefinition? SelectedDefinition =>
        FindDefinition(_selectedId);

    public ChecklistSession? Session => _session;

    public int ListCursorIndex => _listCursorIndex;

    public ChecklistProgress Progress => ComputeProgress(_session, SelectedDefinition);

    public ChecklistAvailabilitySnapshot Availability => BuildAvailability();

    public event EventHandler? Changed;

    public void LoadCatalog(ChecklistCatalog catalog)
    {
        ArgumentNullException.ThrowIfNull(catalog);

        _catalog = catalog;
        _nativeSessions.Clear();
        _session = null;
        _listCursorIndex = 0;
        _selectedId = null;

        if (_catalog.Definitions.Count > 0 && IsValidDefinition(_catalog.Definitions[0]))
        {
            _selectedId = _catalog.Definitions[0].Id;
        }

        RaiseChanged();
    }

    public void ApplyNativeSnapshot(ChecklistCatalog catalog)
    {
        ArgumentNullException.ThrowIfNull(catalog);
        if (catalog.Id != "msfs.native" || catalog.Version != "2")
            throw new ArgumentException("Expected native v2 snapshot", nameof(catalog));
        var cursorId = _catalog.Definitions.ElementAtOrDefault(_listCursorIndex)?.Id;
        if (_session is not null) _nativeSessions[_session.ChecklistId] = _session;
        var previous = new Dictionary<string,ChecklistSession>(_nativeSessions,StringComparer.Ordinal);
        _catalog = catalog;
        _nativeSessions.Clear();
        foreach (var def in catalog.Definitions.Where(IsValidDefinition))
        {
            previous.TryGetValue(def.Id,out var prior);
            var priorStep = prior is not null && prior.ActiveStepIndex >= 0 && prior.ActiveStepIndex < prior.Steps.Count
                ? prior.Steps[prior.ActiveStepIndex].StepId : null;
            int cursor = Math.Max(0,def.Steps.ToList().FindIndex(step=>step.Id==priorStep));
            var steps = def.Steps.Select((step,i)=>new ChecklistStepRuntime(step.Id,
                step.NativeSkipped ? ChecklistStepState.Skipped :
                step.NativeChecked == true ? ChecklistStepState.Completed :
                step.NativeChecked is null ? ChecklistStepState.Unknown :
                i == cursor ? ChecklistStepState.Active : ChecklistStepState.Pending)).ToArray();
            bool done = steps.All(step=>step.State is ChecklistStepState.Completed or ChecklistStepState.Skipped);
            _nativeSessions[def.Id]=new(def.Id,done?ChecklistSessionState.Completed:ChecklistSessionState.InProgress,
                steps,cursor,prior?.StartedAtUtc,done?prior?.CompletedAtUtc??DateTimeOffset.UtcNow:null);
        }
        if (FindDefinition(_selectedId) is null) _selectedId=catalog.Definitions.FirstOrDefault()?.Id;
        _session=_selectedId is null?null:_nativeSessions.GetValueOrDefault(_selectedId);
        int index=cursorId is null?-1:IndexOf(cursorId);
        _listCursorIndex=index>=0?index:Math.Max(0,_selectedId is null?-1:IndexOf(_selectedId));
        RaiseChanged();
    }

    public bool Select(string checklistId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(checklistId);

        var definition = FindDefinition(checklistId);
        if (definition is null || !IsValidDefinition(definition))
        {
            return false;
        }

        var index = IndexOf(checklistId);
        if (index < 0)
        {
            return false;
        }

        if (string.Equals(_selectedId, checklistId, StringComparison.Ordinal)
            && _session is not null
            && string.Equals(_session.ChecklistId, checklistId, StringComparison.Ordinal))
        {
            _listCursorIndex = index;
            RaiseChanged();
            return true;
        }

        if (NativeCatalog && _session is not null)
            _nativeSessions[_session.ChecklistId] = _session;
        _selectedId = checklistId;
        _listCursorIndex = index;
        _session = NativeCatalog ? _nativeSessions.GetValueOrDefault(checklistId) : null;
        RaiseChanged();
        return true;
    }

    public bool SelectCurrent()
    {
        if (_catalog.Definitions.Count == 0)
        {
            return false;
        }

        var clamped = Math.Clamp(_listCursorIndex, 0, _catalog.Definitions.Count - 1);
        return Select(_catalog.Definitions[clamped].Id);
    }

    public bool MoveListCursor(int delta)
    {
        if (_catalog.Definitions.Count == 0 || delta == 0)
        {
            return false;
        }

        var next = Math.Clamp(_listCursorIndex + delta, 0, _catalog.Definitions.Count - 1);
        if (next == _listCursorIndex)
        {
            return false;
        }

        _listCursorIndex = next;
        RaiseChanged();
        return true;
    }

    public bool Start()
    {
        var definition = SelectedDefinition;
        if (definition is null || !IsValidDefinition(definition))
        {
            return false;
        }

        if (_session is not null
            && string.Equals(_session.ChecklistId, definition.Id, StringComparison.Ordinal)
            && _session.State == ChecklistSessionState.InProgress)
        {
            return true;
        }

        if (_session is not null
            && string.Equals(_session.ChecklistId, definition.Id, StringComparison.Ordinal)
            && _session.State == ChecklistSessionState.Completed)
        {
            if (NativeCatalog) return true; // Explicit RESET only.
            // Resume completed → restart from first step.
            _session = CreateSession(definition, DateTimeOffset.UtcNow);
            RaiseChanged();
            return true;
        }

        _session = CreateSession(definition, DateTimeOffset.UtcNow);
        RaiseChanged();
        return true;
    }

    public bool MoveStepCursor(int delta)
    {
        if (!TryGetMutableSession(out _, out var session, out var steps, out var current) || delta == 0)
            return false;
        int next = (int)Math.Clamp((long)current + delta, 0, steps.Count - 1);
        if (next == current) return false;
        UpdateCursorSession(session, steps, next);
        return true;
    }

    public bool SetCurrentStepChecked(bool? value = null)
    {
        if (NativeCatalog && _catalog.Version == "2") return false; // Native confirmation only.
        if (!TryGetMutableSession(out _, out var session, out var steps, out var index))
            return false;
        bool wasChecked = steps[index].State == ChecklistStepState.Completed;
        bool check = value ?? !wasChecked;
        if (check == wasChecked && steps[index].State != ChecklistStepState.Skipped) return false;
        steps[index] = steps[index] with { State = check ? ChecklistStepState.Completed : ChecklistStepState.Pending };
        UpdateCursorSession(session, steps, index);
        return true;
    }

    private void UpdateCursorSession(ChecklistSession session, List<ChecklistStepRuntime> steps, int cursor)
    {
        // Active is a presentation marker, not a completion state.
        for (int i = 0; i < steps.Count; i++)
            if (steps[i].State == ChecklistStepState.Active)
                steps[i] = steps[i] with { State = ChecklistStepState.Pending };
        bool done = steps.All(step => step.State is ChecklistStepState.Completed or ChecklistStepState.Skipped);
        if (steps[cursor].State == ChecklistStepState.Pending)
            steps[cursor] = steps[cursor] with { State = ChecklistStepState.Active };
        _session = session with
        {
            Steps = steps,
            ActiveStepIndex = cursor,
            State = done ? ChecklistSessionState.Completed : ChecklistSessionState.InProgress,
            CompletedAtUtc = done ? session.CompletedAtUtc ?? DateTimeOffset.UtcNow : null,
        };
        RaiseChanged();
    }

    public bool CompleteActiveStep()
    {
        if (NativeCatalog && _catalog.Version == "2") return false;
        if (!TryGetMutableSession(out var definition, out var session, out var steps, out var activeIndex))
        {
            return false;
        }

        if (session.State != ChecklistSessionState.InProgress)
        {
            return false;
        }

        steps[activeIndex] = steps[activeIndex] with { State = ChecklistStepState.Completed };
        AdvanceOrComplete(definition, steps, session.StartedAtUtc);
        return true;
    }

    public bool SkipActiveStep()
    {
        if (NativeCatalog && _catalog.Version == "2") return false;
        if (!TryGetMutableSession(out var definition, out var session, out var steps, out var activeIndex))
        {
            return false;
        }

        if (session.State != ChecklistSessionState.InProgress)
        {
            return false;
        }

        var stepDef = definition.Steps[activeIndex];
        if (!stepDef.IsOptional)
        {
            return false;
        }

        steps[activeIndex] = steps[activeIndex] with { State = ChecklistStepState.Skipped };
        AdvanceOrComplete(definition, steps, session.StartedAtUtc);
        return true;
    }

    public bool PreviousStep()
    {
        if (NativeCatalog && _catalog.Version == "2") return MoveStepCursor(-1);
        if (!TryGetMutableSession(out _, out var session, out var steps, out var activeIndex))
        {
            return false;
        }

        if (session.State == ChecklistSessionState.NotStarted)
        {
            return false;
        }

        if (session.State == ChecklistSessionState.Completed)
        {
            // Re-open last step as Active.
            var last = steps.Count - 1;
            steps[last] = steps[last] with { State = ChecklistStepState.Active };
            _session = session with
            {
                State = ChecklistSessionState.InProgress,
                Steps = steps,
                ActiveStepIndex = last,
                CompletedAtUtc = null,
            };
            RaiseChanged();
            return true;
        }

        if (activeIndex <= 0)
        {
            return false;
        }

        steps[activeIndex] = steps[activeIndex] with { State = ChecklistStepState.Pending };
        var prev = activeIndex - 1;
        steps[prev] = steps[prev] with { State = ChecklistStepState.Active };
        _session = session with
        {
            State = ChecklistSessionState.InProgress,
            Steps = steps,
            ActiveStepIndex = prev,
            CompletedAtUtc = null,
        };
        RaiseChanged();
        return true;
    }

    public void Reset()
    {
        if (NativeCatalog && _catalog.Version == "2") return; // No bulk native mutation.
        if (NativeCatalog && _selectedId is not null) _nativeSessions.Remove(_selectedId);
        _session = null;
        RaiseChanged();
    }

    private void AdvanceOrComplete(
        ChecklistDefinition definition,
        List<ChecklistStepRuntime> steps,
        DateTimeOffset? startedAtUtc)
    {
        var next = FindNextPendingIndex(steps, fromExclusive: -1);
        if (next < 0)
        {
            _session = new ChecklistSession(
                ChecklistId: definition.Id,
                State: ChecklistSessionState.Completed,
                Steps: steps,
                ActiveStepIndex: Math.Max(0, steps.Count - 1),
                StartedAtUtc: startedAtUtc,
                CompletedAtUtc: DateTimeOffset.UtcNow);
        }
        else
        {
            steps[next] = steps[next] with { State = ChecklistStepState.Active };
            _session = new ChecklistSession(
                ChecklistId: definition.Id,
                State: ChecklistSessionState.InProgress,
                Steps: steps,
                ActiveStepIndex: next,
                StartedAtUtc: startedAtUtc,
                CompletedAtUtc: null);
        }

        RaiseChanged();
    }

    private bool TryGetMutableSession(
        out ChecklistDefinition definition,
        out ChecklistSession session,
        out List<ChecklistStepRuntime> steps,
        out int activeIndex)
    {
        definition = SelectedDefinition!;
        session = _session!;
        steps = [];
        activeIndex = -1;

        if (definition is null || !IsValidDefinition(definition) || _session is null)
        {
            return false;
        }

        if (!string.Equals(_session.ChecklistId, definition.Id, StringComparison.Ordinal))
        {
            return false;
        }

        session = _session;
        steps = _session.Steps.ToList();
        activeIndex = _session.ActiveStepIndex;
        if (activeIndex < 0 || activeIndex >= steps.Count)
        {
            return false;
        }

        return true;
    }

    private static ChecklistSession CreateSession(ChecklistDefinition definition, DateTimeOffset startedAtUtc)
    {
        var steps = definition.Steps
            .Select((s, i) => new ChecklistStepRuntime(
                s.Id,
                i == 0 ? ChecklistStepState.Active : ChecklistStepState.Pending))
            .ToList();

        return new ChecklistSession(
            ChecklistId: definition.Id,
            State: ChecklistSessionState.InProgress,
            Steps: steps,
            ActiveStepIndex: 0,
            StartedAtUtc: startedAtUtc,
            CompletedAtUtc: null);
    }

    private static int FindNextPendingIndex(IReadOnlyList<ChecklistStepRuntime> steps, int fromExclusive)
    {
        for (var i = Math.Max(0, fromExclusive + 1); i < steps.Count; i++)
        {
            if (steps[i].State is ChecklistStepState.Pending or ChecklistStepState.Active)
            {
                // After completing/skipping, Active was already rewritten; look for Pending.
                if (steps[i].State == ChecklistStepState.Pending)
                {
                    return i;
                }
            }
        }

        for (var i = 0; i < steps.Count; i++)
        {
            if (steps[i].State == ChecklistStepState.Pending)
            {
                return i;
            }
        }

        return -1;
    }

    private ChecklistDefinition? FindDefinition(string? id)
    {
        if (string.IsNullOrWhiteSpace(id))
        {
            return null;
        }

        return _catalog.Definitions.FirstOrDefault(d =>
            string.Equals(d.Id, id, StringComparison.Ordinal));
    }

    private int IndexOf(string checklistId)
    {
        for (var i = 0; i < _catalog.Definitions.Count; i++)
        {
            if (string.Equals(_catalog.Definitions[i].Id, checklistId, StringComparison.Ordinal))
            {
                return i;
            }
        }

        return -1;
    }

    private ChecklistAvailabilitySnapshot BuildAvailability()
    {
        var empty = _catalog.Definitions.Count == 0;
        var invalid = _catalog.Definitions.Any(d => !IsValidDefinition(d));
        var available = !empty && !invalid;
        var hasSelection = SelectedDefinition is not null && IsValidDefinition(SelectedDefinition);
        var sessionState = _session?.State ?? ChecklistSessionState.NotStarted;

        var status = empty
            ? "Catalogue empty"
            : invalid
                ? "Invalid definition"
                : !hasSelection
                    ? "No checklist selected"
                    : sessionState switch
                    {
                        ChecklistSessionState.InProgress => "Session active",
                        ChecklistSessionState.Completed => "Session completed",
                        _ => "Catalogue available",
                    };

        return new ChecklistAvailabilitySnapshot(
            CatalogAvailable: available,
            CatalogEmpty: empty,
            HasInvalidDefinition: invalid,
            HasSelection: hasSelection,
            SessionState: sessionState,
            SourceLabel: _catalog.SourceLabel,
            StatusLabel: status);
    }

    internal static bool IsValidDefinition(ChecklistDefinition definition) =>
        !string.IsNullOrWhiteSpace(definition.Id)
        && !string.IsNullOrWhiteSpace(definition.Title)
        && definition.Steps.Count > 0
        && definition.Steps.All(s =>
            !string.IsNullOrWhiteSpace(s.Id) && !string.IsNullOrWhiteSpace(s.Label));

    internal static ChecklistProgress ComputeProgress(
        ChecklistSession? session,
        ChecklistDefinition? definition)
    {
        var total = definition?.Steps.Count ?? session?.Steps.Count ?? 0;
        if (session is null || total == 0)
        {
            return new ChecklistProgress(total, 0, 0, total, -1, 0);
        }

        var completed = session.Steps.Count(s => s.State == ChecklistStepState.Completed);
        var skipped = session.Steps.Count(s => s.State == ChecklistStepState.Skipped);
        var pending = session.Steps.Count(s =>
            s.State is ChecklistStepState.Pending or ChecklistStepState.Active or ChecklistStepState.Unknown);
        var done = completed + skipped;
        var fraction = total == 0 ? 0 : (double)done / total;

        return new ChecklistProgress(
            TotalSteps: total,
            CompletedCount: completed,
            SkippedCount: skipped,
            PendingCount: pending,
            ActiveIndex: session.ActiveStepIndex,
            FractionComplete: fraction);
    }

    private void RaiseChanged() => Changed?.Invoke(this, EventArgs.Empty);
}
