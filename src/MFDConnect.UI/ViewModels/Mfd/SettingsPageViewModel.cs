using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using MFDConnect.Core.Settings;
using MFDConnect.Shared;
using MFDConnect.Shared.Contracts;
using MFDConnect.Shared.Models;
using MFDConnect.Shared.Models.Builder;
using MFDConnect.Shared.Models.Configuration;
using MFDConnect.Shared.Models.Mfd;
using MFDConnect.Shared.Models.Telemetry;
using MFDConnect.Shared.Presentation;

namespace MFDConnect.UI.ViewModels.Mfd;

/// <summary>
/// SETTINGS — runtime MFD menu (010.3). Not the Launcher configuration panel.
/// Edits only values already supported by existing contracts; placeholders stay honest.
/// Contextual OSB actions owned via <see cref="IMfdContextualActionEngine"/> (016.5).
/// </summary>
public partial class SettingsPageViewModel : ObservableObject, IMfdContextualActionProvider, IDisposable
{
    private readonly IMfdNavigationService _navigation;
    private readonly ILauncherConfigurationService _configuration;
    private readonly IDiagnosticService _diagnostics;
    private readonly IAircraftStateService _aircraft;
    private readonly IUiThreadMarshaler _ui;
    private readonly IDisposable _aircraftSubscription;
    private bool _disposed;
    private readonly UiFrameGate _updates = new();
    private void QueueLatest(Action apply) => _updates.Offer(_ui, () => { if (!_disposed) apply(); });
    private int _cursorIndex;
    private UxBrightnessMode _editDraft;
    private UxBrightnessMode _editCommitted;

    public SettingsPageViewModel(
        IMfdNavigationService navigation,
        ILauncherConfigurationService configuration,
        IDiagnosticService diagnostics,
        IAircraftStateService aircraft,
        IUiThreadMarshaler ui)
    {
        _navigation = navigation ?? throw new ArgumentNullException(nameof(navigation));
        _configuration = configuration ?? throw new ArgumentNullException(nameof(configuration));
        _diagnostics = diagnostics ?? throw new ArgumentNullException(nameof(diagnostics));
        _aircraft = aircraft ?? throw new ArgumentNullException(nameof(aircraft));
        _ui = ui ?? throw new ArgumentNullException(nameof(ui));

        Rows = [];
        CurrentSection = SettingsMenuSection.Root;
        ApplyAll();

        _aircraftSubscription = _aircraft.Subscribe(_ => QueueLatest(ApplyAll));
        _configuration.ConfigurationChanged += OnConfigurationChanged;
        _diagnostics.Changed += OnDiagnosticsChanged;
        _navigation.ContextualActions.Register(this);
    }

    public MfdPageKey Page => MfdPageKey.Settings;

    public string PageTitle { get; } = "SETTINGS";

    public string PageSubtitle { get; } = "Runtime MFD menu · physical commands · not Launcher config";

    public ObservableCollection<SettingsMenuRow> Rows { get; }

    [ObservableProperty]
    public partial SettingsMenuSection CurrentSection { get; set; }

    [ObservableProperty]
    public partial string SectionLabel { get; set; } = "SETTINGS";

    [ObservableProperty]
    public partial string StatusLabel { get; set; } = "Select a category";

    [ObservableProperty]
    public partial string ModeLabel { get; set; } = "BROWSE";

    [ObservableProperty]
    public partial bool IsEditing { get; set; }

    public IReadOnlyList<MfdContextualPageAction> GetActions() =>
    (MfdContextualPageAction[])[
        new MfdContextualPageAction(SettingsActionIds.Up, "UP", BuilderOsbEdge.Left, 1),
        new MfdContextualPageAction(SettingsActionIds.Down, "DOWN", BuilderOsbEdge.Left, 2),
        new MfdContextualPageAction(SettingsActionIds.Select, "SELECT", BuilderOsbEdge.Left, 3),
        new MfdContextualPageAction(SettingsActionIds.Back, "BACK", BuilderOsbEdge.Left, 4),
        new MfdContextualPageAction(SettingsActionIds.Increment, "INC", BuilderOsbEdge.Right, 1),
        new MfdContextualPageAction(SettingsActionIds.Decrement, "DEC", BuilderOsbEdge.Right, 2),
        new MfdContextualPageAction(SettingsActionIds.Validate, "VALIDATE", BuilderOsbEdge.Right, 3),
        new MfdContextualPageAction(SettingsActionIds.Cancel, "CANCEL", BuilderOsbEdge.Right, 4),
    ];

