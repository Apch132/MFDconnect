using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MFDConnect.Core.Configuration;
using MFDConnect.Shared.Contracts;
using MFDConnect.Shared.Models.Configuration;
using MFDConnect.Shared.Models.Display;
using MFDConnect.Shared.Runtime;

namespace MFDConnect.UI.ViewModels.Launcher;

public partial class DisplaysPageViewModel : ObservableObject
{
    private readonly ILauncherConfigurationService _configuration;
    private readonly IDisplayProvider _displayProvider;
    private readonly LauncherPhysicalSetupService _physicalSetup;

    public DisplaysPageViewModel(
        ILauncherConfigurationService configuration,
        IDisplayProvider displayProvider,
        LauncherPhysicalSetupService physicalSetup)
    {
        _configuration = configuration ?? throw new ArgumentNullException(nameof(configuration));
        _displayProvider = displayProvider ?? throw new ArgumentNullException(nameof(displayProvider));
        _physicalSetup = physicalSetup ?? throw new ArgumentNullException(nameof(physicalSetup));

        RefreshObserved();
        ApplyPhysicalSetup(persist: true);
        RefreshFromConfiguration();
        _configuration.ConfigurationChanged += (_, _) => RefreshFromConfiguration();
        _displayProvider.DisplaysChanged += (_, _) =>
        {
            RefreshObserved();
            ApplyPhysicalSetup(persist: true);
            RefreshFromConfiguration();
        };
    }

    internal void EnsureDetectedInstances() => _physicalSetup.EnsureDetectedInstances();

    public string PageTitle { get; } = "Displays";

    public string PageSubtitle { get; } =
        "Which screen will drive your MFD";

    public int FineStep { get; } = 1;

    public int CoarseStep { get; } = 8;

    public IReadOnlyList<string> DisplayModeChoices { get; } =
    (string[])[
        nameof(MfdDisplayMode.PhysicalD1),
        nameof(MfdDisplayMode.DesktopFallback),
    ];

    [ObservableProperty]
    public partial IReadOnlyList<DisplayInfo> ObservedDisplays { get; set; } = [];

    [ObservableProperty]
    public partial IReadOnlyList<ConfiguredDisplayAssociationRow> ConfiguredAssociations { get; set; } = [];

    [ObservableProperty]
    public partial IReadOnlyList<MfdInstanceConfiguration> Instances { get; set; } = [];

    [ObservableProperty]
    public partial MfdInstanceConfiguration? SelectedInstance { get; set; }

    [ObservableProperty]
    public partial string SelectedDisplayMode { get; set; } = nameof(MfdDisplayMode.PhysicalD1);

    [ObservableProperty]
    public partial string DisplayModeHelp { get; set; } =
        "Physical D1 fills the selected monitor. Desktop fallback opens a resizable preview window on your desktop.";

    [ObservableProperty]
    public partial string StatusMessage { get; set; } = string.Empty;

    [ObservableProperty]
    public partial bool HasPendingDisplayChange { get; set; }

    [ObservableProperty]
    public partial int CalibrationOffsetX { get; set; }

    [ObservableProperty]
    public partial int CalibrationOffsetY { get; set; }

    [ObservableProperty]
    public partial int CalibrationWidth { get; set; }

    [ObservableProperty]
    public partial int CalibrationHeight { get; set; }

    [ObservableProperty]
    public partial int CalibrationSafeInset { get; set; }

    [ObservableProperty]
    public partial string CalibrationStateLabel { get; set; } = nameof(CalibrationState.Nominal);

    [ObservableProperty]
    public partial bool ShowCalibrationMire { get; set; }

    public string PendingChangeLabel => HasPendingDisplayChange
        ? "Display changed — Stop then Start to re-apply placement."
        : string.Empty;

    public string CalibrationSummary =>
        $"Position {CalibrationOffsetX}, {CalibrationOffsetY} · size {CalibrationWidth}×{CalibrationHeight} · safe inset {CalibrationSafeInset} · {CalibrationStateLabel}";

