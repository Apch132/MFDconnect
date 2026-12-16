using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using MFDConnect.Core.Aircraft;
using MFDConnect.Shared.Contracts;
using MFDConnect.Shared.Models.Mfd;
using MFDConnect.Shared.Presentation;

namespace MFDConnect.UI.ViewModels.Mfd;

/// <summary>
/// GEAR — systems page over AircraftState Systems + flight phase (009.7).
/// </summary>
public partial class GearSystemsPageViewModel : ObservableObject, IDisposable
{
    private readonly IAircraftStateService _aircraft;
    private readonly IMfdNavigationService _navigation;
    private readonly IUiThreadMarshaler _ui;
    private readonly IDisposable _subscription;
    private bool _disposed;
    private readonly UiFrameGate _updates = new();
    private void QueueLatest(Action apply) => _updates.Offer(_ui, () => { if (!_disposed) apply(); });

    public GearSystemsPageViewModel(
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

    public string PageTitle { get; } = "GEAR";

    public string PageSubtitle { get; } = "Systems · Gear / Brakes + surface";

    public ObservableCollection<SystemsDisplayRow> Rows { get; }

    public IEnumerable<SystemsIndexedItemView> DisplayItems { get; private set; } = [];

    public ObservableCollection<SystemsIndexedItemView> Items { get; }

    [ObservableProperty]
    public partial GearSystemsSection CurrentSection { get; set; } = GearSystemsSection.Overview;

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
            case GearSystemsActionIds.Overview:
                CurrentSection = GearSystemsSection.Overview;
                break;
            case GearSystemsActionIds.Gear:
                CurrentSection = GearSystemsSection.Gear;
                break;
            case GearSystemsActionIds.Brakes:
                CurrentSection = GearSystemsSection.Brakes;
                break;
            case GearSystemsActionIds.Status:
                CurrentSection = GearSystemsSection.Status;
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

        var presentation = GearSystemsProjector.Project(state);
        StatusLabel = presentation.StatusLabel;

        SectionLabel = CurrentSection switch
        {
            GearSystemsSection.Overview => "OVERVIEW",
            GearSystemsSection.Gear => "GEAR",
            GearSystemsSection.Brakes => "BRAKES",
            GearSystemsSection.Status => "STATUS",
            _ => "GEAR",
        };

        Rows.Clear();
        Items.Clear();
        DisplayItems = CurrentSection == GearSystemsSection.Overview
            ? presentation.Legs.Select(SystemsIndexedItemView.From).ToArray()
            : Items;

        switch (CurrentSection)
        {
            case GearSystemsSection.Gear:
                foreach (var leg in presentation.Legs)
                {
                    Items.Add(SystemsIndexedItemView.From(leg));
                }

                break;
            case GearSystemsSection.Brakes:
                foreach (var row in presentation.BrakeRows)
                {
                    Rows.Add(row);
                }

                break;
            case GearSystemsSection.Status:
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