    public bool TryInvoke(string actionId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(actionId);

        switch (actionId)
        {
            case SettingsActionIds.Open:
            case SettingsActionIds.Root:
            case SettingsActionIds.Display:
            case SettingsActionIds.Hud:
            case SettingsActionIds.Map:
            case SettingsActionIds.Units:
            case SettingsActionIds.Aircraft:
            case SettingsActionIds.Diagnostics:
            case SettingsActionIds.About:
            case SettingsActionIds.Up:
            case SettingsActionIds.Down:
            case SettingsActionIds.Select:
            case SettingsActionIds.Back:
            case SettingsActionIds.Increment:
            case SettingsActionIds.Decrement:
            case SettingsActionIds.Validate:
            case SettingsActionIds.Cancel:
                _ui.Post(() => ApplyAction(actionId));
                return true;
            default:
                return false;
        }
    }

    public void ApplyAction(string actionId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(actionId);

        switch (actionId)
        {
            case SettingsActionIds.Open:
            case SettingsActionIds.Root:
                EnterSection(SettingsMenuSection.Root);
                break;
            case SettingsActionIds.Display:
                EnterSection(SettingsMenuSection.Display);
                break;
            case SettingsActionIds.Hud:
                EnterSection(SettingsMenuSection.Hud);
                break;
            case SettingsActionIds.Map:
                EnterSection(SettingsMenuSection.Map);
                break;
            case SettingsActionIds.Units:
                EnterSection(SettingsMenuSection.Units);
                break;
            case SettingsActionIds.Aircraft:
                EnterSection(SettingsMenuSection.Aircraft);
                break;
            case SettingsActionIds.Diagnostics:
                EnterSection(SettingsMenuSection.Diagnostics);
                break;
            case SettingsActionIds.About:
                EnterSection(SettingsMenuSection.About);
                break;
            case SettingsActionIds.Up:
                MoveCursor(-1);
                break;
            case SettingsActionIds.Down:
                MoveCursor(1);
                break;
            case SettingsActionIds.Select:
                SelectCurrent();
                break;
            case SettingsActionIds.Back:
                GoBackInMenu();
                break;
            case SettingsActionIds.Increment:
                AdjustEdit(1);
                break;
            case SettingsActionIds.Decrement:
                AdjustEdit(-1);
                break;
            case SettingsActionIds.Validate:
                ValidateEdit();
                break;
            case SettingsActionIds.Cancel:
                CancelEdit();
                break;
            default:
                return;
        }

        ApplyAll();
    }

    private void EnterSection(SettingsMenuSection section)
    {
        CurrentSection = section;
        _cursorIndex = 0;
        IsEditing = false;
        StatusLabel = section == SettingsMenuSection.Root
            ? "Select a category"
            : "UP/DOWN · SELECT · BACK";
        ModeLabel = "BROWSE";
    }

    private void MoveCursor(int delta)
    {
        if (IsEditing)
        {
            AdjustEdit(delta);
            return;
        }

        var count = BuildRows().Count;
        if (count <= 0)
        {
            return;
        }

        _cursorIndex = SettingsPresentationProjector.ClampIndex(_cursorIndex + delta, count);
        StatusLabel = "UP/DOWN · SELECT · BACK";
    }