    public string TechnicalCalibrationDetails =>
        $"x={CalibrationOffsetX} y={CalibrationOffsetY} w={CalibrationWidth} h={CalibrationHeight} inset={CalibrationSafeInset}";

    partial void OnHasPendingDisplayChangeChanged(bool value) => OnPropertyChanged(nameof(PendingChangeLabel));

    partial void OnSelectedInstanceChanged(MfdInstanceConfiguration? value)
    {
        LoadCalibrationFromInstance(value);
        SelectedDisplayMode = (value?.DisplayMode ?? MfdDisplayMode.PhysicalD1).ToString();
    }

    partial void OnCalibrationOffsetXChanged(int value)
    {
        OnPropertyChanged(nameof(CalibrationSummary));
        OnPropertyChanged(nameof(TechnicalCalibrationDetails));
    }

    partial void OnCalibrationOffsetYChanged(int value)
    {
        OnPropertyChanged(nameof(CalibrationSummary));
        OnPropertyChanged(nameof(TechnicalCalibrationDetails));
    }

    partial void OnCalibrationWidthChanged(int value)
    {
        OnPropertyChanged(nameof(CalibrationSummary));
        OnPropertyChanged(nameof(TechnicalCalibrationDetails));
    }

    partial void OnCalibrationHeightChanged(int value)
    {
        OnPropertyChanged(nameof(CalibrationSummary));
        OnPropertyChanged(nameof(TechnicalCalibrationDetails));
    }

    partial void OnCalibrationSafeInsetChanged(int value)
    {
        OnPropertyChanged(nameof(CalibrationSummary));
        OnPropertyChanged(nameof(TechnicalCalibrationDetails));
    }

    partial void OnCalibrationStateLabelChanged(string value) => OnPropertyChanged(nameof(CalibrationSummary));

    [RelayCommand]
    private void ApplyDisplayMode()
    {
        if (SelectedInstance is null)
        {
            StatusMessage = "No instance selected.";
            return;
        }

        if (!Enum.TryParse<MfdDisplayMode>(SelectedDisplayMode, ignoreCase: true, out var mode))
        {
            StatusMessage = "Unknown display mode.";
            return;
        }

        if (!_configuration.SetDisplayMode(SelectedInstance.Id, mode))
        {
            StatusMessage = "Failed to set display mode.";
            return;
        }

        _configuration.Save();
        RefreshFromConfiguration();
        StatusMessage = $"Display mode · {SelectedInstance.DisplayName} → {mode}.";
    }

