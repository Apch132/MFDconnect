using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using MFDConnect.Core.Aircraft;
using MFDConnect.Shared.Contracts;
using MFDConnect.Shared.Models.Mfd;
using MFDConnect.Shared.Presentation;

namespace MFDConnect.UI.ViewModels.Mfd;

/// <summary>
/// RADIO — systems page over AircraftState.Systems.Radios (009.8).
/// </summary>
public partial class RadiosSystemsPageViewModel : ObservableObject, IDisposable
{
    private readonly IAircraftStateService _aircraft;
    private readonly IMfdNavigationService _navigation;
    private readonly IUiThreadMarshaler _ui;
    private readonly IDisposable _subscription;
    private bool _disposed;
    private readonly UiFrameGate _updates = new();
    private void QueueLatest(Action apply) => _updates.Offer(_ui, () => { if (!_disposed) apply(); });

    public RadiosSystemsPageViewModel(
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

    public string PageTitle { get; } = "RADIO";

    public string PageSubtitle { get; } = "Systems · AircraftState.Systems.Radios";

    public ObservableCollection<SystemsDisplayRow> Rows { get; }

    public ObservableCollection<SystemsIndexedItemView> Items { get; }

    [ObservableProperty]
    public partial RadiosSystemsSection CurrentSection { get; set; } = RadiosSystemsSection.Overview;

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
            case RadiosSystemsActionIds.Overview:
                CurrentSection = RadiosSystemsSection.Overview;
                break;
            case RadiosSystemsActionIds.Com:
                CurrentSection = RadiosSystemsSection.Com;
                break;
            case RadiosSystemsActionIds.Nav:
                CurrentSection = RadiosSystemsSection.Nav;
                break;
            case RadiosSystemsActionIds.Xpdr:
                CurrentSection = RadiosSystemsSection.Xpdr;
                break;
            case RadiosSystemsActionIds.Status:
                CurrentSection = RadiosSystemsSection.Status;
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

        var presentation = RadiosSystemsProjector.Project(state?.Systems);
        StatusLabel = presentation.StatusLabel;

        SectionLabel = CurrentSection switch
        {
            RadiosSystemsSection.Overview => "OVERVIEW",
            RadiosSystemsSection.Com => "COM",
            RadiosSystemsSection.Nav => "NAV",
            RadiosSystemsSection.Xpdr => "XPDR",
            RadiosSystemsSection.Status => "STATUS",
            _ => "RADIO",
        };

        Rows.Clear();
        Items.Clear();

        switch (CurrentSection)
        {
            case RadiosSystemsSection.Com:
                foreach (var radio in presentation.ComRadios)
                {
                    Items.Add(SystemsIndexedItemView.From(radio));
                }

                break;
            case RadiosSystemsSection.Nav:
                foreach (var radio in presentation.NavRadios)
                {
                    Items.Add(SystemsIndexedItemView.From(radio));
                }

                break;
            case RadiosSystemsSection.Xpdr:
                foreach (var row in presentation.XpdrRows)
                {
                    Rows.Add(row);
                }

                break;
            case RadiosSystemsSection.Status:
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
