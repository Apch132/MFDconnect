using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using MFDConnect.Core.Aircraft;
using MFDConnect.Shared.Contracts;
using MFDConnect.Shared.Models.Mfd;
using MFDConnect.Shared.Presentation;

namespace MFDConnect.UI.ViewModels.Mfd;

/// <summary>
/// AUTOPILOT — systems page over AircraftState.Systems.Autopilot (009.8).
/// </summary>
public partial class AutopilotSystemsPageViewModel : ObservableObject, IDisposable
{
    private readonly IAircraftStateService _aircraft;
    private readonly IMfdNavigationService _navigation;
    private readonly IUiThreadMarshaler _ui;
    private readonly IDisposable _subscription;
    private bool _disposed;
    private readonly UiFrameGate _updates = new();
    private void QueueLatest(Action apply) => _updates.Offer(_ui, () => { if (!_disposed) apply(); });

    public AutopilotSystemsPageViewModel(
        IAircraftStateService aircraft,
        IMfdNavigationService navigation,
        IUiThreadMarshaler ui)
    {
        _aircraft = aircraft ?? throw new ArgumentNullException(nameof(aircraft));
        _navigation = navigation ?? throw new ArgumentNullException(nameof(navigation));
        _ui = ui ?? throw new ArgumentNullException(nameof(ui));

        Rows = [];
        Items = [];

        ApplyAll();
        _subscription = _aircraft.Subscribe(_ => QueueLatest(ApplyAll));
        _navigation.PageActionInvoked += OnPageActionInvoked;
    }

    public string PageTitle { get; } = "AUTOPILOT";

    public string PageSubtitle { get; } = "Systems · AircraftState.Systems.Autopilot";

    public ObservableCollection<SystemsDisplayRow> Rows { get; }

    public ObservableCollection<SystemsIndexedItemView> Items { get; }

    [ObservableProperty]
    public partial AutopilotSystemsSection CurrentSection { get; set; } = AutopilotSystemsSection.Overview;

    [ObservableProperty]
    public partial string SectionLabel { get; set; } = "OVERVIEW";

    [ObservableProperty]
    public partial string ConnectionLabel { get; set; } = "Stopped";

    [ObservableProperty]
    public partial string StatusLabel { get; set; } = TelemetryDisplay.Placeholder;

    public void ApplyAction(string actionId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(actionId);

        switch (actionId)
        {
            case AutopilotSystemsActionIds.Overview:
                CurrentSection = AutopilotSystemsSection.Overview;
                break;
            case AutopilotSystemsActionIds.Modes:
                CurrentSection = AutopilotSystemsSection.Modes;
                break;
            case AutopilotSystemsActionIds.Targets:
                CurrentSection = AutopilotSystemsSection.Targets;
                break;
            case AutopilotSystemsActionIds.Status:
                CurrentSection = AutopilotSystemsSection.Status;
                break;
            default:
                return;
        }

        ApplyAll();
    }

    private void OnPageActionInvoked(object? sender, string actionId) =>
        _ui.Post(() => ApplyAction(actionId));

    private void ApplyAll()
    {
        var state = _aircraft.Current;
        ConnectionLabel = state?.Meta.ConnectionState.ToString()
            ?? _aircraft.ConnectionState.ToString();

        var presentation = AutopilotSystemsProjector.Project(state?.Systems);
        StatusLabel = presentation.StatusLabel;

        SectionLabel = CurrentSection switch
        {
            AutopilotSystemsSection.Overview => "OVERVIEW",
            AutopilotSystemsSection.Modes => "MODES",
            AutopilotSystemsSection.Targets => "TARGETS",
            AutopilotSystemsSection.Status => "STATUS",
            _ => "AUTOPILOT",
        };

        Rows.Clear();
        Items.Clear();

        switch (CurrentSection)
        {
            case AutopilotSystemsSection.Modes:
                foreach (var mode in presentation.Modes)
                {
                    Items.Add(SystemsIndexedItemView.From(mode));
                }

                break;
            case AutopilotSystemsSection.Targets:
                foreach (var row in presentation.TargetRows)
                {
                    Rows.Add(row);
                }

                break;
            case AutopilotSystemsSection.Status:
                foreach (var row in presentation.StatusRows)
                {
                    Rows.Add(row);
                }

                break;
            default:
                foreach (var row in presentation.OverviewRows)
                {
                    Rows.Add(row);
                }

                break;
        }
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _subscription.Dispose();
        _navigation.PageActionInvoked -= OnPageActionInvoked;
    }
}
