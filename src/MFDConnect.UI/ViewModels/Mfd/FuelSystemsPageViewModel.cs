using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using MFDConnect.Core.Aircraft;
using MFDConnect.Shared.Contracts;
using MFDConnect.Shared.Models.Mfd;
using MFDConnect.Shared.Presentation;

namespace MFDConnect.UI.ViewModels.Mfd;

/// <summary>
/// FUEL — systems page over AircraftState.Systems.Fuel + fuel range estimate (009.7 / 009.7A).
/// </summary>
public partial class FuelSystemsPageViewModel : ObservableObject, IDisposable
{
    private readonly IAircraftStateService _aircraft;
    private readonly IFuelConsumptionTracker _consumption;
    private readonly IMfdNavigationService _navigation;
    private readonly IUiThreadMarshaler _ui;
    private readonly IDisposable _subscription;
    private bool _disposed;
    private readonly UiFrameGate _updates = new();
    private void QueueLatest(Action apply) => _updates.Offer(_ui, () => { if (!_disposed) apply(); });

    public FuelSystemsPageViewModel(
        IAircraftStateService aircraft,
        IFuelConsumptionTracker consumption,
        IMfdNavigationService navigation,
        IUiThreadMarshaler ui)
    {
        _aircraft = aircraft ?? throw new ArgumentNullException(nameof(aircraft));
        _consumption = consumption ?? throw new ArgumentNullException(nameof(consumption));
        _navigation = navigation ?? throw new ArgumentNullException(nameof(navigation));
        _ui = ui ?? throw new ArgumentNullException(nameof(ui));

        Rows = [];
        Items = [];

        ApplyAll();
        _subscription = _aircraft.Subscribe(_ => QueueLatest(ApplyAll));
        _consumption.Changed += OnConsumptionChanged;
        _navigation.PageActionInvoked += OnPageActionInvoked;
    }

    public string PageTitle { get; } = "FUEL";

    public string PageSubtitle { get; } = "Systems · AircraftState.Systems.Fuel";

    public ObservableCollection<SystemsDisplayRow> Rows { get; }

    public IEnumerable<SystemsIndexedItemView> DisplayItems { get; private set; } = [];

    public ObservableCollection<SystemsIndexedItemView> Items { get; }

    [ObservableProperty]
    public partial FuelSystemsSection CurrentSection { get; set; } = FuelSystemsSection.Overview;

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
            case FuelSystemsActionIds.Overview:
                CurrentSection = FuelSystemsSection.Overview;
                break;
            case FuelSystemsActionIds.Tanks:
                CurrentSection = FuelSystemsSection.Tanks;
                break;
            case FuelSystemsActionIds.Flow:
                CurrentSection = FuelSystemsSection.Flow;
                break;
            case FuelSystemsActionIds.Range:
                CurrentSection = FuelSystemsSection.Range;
                break;
            case FuelSystemsActionIds.Status:
                CurrentSection = FuelSystemsSection.Status;
                break;
            default:
                return;
        }

        ApplyAll();
    }

    private void OnPageActionInvoked(object? sender, string actionId) =>
        _ui.Post(() => ApplyAction(actionId));

    private void OnConsumptionChanged(object? sender, EventArgs e) =>
        QueueLatest(ApplyAll);

    private void ApplyAll()
    {
        var state = _aircraft.Current;
        ConnectionLabel = state?.Meta.ConnectionState.ToString()
            ?? _aircraft.ConnectionState.ToString();

        var presentation = FuelSystemsProjector.Project(state?.Systems, _consumption.Snapshot);
        StatusLabel = presentation.StatusLabel;

        SectionLabel = CurrentSection switch
        {
            FuelSystemsSection.Overview => "OVERVIEW",
            FuelSystemsSection.Tanks => "TANKS",
            FuelSystemsSection.Flow => "FLOW",
            FuelSystemsSection.Range => "RANGE",
            FuelSystemsSection.Status => "STATUS",
            _ => "FUEL",
        };

        Rows.Clear();
        Items.Clear();
        DisplayItems = CurrentSection == FuelSystemsSection.Overview
            ? presentation.Tanks.Select(SystemsIndexedItemView.From).ToArray()
            : Items;

        switch (CurrentSection)
        {
            case FuelSystemsSection.Tanks:
                foreach (var tank in presentation.Tanks)
                {
                    Items.Add(SystemsIndexedItemView.From(tank));
                }

                break;
            case FuelSystemsSection.Flow:
                foreach (var row in presentation.FlowRows)
                {
                    Rows.Add(row);
                }

                break;
            case FuelSystemsSection.Range:
                foreach (var row in presentation.RangeRows)
                {
                    Rows.Add(row);
                }

                break;
            case FuelSystemsSection.Status:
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
        _consumption.Changed -= OnConsumptionChanged;
        _navigation.PageActionInvoked -= OnPageActionInvoked;
    }
}
