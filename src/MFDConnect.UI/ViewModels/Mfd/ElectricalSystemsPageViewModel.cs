using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using MFDConnect.Core.Aircraft;
using MFDConnect.Shared.Contracts;
using MFDConnect.Shared.Models.Mfd;
using MFDConnect.Shared.Presentation;

namespace MFDConnect.UI.ViewModels.Mfd;

/// <summary>
/// ELECTRICAL — systems page over AircraftState.Systems.Electrical (009.7).
/// </summary>
public partial class ElectricalSystemsPageViewModel : ObservableObject, IDisposable
{
    private readonly IAircraftStateService _aircraft;
    private readonly IMfdNavigationService _navigation;
    private readonly IUiThreadMarshaler _ui;
    private readonly IDisposable _subscription;
    private bool _disposed;
    private readonly UiFrameGate _updates = new();
    private void QueueLatest(Action apply) => _updates.Offer(_ui, () => { if (!_disposed) apply(); });

    public ElectricalSystemsPageViewModel(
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

    public string PageTitle { get; } = "ELECTRICAL";

    public string PageSubtitle { get; } = "Systems · AircraftState.Systems.Electrical";

    public ObservableCollection<SystemsDisplayRow> Rows { get; }

    public IEnumerable<SystemsIndexedItemView> DisplayItems { get; private set; } = [];

    public ObservableCollection<SystemsIndexedItemView> Items { get; }

    [ObservableProperty]
    public partial ElectricalSystemsSection CurrentSection { get; set; } = ElectricalSystemsSection.Overview;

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
            case ElectricalSystemsActionIds.Overview:
                CurrentSection = ElectricalSystemsSection.Overview;
                break;
            case ElectricalSystemsActionIds.Sources:
                CurrentSection = ElectricalSystemsSection.Sources;
                break;
            case ElectricalSystemsActionIds.Buses:
                CurrentSection = ElectricalSystemsSection.Buses;
                break;
            case ElectricalSystemsActionIds.Status:
                CurrentSection = ElectricalSystemsSection.Status;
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

        var presentation = ElectricalSystemsProjector.Project(state?.Systems);
        StatusLabel = presentation.StatusLabel;

        SectionLabel = CurrentSection switch
        {
            ElectricalSystemsSection.Overview => "OVERVIEW",
            ElectricalSystemsSection.Sources => "SOURCES",
            ElectricalSystemsSection.Buses => "BUSES",
            ElectricalSystemsSection.Status => "STATUS",
            _ => "ELECTRICAL",
        };

        Rows.Clear();
        Items.Clear();
        DisplayItems = CurrentSection == ElectricalSystemsSection.Overview
            ? presentation.Sources.Select(SystemsIndexedItemView.From).ToArray()
            : Items;

        switch (CurrentSection)
        {
            case ElectricalSystemsSection.Sources:
                foreach (var source in presentation.Sources)
                {
                    Items.Add(SystemsIndexedItemView.From(source));
                }

                break;
            case ElectricalSystemsSection.Buses:
                foreach (var bus in presentation.Buses)
                {
                    Items.Add(SystemsIndexedItemView.From(bus));
                }

                break;
            case ElectricalSystemsSection.Status:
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
