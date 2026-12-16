using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using MFDConnect.Core.Aircraft;
using MFDConnect.Shared.Contracts;
using MFDConnect.Shared.Models.Mfd;
using MFDConnect.Shared.Presentation;

namespace MFDConnect.UI.ViewModels.Mfd;

/// <summary>
/// ENVIRONMENT — systems page over AircraftState.Environment (010.0).
/// </summary>
public partial class EnvironmentSystemsPageViewModel : ObservableObject, IDisposable
{
    private readonly IAircraftStateService _aircraft;
    private readonly IMfdNavigationService _navigation;
    private readonly IUiThreadMarshaler _ui;
    private readonly IDisposable _subscription;
    private bool _disposed;
    private readonly UiFrameGate _updates = new();
    private void QueueLatest(Action apply) => _updates.Offer(_ui, () => { if (!_disposed) apply(); });

    public EnvironmentSystemsPageViewModel(
        IAircraftStateService aircraft,
        IMfdNavigationService navigation,
        IUiThreadMarshaler ui)
    {
        _aircraft = aircraft ?? throw new ArgumentNullException(nameof(aircraft));
        _navigation = navigation ?? throw new ArgumentNullException(nameof(navigation));
        _ui = ui ?? throw new ArgumentNullException(nameof(ui));

        Rows = [];

        ApplyAll();
        _subscription = _aircraft.Subscribe(_ => QueueLatest(ApplyAll));
        _navigation.PageActionInvoked += OnPageActionInvoked;
    }

    public string PageTitle { get; } = "WEATHER";

    public string PageSubtitle { get; } = "Systems · AircraftState.Environment";

    public ObservableCollection<SystemsDisplayRow> Rows { get; }

    [ObservableProperty]
    public partial EnvironmentSystemsSection CurrentSection { get; set; } = EnvironmentSystemsSection.Overview;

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
            case EnvironmentSystemsActionIds.Overview:
                CurrentSection = EnvironmentSystemsSection.Overview;
                break;
            case EnvironmentSystemsActionIds.Atmosphere:
                CurrentSection = EnvironmentSystemsSection.Atmosphere;
                break;
            case EnvironmentSystemsActionIds.Wind:
                CurrentSection = EnvironmentSystemsSection.Wind;
                break;
            case EnvironmentSystemsActionIds.Weather:
                CurrentSection = EnvironmentSystemsSection.Weather;
                break;
            case EnvironmentSystemsActionIds.Time:
                CurrentSection = EnvironmentSystemsSection.Time;
                break;
            case EnvironmentSystemsActionIds.Status:
                CurrentSection = EnvironmentSystemsSection.Status;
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

        var presentation = EnvironmentSystemsProjector.Project(state);
        StatusLabel = presentation.StatusLabel;

        SectionLabel = CurrentSection switch
        {
            EnvironmentSystemsSection.Overview => "OVERVIEW",
            EnvironmentSystemsSection.Atmosphere => "ATMOSPHERE",
            EnvironmentSystemsSection.Wind => "WIND",
            EnvironmentSystemsSection.Weather => "WEATHER",
            EnvironmentSystemsSection.Time => "TIME",
            EnvironmentSystemsSection.Status => "STATUS",
            _ => "WEATHER",
        };

        Rows.Clear();
        var source = CurrentSection switch
        {
            EnvironmentSystemsSection.Atmosphere => presentation.AtmosphereRows,
            EnvironmentSystemsSection.Wind => presentation.WindRows,
            EnvironmentSystemsSection.Weather => presentation.WeatherRows,
            EnvironmentSystemsSection.Time => presentation.TimeRows,
            EnvironmentSystemsSection.Status => presentation.StatusRows,
            _ => presentation.OverviewRows,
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
        _subscription.Dispose();
        _navigation.PageActionInvoked -= OnPageActionInvoked;
    }
}
