using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using MFDConnect.Core.Checklist;
using MFDConnect.Shared.Contracts;
using MFDConnect.Shared.Models.Mfd;
using MFDConnect.Shared.Presentation;

namespace MFDConnect.UI.ViewModels.Mfd;

/// <summary>
/// CHECKLIST — presentation adapter over <see cref="IChecklistEngine"/> (010.1).
/// Business rules stay in the engine; this ViewModel only maps actions and rows.
/// </summary>
public partial class ChecklistPageViewModel : ObservableObject, IDisposable
{
    private readonly IChecklistEngine _engine;
    private readonly IMfdNavigationService _navigation;
    private readonly IUiThreadMarshaler _ui;
    private readonly INativeChecklistSource? _native;
    private bool _disposed;
    private bool _attached;

    public ChecklistPageViewModel(
        IChecklistEngine engine,
        IMfdNavigationService navigation,
        IUiThreadMarshaler ui,
        INativeChecklistSource? native = null)
    {
        _engine = engine ?? throw new ArgumentNullException(nameof(engine));
        _navigation = navigation ?? throw new ArgumentNullException(nameof(navigation));
        _ui = ui ?? throw new ArgumentNullException(nameof(ui));

        _native = native;
        Rows = [];

        ApplyAll();
        if (_native is null) Attach();
    }

    public string PageTitle { get; } = "CHECKLIST";

    public string PageSubtitle => _native is null ? "DEMO catalogue · manual validation · in-memory session" : "MSFS native · synchronized checklist";

    public ObservableCollection<SystemsDisplayRow> Rows { get; }

    [ObservableProperty]
    public partial ChecklistSection CurrentSection { get; set; } = ChecklistSection.List;

    [ObservableProperty]
    public partial string SectionLabel { get; set; } = "LIST";

    [ObservableProperty]
    public partial string StatusLabel { get; set; } = "Catalogue available";

    [ObservableProperty]
    public partial string SourceLabel { get; set; } = "DEMO";

    public void Attach()
    {
        if (_disposed || _attached) return;
        _attached = true;
        _engine.Changed += OnEngineChanged;
        _navigation.PageActionInvoked += OnPageActionInvoked;
        _navigation.Navigated += OnNavigated;
        OnNavigated(null,EventArgs.Empty);
        ApplyAll();
    }

    public void Detach()
    {
        if (!_attached) return;
        _attached = false;
        _native?.Release(this);
        _engine.Changed -= OnEngineChanged;
        _navigation.PageActionInvoked -= OnPageActionInvoked;
        _navigation.Navigated -= OnNavigated;
    }

    public void ApplyAction(string actionId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(actionId);

        if (_native is not null)
        {
            ApplyNativeAction(actionId);
            ApplyAll();
            return;
        }

        switch (actionId)
        {
            case ChecklistActionIds.Open:
            case ChecklistActionIds.List:
                CurrentSection = ChecklistSection.List;
                break;
            case ChecklistActionIds.Active:
                CurrentSection = ChecklistSection.Active;
                break;
            case ChecklistActionIds.Status:
                CurrentSection = ChecklistSection.Status;
                break;
            case ChecklistActionIds.Up:
                _engine.MoveListCursor(-1);
                break;
            case ChecklistActionIds.Down:
                _engine.MoveListCursor(1);
                break;
            case ChecklistActionIds.Select:
                _engine.SelectCurrent();
                CurrentSection = ChecklistSection.Active;
                break;
            case ChecklistActionIds.Start:
                _engine.Start();
                CurrentSection = ChecklistSection.Active;
                break;
            case ChecklistActionIds.Complete:
                _engine.CompleteActiveStep();
                CurrentSection = ChecklistSection.Active;
                break;
            case ChecklistActionIds.Skip:
                _engine.SkipActiveStep();
                CurrentSection = ChecklistSection.Active;
                break;
            case ChecklistActionIds.Previous:
                _engine.PreviousStep();
                CurrentSection = ChecklistSection.Active;
                break;
            case ChecklistActionIds.Reset:
                _engine.Reset();
                break;
            default:
                return;
        }

        ApplyAll();
    }

    private void ApplyNativeAction(string actionId)
    {
        bool active = CurrentSection == ChecklistSection.Active;
        bool list = CurrentSection == ChecklistSection.List;
        switch (actionId)
        {
            case ChecklistActionIds.Open:
            case ChecklistActionIds.List:
                CurrentSection = ChecklistSection.List;
                break;
            case ChecklistActionIds.Active:
            case ChecklistActionIds.Start:
                if (_engine.Start()) CurrentSection = ChecklistSection.Active;
                break;
            case ChecklistActionIds.Status:
                CurrentSection = ChecklistSection.Status;
                break;
            case ChecklistActionIds.Up:
                if (active) _engine.MoveStepCursor(-1);
                else if (list) _engine.MoveListCursor(-1);
                break;
            case ChecklistActionIds.Down:
                if (active) _engine.MoveStepCursor(1);
                else if (list) _engine.MoveListCursor(1);
                break;
            case ChecklistActionIds.Select:
                if (list && _engine.SelectCurrent() && _engine.Start())
                    CurrentSection = ChecklistSection.Active;
                else if (active) _native!.SetCurrentStepChecked();
                break;
            case ChecklistActionIds.Complete:
                if (active) _native!.SetCurrentStepChecked(true);
                break;
            case ChecklistActionIds.Previous:
                if (active) _engine.MoveStepCursor(-1);
                break;
            case ChecklistActionIds.Reset:
                // No bulk reset command in synchronized mode.
                break;
            // Native imported rows are required; SKIP cannot silently validate one.
        }
    }

    private void OnNavigated(object? sender,EventArgs e)
    {
        if (_native is null) return;
        if (!_disposed && _attached && _navigation.CurrentPage == MfdPageKey.Checklist) _native.Request(this);
        else _native.Release(this);
    }

    private void OnPageActionInvoked(object? sender, string actionId) =>
        _ui.Post(() => { if (!_disposed && _attached && _navigation.CurrentPage == MfdPageKey.Checklist) ApplyAction(actionId); });

    private void OnEngineChanged(object? sender, EventArgs e) =>
        _ui.Post(() => { if (!_disposed && _attached) ApplyAll(); });

    private void ApplyAll()
    {
        var presentation = ChecklistPresentationProjector.Project(_engine, CurrentSection);
        SectionLabel = presentation.SectionLabel;
        StatusLabel = _native is not null && _engine.Catalog.Definitions.Count > 0
            ? $"{presentation.StatusLabel} · {_native.Status}" : presentation.StatusLabel;
        SourceLabel = presentation.SourceLabel;

        Rows.Clear();
        var source = CurrentSection switch
        {
            ChecklistSection.Active => presentation.ActiveRows,
            ChecklistSection.Status => presentation.StatusRows,
            _ => presentation.ListRows,
        };

        foreach (var row in source)
        {
            Rows.Add(row);
        }
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        Detach();
    }
}