    private void SelectCurrent()
    {
        if (IsEditing)
        {
            return;
        }

        var rows = BuildRows();
        if (rows.Count == 0)
        {
            return;
        }

        _cursorIndex = SettingsPresentationProjector.ClampIndex(_cursorIndex, rows.Count);
        var row = rows[_cursorIndex];

        switch (CurrentSection)
        {
            case SettingsMenuSection.Root:
                EnterSection(row.Id switch
                {
                    "root.display" => SettingsMenuSection.Display,
                    "root.hud" => SettingsMenuSection.Hud,
                    "root.map" => SettingsMenuSection.Map,
                    "root.units" => SettingsMenuSection.Units,
                    "root.aircraft" => SettingsMenuSection.Aircraft,
                    "root.diagnostics" => SettingsMenuSection.Diagnostics,
                    "root.about" => SettingsMenuSection.About,
                    _ => SettingsMenuSection.Root,
                });
                return;

            case SettingsMenuSection.Display when row.Id == "display.day-night":
                BeginEditDayNight();
                return;

            default:
                StatusLabel = row.Capability switch
                {
                    SettingsItemCapability.NotImplemented => SettingsPresentationProjector.NotImplementedLabel,
                    SettingsItemCapability.Unavailable => SettingsPresentationProjector.UnavailableLabel,
                    SettingsItemCapability.ReadOnly => "Read-only",
                    _ => StatusLabel,
                };
                break;
        }
    }

    private void BeginEditDayNight()
    {
        var committed = ReadBrightnessMode();
        _editCommitted = committed;
        _editDraft = committed;
        CurrentSection = SettingsMenuSection.EditDayNight;
        IsEditing = true;
        ModeLabel = "EDIT";
        StatusLabel = "INC/DEC · VALIDATE · CANCEL";
    }

    private void AdjustEdit(int delta)
    {
        if (!IsEditing || CurrentSection != SettingsMenuSection.EditDayNight)
        {
            return;
        }

        _editDraft = SettingsPresentationProjector.CycleBrightness(_editDraft, delta);
        StatusLabel = _editDraft == _editCommitted
            ? "INC/DEC · VALIDATE · CANCEL"
            : "EDITING · VALIDATE to save · CANCEL to restore";
    }

    private void ValidateEdit()
    {
        if (!IsEditing || CurrentSection != SettingsMenuSection.EditDayNight)
        {
            return;
        }

        var cfg = _configuration.Current;
        var active = cfg.UxProfiles.FirstOrDefault(p => p.Id == cfg.ActiveUxProfileId);
        if (active is null)
        {
            StatusLabel = SettingsPresentationProjector.UnavailableLabel;
            CancelEdit();
            return;
        }

        if (active.BrightnessMode != _editDraft)
        {
            _configuration.UpdateUxProfile(active with { BrightnessMode = _editDraft });
            _configuration.Save();
        }

        IsEditing = false;
        ModeLabel = "BROWSE";
        CurrentSection = SettingsMenuSection.Display;
        _cursorIndex = 0;
        StatusLabel = "Saved via LauncherConfiguration";
    }

    private void CancelEdit()
    {
        if (!IsEditing)
        {
            if (CurrentSection != SettingsMenuSection.Root)
            {
                EnterSection(SettingsMenuSection.Root);
            }

            return;
        }

        _editDraft = _editCommitted;
        IsEditing = false;
        ModeLabel = "BROWSE";
        CurrentSection = SettingsMenuSection.Display;
        _cursorIndex = 0;
        StatusLabel = "Cancelled · previous value restored";
    }

    private void GoBackInMenu()
    {
        if (IsEditing)
        {
            CancelEdit();
            return;
        }

        if (CurrentSection == SettingsMenuSection.Root)
        {
            _navigation.GoBack();
            return;
        }

        EnterSection(SettingsMenuSection.Root);
    }

    private void OnConfigurationChanged(object? sender, EventArgs e) =>
        QueueLatest(ApplyAll);

    private void OnDiagnosticsChanged(object? sender, EventArgs e) =>
        QueueLatest(ApplyAll);

    private void ApplyAll()
    {
        var rows = BuildRows();
        _cursorIndex = SettingsPresentationProjector.ClampIndex(_cursorIndex, rows.Count);
        rows = BuildRows();

        SectionLabel = SettingsPresentationProjector.SectionLabel(CurrentSection);
        Rows.Clear();
        foreach (var row in rows)
        {
            Rows.Add(row);
        }
    }

