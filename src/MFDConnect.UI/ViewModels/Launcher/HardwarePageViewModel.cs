using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MFDConnect.Core.Configuration;
using MFDConnect.Core.Hardware;
using MFDConnect.Shared.Contracts;
using MFDConnect.Shared.Models.Configuration;
using MFDConnect.Shared.Models.Hardware;

namespace MFDConnect.UI.ViewModels.Launcher;

public partial class HardwarePageViewModel : ObservableObject
{
    private readonly ILauncherConfigurationService _configuration;
    private readonly IHardwareProvider _hardwareProvider;
    private readonly LauncherPhysicalSetupService _physicalSetup;

    public HardwarePageViewModel(
        ILauncherConfigurationService configuration,
        IHardwareProvider hardwareProvider,
        LauncherPhysicalSetupService physicalSetup)
    {
        _configuration = configuration ?? throw new ArgumentNullException(nameof(configuration));
        _hardwareProvider = hardwareProvider ?? throw new ArgumentNullException(nameof(hardwareProvider));
        _physicalSetup = physicalSetup ?? throw new ArgumentNullException(nameof(physicalSetup));

        RefreshObserved();
        ApplyPhysicalSetup(persist: true);
        RefreshFromConfiguration();
        _configuration.ConfigurationChanged += (_, _) => RefreshFromConfiguration();
        _hardwareProvider.DevicesChanged += (_, _) =>
        {
            RefreshObserved();
            ApplyPhysicalSetup(persist: true);
            RefreshFromConfiguration();
        };
    }

    public static string DeviceState(bool present, string? error) =>
        !string.IsNullOrWhiteSpace(error) ? "Check device" : present ? "Detected" : "Offline";

    public string PageTitle { get; } = "Hardware";

    public string PageSubtitle { get; } =
        "Which hardware is ready";

    public string PlaceholderLabel { get; } = "Mapping, binding, and input test arrive in a later release.";

    [ObservableProperty]
    public partial IReadOnlyList<ObservedHardwareDevice> ObservedDevices { get; set; } = [];

    [ObservableProperty]
    public partial IReadOnlyList<ObservedHardwareDevice> PhysicalMfds { get; set; } = [];

    [ObservableProperty]
    public partial IReadOnlyList<ObservedHardwareDevice> SimulationPeripherals { get; set; } = [];

    [ObservableProperty]
    public partial int IgnoredHidCount { get; set; }

    [ObservableProperty]
    public partial string IgnoredHidSummary { get; set; } = string.Empty;

    [ObservableProperty]
    public partial IReadOnlyList<ConfiguredHardwareAssociationRow> ConfiguredAssociations { get; set; } = [];

    [ObservableProperty]
    public partial IReadOnlyList<MfdInstanceConfiguration> Instances { get; set; } = [];

    [ObservableProperty]
    public partial MfdInstanceConfiguration? SelectedInstance { get; set; }

    [ObservableProperty]
    public partial string StatusMessage { get; set; } = string.Empty;

    [ObservableProperty]
    public partial bool HasPendingHardwareChange { get; set; }

    [ObservableProperty]
    public partial string DiscoveryStatus { get; set; } = string.Empty;

    public string PendingChangeLabel => HasPendingHardwareChange
        ? "Hardware changed — auto-setup reapplied; Stop then Start to refresh the session."
        : string.Empty;

    public string EmptyStateLabel => PhysicalMfds.Count == 0 && SimulationPeripherals.Count == 0
        ? "No simulation hardware detected. Connect an MFD, then press Refresh."
        : string.Empty;

    partial void OnHasPendingHardwareChangeChanged(bool value) => OnPropertyChanged(nameof(PendingChangeLabel));

    partial void OnPhysicalMfdsChanged(IReadOnlyList<ObservedHardwareDevice> value) =>
        OnPropertyChanged(nameof(EmptyStateLabel));

    partial void OnSimulationPeripheralsChanged(IReadOnlyList<ObservedHardwareDevice> value) =>
        OnPropertyChanged(nameof(EmptyStateLabel));