    [RelayCommand]
    private void RefreshDisplays()
    {
        _displayProvider.Refresh();
        RefreshObserved();
        ApplyPhysicalSetup(persist: true);
        RefreshFromConfiguration();
        StatusMessage = $"Refreshed · {ObservedDisplays.Count} display(s). {_configuration.Validation.IsLaunchable switch
        {
            true => "Launchable.",
            false => "Not launchable.",
        }}";
    }

    [RelayCommand]
    private void AssociateManual(DisplayInfo? display)
    {
        if (display is null)
        {
            StatusMessage = "No display selected.";
            return;
        }

        var instance = SelectedInstance ?? _configuration.Current.Instances.FirstOrDefault(i => i.IsEnabled);
        if (instance is null)
        {
            StatusMessage = "No MFD instance available — add an instance first.";
            return;
        }

        var target = new DisplayTargetConfiguration(
            DisplayTargetId.CreateNew(),
            display.FriendlyName ?? display.Name,
            AssociationMode.Manual,
            display.Id,
            display.WindowsDisplayNumber,
            display.BoundsWidth,
            display.BoundsHeight,
            D1CalibrationConfiguration.Nominal);

        var targetId = _configuration.UpsertDisplayTarget(target);
        if (!_configuration.AssociateDisplay(instance.Id, targetId))
        {
            StatusMessage = $"Failed to associate {display.WindowsDisplayLabel} with {instance.DisplayName}.";
            return;
        }

        _configuration.Save();
        StatusMessage = $"Manual association · {instance.DisplayName} → {display.WindowsDisplayLabel} ({display.Classification}).";
        RefreshFromConfiguration();
    }

    [RelayCommand]
    private void AutoAssociate()
    {
        var result = ApplyPhysicalSetup(persist: true);
        RefreshFromConfiguration();
        StatusMessage = LauncherFeedback.Record(result.Message,
            _configuration.Validation.IsLaunchable ? "Configuration ready" : "Check the remaining associations");
    }

    [RelayCommand]
    private void Disassociate(ConfiguredDisplayAssociationRow? row)
    {
        if (row?.InstanceId is not { } instanceId)
        {
            StatusMessage = "No instance linked to this target.";
            return;
        }

        if (!_configuration.AssociateDisplay(instanceId, null))
        {
            StatusMessage = "Failed to disassociate.";
            return;
        }

        _configuration.Save();
        StatusMessage = $"Disassociated {row.InstanceName} from {row.TargetName}.";
        RefreshFromConfiguration();
    }

    [RelayCommand]
    private void RemoveTarget(ConfiguredDisplayAssociationRow? row)
    {
        if (row is null)
        {
            StatusMessage = "No target selected.";
            return;
        }

        if (!_configuration.RemoveDisplayTarget(row.TargetId))
        {
            StatusMessage = "Failed to remove display target.";
            return;
        }

        _configuration.Save();
        StatusMessage = $"Removed display target {row.TargetName}.";
        RefreshFromConfiguration();
    }

    [RelayCommand]
    private void NudgeCalibration(string? axisStep)
    {
        if (string.IsNullOrWhiteSpace(axisStep))
        {
            return;
        }

        var parts = axisStep.Split(':', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length != 2 || !int.TryParse(parts[1], out var delta))
        {
            return;
        }

        switch (parts[0].ToUpperInvariant())
        {
            case "X":
                CalibrationOffsetX += delta;
                break;
            case "Y":
                CalibrationOffsetY += delta;
                break;
            case "W":
                CalibrationWidth = Math.Max(1, CalibrationWidth + delta);
                break;
            case "H":
                CalibrationHeight = Math.Max(1, CalibrationHeight + delta);
                break;
            case "S":
                CalibrationSafeInset = Math.Max(0, CalibrationSafeInset + delta);
                break;
        }

        CalibrationStateLabel = nameof(CalibrationState.Custom);
        ApplyCalibrationLive(persist: false);
    }

    [RelayCommand]
    private void ApplyCalibration()
    {
        if (!TryBuildCalibration(out var calibration))
        {
            StatusMessage = "Calibration width/height must be positive.";
            return;
        }

        ApplyCalibrationLive(persist: false);
        StatusMessage = $"Applied live · {CalibrationSummary}";
        _ = calibration;
    }

    [RelayCommand]
    private void SaveCalibration()
    {
        if (SelectedInstance is null)
        {
            StatusMessage = "No instance selected.";
            return;
        }

        if (!TryBuildCalibration(out var calibration))
        {
            StatusMessage = "Calibration width/height must be positive.";
            return;
        }

        if (!_configuration.SetCalibration(SelectedInstance.Id, calibration))
        {
            StatusMessage = "Failed to set calibration.";
            return;
        }

        _configuration.Save();
        MfdRuntimeCalibrationHub.Publish(SelectedInstance.Id, calibration, ShowCalibrationMire);
        RefreshFromConfiguration();
        StatusMessage = $"Saved · {CalibrationSummary}";
    }

    [RelayCommand]
    private void RestoreNominalCalibration()
    {
        var nominal = D1CalibrationConfiguration.Nominal;
        CalibrationOffsetX = nominal.OffsetX;
        CalibrationOffsetY = nominal.OffsetY;
        CalibrationWidth = nominal.Width;
        CalibrationHeight = nominal.Height;
        CalibrationSafeInset = nominal.SafeInset ?? 0;
        CalibrationStateLabel = nameof(CalibrationState.Nominal);
        ApplyCalibrationLive(persist: false);
        StatusMessage = "Restored nominal viewport (not saved until Save).";
    }

    [RelayCommand]
    private void ToggleCalibrationMire()
    {
        ShowCalibrationMire = !ShowCalibrationMire;
        ApplyCalibrationLive(persist: false);
        StatusMessage = ShowCalibrationMire ? "Calibration mire ON (runtime windows)." : "Calibration mire OFF.";
    }

    private void ApplyCalibrationLive(bool persist)
    {
        if (SelectedInstance is null || !TryBuildCalibration(out var calibration))
        {
            return;
        }

        if (persist)
        {
            _configuration.SetCalibration(SelectedInstance.Id, calibration);
            _configuration.Save();
        }

        MfdRuntimeCalibrationHub.Publish(SelectedInstance.Id, calibration, ShowCalibrationMire);
        CalibrationStateLabel = calibration.State.ToString();
    }

    private bool TryBuildCalibration(out D1CalibrationConfiguration calibration)
    {
        if (CalibrationWidth <= 0 || CalibrationHeight <= 0)
        {
            calibration = D1CalibrationConfiguration.Nominal;
            return false;
        }

        var draft = new D1CalibrationConfiguration(
            CalibrationOffsetX,
            CalibrationOffsetY,
            CalibrationWidth,
            CalibrationHeight,
            CalibrationSafeInset,
            CalibrationState.Custom);

        calibration = draft.MatchesNominalGeometry
            ? D1CalibrationConfiguration.Nominal
            : draft with { State = CalibrationState.Custom };
        return true;
    }

    private void LoadCalibrationFromInstance(MfdInstanceConfiguration? instance)
    {
        var cal = instance?.Calibration ?? D1CalibrationConfiguration.Nominal;
        CalibrationOffsetX = cal.OffsetX;
        CalibrationOffsetY = cal.OffsetY;
        CalibrationWidth = cal.Width;
        CalibrationHeight = cal.Height;
        CalibrationSafeInset = cal.SafeInset ?? 0;
        CalibrationStateLabel = cal.State.ToString();
    }

    private LauncherPhysicalSetupResult ApplyPhysicalSetup(bool persist) =>
        _physicalSetup.Apply(persist);

    private void RefreshObserved()
    {
        ObservedDisplays = _displayProvider.GetDisplays()
            .OrderByDescending(d => d.Classification is D1Classification.Confirmed)
            .ThenByDescending(d => d.Classification is D1Classification.Probable)
            .ThenByDescending(d => d.IsMfdCandidate)
            .ThenBy(d => d.WindowsDisplayNumber)
            .ToList();
        HasPendingDisplayChange = _displayProvider.HasPendingDisplayChange;
    }

    private void RefreshFromConfiguration()
    {
        var cfg = _configuration.Current;
        Instances = cfg.Instances.Where(i => i.IsEnabled).ToList();
        SelectedInstance = Instances.FirstOrDefault(i => SelectedInstance is not null && i.Id == SelectedInstance.Id)
            ?? Instances.FirstOrDefault();
        LoadCalibrationFromInstance(SelectedInstance);
        SelectedDisplayMode = (SelectedInstance?.DisplayMode ?? MfdDisplayMode.PhysicalD1).ToString();

        ConfiguredAssociations = cfg.DisplayTargets
            .Select(t =>
            {
                var instance = cfg.Instances.FirstOrDefault(i => i.DisplayTargetId == t.Id);
                var instanceName = instance?.DisplayName ?? "(unassigned)";
                var mode = instance?.DisplayMode.ToString() ?? "—";
                return new ConfiguredDisplayAssociationRow(
                    t.Id,
                    t.DisplayName,
                    t.AssociationMode.ToString(),
                    instance?.Id,
                    instanceName,
                    $"{instanceName} ↔ {t.DisplayName} ({t.AssociationMode}) · {mode}");
            })
            .ToList();
    }
}

public sealed record ConfiguredDisplayAssociationRow(
    DisplayTargetId TargetId,
    string TargetName,
    string AssociationMode,
    MfdInstanceId? InstanceId,
    string InstanceName,
    string Summary);
