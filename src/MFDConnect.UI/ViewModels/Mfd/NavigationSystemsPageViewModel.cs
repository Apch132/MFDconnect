using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using MFDConnect.Core.Aircraft;
using MFDConnect.Shared.Contracts;
using MFDConnect.Shared.Models.Mfd;
using MFDConnect.Shared.Presentation;

namespace MFDConnect.UI.ViewModels.Mfd;

/// <summary>
/// HSI / NAVIGATION — page over AircraftState facets + Systems.Radios instrument crumbs (009.9).
/// </summary>
public partial class NavigationSystemsPageViewModel : ObservableObject, IDisposable
{
    private readonly IAircraftStateService _aircraft;
    private readonly IMfdNavigationService _navigation;
    private readonly IUiThreadMarshaler _ui;
    private readonly IDisposable _subscription;
    private bool _disposed;
    private readonly UiFrameGate _updates = new();
    private void QueueLatest(Action apply) => _updates.Offer(_ui, () => { if (!_disposed) apply(); });

    public NavigationSystemsPageViewModel(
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

    public string PageTitle { get; } = "HSI / NAV";

    public string PageSubtitle { get; } = "Navigation · AircraftState + Systems.Radios";

    public ObservableCollection<SystemsDisplayRow> Rows { get; }

    public ObservableCollection<SystemsIndexedItemView> Items { get; }

    [ObservableProperty]
    public partial NavigationSystemsSection CurrentSection { get; set; } = NavigationSystemsSection.Overview;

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
            case NavigationSystemsActionIds.Overview:
                CurrentSection = NavigationSystemsSection.Overview;
                break;
            case NavigationSystemsActionIds.Hsi:
                CurrentSection = NavigationSystemsSection.Hsi;
                break;
            case NavigationSystemsActionIds.Navigation:
                CurrentSection = NavigationSystemsSection.Navigation;
                break;
            case NavigationSystemsActionIds.Cdi:
                CurrentSection = NavigationSystemsSection.Cdi;
                break;
            case NavigationSystemsActionIds.Waypoint:
                CurrentSection = NavigationSystemsSection.Waypoint;
                break;
            case NavigationSystemsActionIds.Wind:
                CurrentSection = NavigationSystemsSection.Wind;
                break;
            case NavigationSystemsActionIds.Status:
                CurrentSection = NavigationSystemsSection.Status;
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

        var presentation = NavigationSystemsProjector.Project(state);
        StatusLabel = presentation.StatusLabel;

        SectionLabel = CurrentSection switch
        {
            NavigationSystemsSection.Overview => "OVERVIEW",
            NavigationSystemsSection.Hsi => "HSI",
            NavigationSystemsSection.Navigation => "NAVIGATION",
            NavigationSystemsSection.Cdi => "CDI",
            NavigationSystemsSection.Waypoint => "WAYPOINT",
            NavigationSystemsSection.Wind => "WIND",
            NavigationSystemsSection.Status => "STATUS",
            _ => "HSI",
        };

        Rows.Clear();
        Items.Clear();

        switch (CurrentSection)
        {
            case NavigationSystemsSection.Hsi:
                foreach (var row in presentation.HsiRows)
                {
                    Rows.Add(row);
                }

                break;
            case NavigationSystemsSection.Navigation:
                foreach (var row in presentation.NavigationRows)
                {
                    Rows.Add(row);
                }

                foreach (var source in presentation.NavSources)
                {
                    Items.Add(SystemsIndexedItemView.From(source));
                }

                break;
            case NavigationSystemsSection.Cdi:
                foreach (var row in presentation.CdiRows)
                {
                    Rows.Add(row);
                }

                break;
            case NavigationSystemsSection.Waypoint:
                foreach (var row in presentation.WaypointRows)
                {
                    Rows.Add(row);
                }

                break;
            case NavigationSystemsSection.Wind:
                foreach (var row in presentation.WindRows)
                {
                    Rows.Add(row);
                }

                break;
            case NavigationSystemsSection.Status:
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