    private IReadOnlyList<SettingsMenuRow> BuildRows() =>
        CurrentSection switch
        {
            SettingsMenuSection.Display =>
                SettingsPresentationProjector.ProjectDisplay(_cursorIndex, ReadBrightnessMode()),
            SettingsMenuSection.Hud =>
                SettingsPresentationProjector.ProjectHud(_cursorIndex),
            SettingsMenuSection.Map =>
                SettingsPresentationProjector.ProjectMap(_cursorIndex),
            SettingsMenuSection.Units =>
                SettingsPresentationProjector.ProjectUnits(_cursorIndex),
            SettingsMenuSection.Aircraft =>
                ProjectAircraftRows(),
            SettingsMenuSection.Diagnostics =>
                ProjectDiagnosticsRows(),
            SettingsMenuSection.About =>
                SettingsPresentationProjector.ProjectAbout(
                    _cursorIndex,
                    ProductInfo.Name,
                    ProductInfo.Version,
                    "MIT",
                    ProductInfo.GitHubUrl),
            SettingsMenuSection.EditDayNight =>
                SettingsPresentationProjector.ProjectEditDayNight(_editDraft, _editCommitted),
            _ =>
                SettingsPresentationProjector.ProjectRoot(_cursorIndex),
        };

    private IReadOnlyList<SettingsMenuRow> ProjectAircraftRows()
    {
        var state = _aircraft.Current;
        var title = FirstIdentity(state?.Identity.AircraftTitle, state?.Identity.Title);
        var atc = TelemetryDisplay.Format(state?.Identity.AtcId
            ?? TelemetryValue<string>.Unsupported());
        var available = title != TelemetryDisplay.Placeholder
            || atc != TelemetryDisplay.Placeholder;
        return SettingsPresentationProjector.ProjectAircraft(
            _cursorIndex,
            title == TelemetryDisplay.Placeholder ? SettingsPresentationProjector.UnavailableLabel : title,
            atc == TelemetryDisplay.Placeholder ? SettingsPresentationProjector.UnavailableLabel : atc,
            available);
    }

    private IReadOnlyList<SettingsMenuRow> ProjectDiagnosticsRows()
    {
        var providers = _diagnostics.GetProviderStatuses();
        var services = _diagnostics.GetServiceStatuses();

        var sim = FirstStatus(providers, "TelemetryConnection")
            ?? _diagnostics.ConnectionStatusLabel
            ?? SettingsPresentationProjector.UnavailableLabel;
        var hardware = FirstStatus(providers, "HardwareProvider")
            ?? SettingsPresentationProjector.UnavailableLabel;
        var d1 = FirstStatus(providers, "D1Classifier")
            ?? FirstStatus(providers, "DisplayProvider")
            ?? SettingsPresentationProjector.UnavailableLabel;

        var aircraft = FirstStatus(services, "AircraftState");
        if (!string.IsNullOrWhiteSpace(aircraft))
        {
            sim = $"{sim} · AS:{aircraft}";
        }

        return SettingsPresentationProjector.ProjectDiagnostics(
            _cursorIndex,
            sim,
            hardware,
            d1,
            ProductInfo.Version);
    }

    private UxBrightnessMode ReadBrightnessMode()
    {
        var cfg = _configuration.Current;
        var active = cfg.UxProfiles.FirstOrDefault(p => p.Id == cfg.ActiveUxProfileId);
        return active?.BrightnessMode ?? UxBrightnessMode.Night;
    }

    private static string? FirstStatus(IReadOnlyList<ComponentStatus> statuses, string name) =>
        statuses.FirstOrDefault(s => s.Name.Equals(name, StringComparison.OrdinalIgnoreCase))?.Status;

    private static string FirstIdentity(
        TelemetryValue<string>? primary,
        TelemetryValue<string>? fallback)
    {
        var text = TelemetryDisplay.Format(primary ?? TelemetryValue<string>.Unsupported());
        if (text != TelemetryDisplay.Placeholder)
        {
            return text;
        }

        return TelemetryDisplay.Format(fallback ?? TelemetryValue<string>.Unsupported());
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _navigation.ContextualActions.Unregister(this);
        _configuration.ConfigurationChanged -= OnConfigurationChanged;
        _diagnostics.Changed -= OnDiagnosticsChanged;
        _aircraftSubscription.Dispose();
    }
}