    [RelayCommand]
    private void RefreshDevices()
    {
        _hardwareProvider.Refresh();
        RefreshObserved();
        ApplyPhysicalSetup(persist: true);
        RefreshFromConfiguration();
        StatusMessage = PhysicalMfds.Count == 0 && SimulationPeripherals.Count == 0
            ? "Refreshed — no simulation hardware detected."
            : $"Refreshed — {PhysicalMfds.Count} compatible MFD(s), {SimulationPeripherals.Count} other peripheral(s).";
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
    private void AssociateManual(ObservedHardwareDevice? device)
    {
        if (device is null)
        {
            StatusMessage = "No hardware selected.";
            return;
        }

        if (!device.IsMfdCandidate
            || device.Classification is not (HardwareClassification.PhysicalMfd or HardwareClassification.Confirmed))
        {
            StatusMessage = "Only physical MFD units can be associated with an MFD instance.";
            return;
        }

        var instance = SelectedInstance ?? _configuration.Current.Instances.FirstOrDefault(i => i.IsEnabled);
        if (instance is null)
        {
            StatusMessage = "No MFD instance available — add an instance first.";
            return;
        }

        var targetId = _configuration.UpsertHardwareTarget(new HardwareTargetConfiguration(
            HardwareTargetId.CreateNew(),
            device.Name,
            device.Kind,
            AssociationMode.Manual,
            device.Id));

        if (!_configuration.AssociateHardware(instance.Id, targetId))
        {
            StatusMessage = $"Failed to associate {device.Name} with {instance.DisplayName}.";
            return;
        }

        _configuration.Save();
        StatusMessage = $"Manual association · {instance.DisplayName} → {device.Name} ({device.Classification}).";
        RefreshFromConfiguration();
    }

    [RelayCommand]
    private void Disassociate(ConfiguredHardwareAssociationRow? row)
    {
        if (row?.InstanceId is not { } instanceId)
        {
            StatusMessage = "No instance linked to this target.";
            return;
        }

        if (!_configuration.AssociateHardware(instanceId, null))
        {
            StatusMessage = "Failed to disassociate hardware.";
            return;
        }

        _configuration.Save();
        StatusMessage = $"Disassociated {row.InstanceName} from {row.TargetName}.";
        RefreshFromConfiguration();
    }

    [RelayCommand]
    private void RemoveTarget(ConfiguredHardwareAssociationRow? row)
    {
        if (row is null)
        {
            StatusMessage = "No target selected.";
            return;
        }

        if (!_configuration.RemoveHardwareTarget(row.TargetId))
        {
            StatusMessage = "Failed to remove hardware target.";
            return;
        }

        _configuration.Save();
        StatusMessage = $"Removed hardware target {row.TargetName}.";
        RefreshFromConfiguration();
    }

    private LauncherPhysicalSetupResult ApplyPhysicalSetup(bool persist) =>
        _physicalSetup.Apply(persist);

    private void RefreshObserved()
    {
        ObservedDevices = _hardwareProvider.GetDevices();
        var projection = HardwarePresentationProjector.Project(ObservedDevices);
        PhysicalMfds = projection.PhysicalMfds;
        SimulationPeripherals = projection.SimulationPeripherals;
        IgnoredHidCount = projection.IgnoredHidCount;
        IgnoredHidSummary = projection.IgnoredSummary;
        HasPendingHardwareChange = _hardwareProvider.HasPendingHardwareChange;
        DiscoveryStatus =
            PhysicalMfds.Count == 0 && SimulationPeripherals.Count == 0
                ? "Waiting for compatible hardware"
                : $"{PhysicalMfds.Count} compatible MFD(s) · {SimulationPeripherals.Count} other peripheral(s)"
                  + (IgnoredHidCount > 0 ? $" · {IgnoredHidCount} unrelated device(s) hidden" : string.Empty)
                  + (HasPendingHardwareChange ? " · change pending" : string.Empty);
    }

    private void RefreshFromConfiguration()
    {
        var cfg = _configuration.Current;
        Instances = cfg.Instances.Where(i => i.IsEnabled).ToList();
        SelectedInstance = Instances.FirstOrDefault(i => SelectedInstance is not null && i.Id == SelectedInstance.Id)
            ?? Instances.FirstOrDefault();

        ConfiguredAssociations = cfg.HardwareTargets
            .Select(t =>
            {
                var instance = cfg.Instances.FirstOrDefault(i => i.HardwareTargetId == t.Id);
                var instanceName = instance?.DisplayName ?? "(unassigned)";
                return new ConfiguredHardwareAssociationRow(
                    t.Id,
                    t.DisplayName,
                    t.AssociationMode.ToString(),
                    instance?.Id,
                    instanceName,
                    $"{instanceName} ↔ {t.DisplayName} ({t.AssociationMode})");
            })
            .ToList();
    }
}

public sealed record ConfiguredHardwareAssociationRow(
    HardwareTargetId TargetId,
    string TargetName,
    string AssociationMode,
    MfdInstanceId? InstanceId,
    string InstanceName,
    string Summary);
