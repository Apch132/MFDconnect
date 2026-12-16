using CommunityToolkit.Mvvm.ComponentModel;
using MFDConnect.Shared.Contracts;
using MFDConnect.Shared.Models.Configuration;
using MFDConnect.Shared.Models.Session;

namespace MFDConnect.UI.ViewModels.Launcher;

public partial class HomePageViewModel : ObservableObject
{
    private readonly ILauncherConfigurationService _configuration;
    private readonly ILauncherSessionOrchestrator _session;
    private readonly IRuntimeStateAuthority _runtimeState;
    private readonly IUiThreadMarshaler _ui;

    public HomePageViewModel(
        ILauncherConfigurationService configuration,
        ILauncherSessionOrchestrator session,
        IRuntimeStateAuthority runtimeState,
        IUiThreadMarshaler ui)
    {
        _configuration = configuration ?? throw new ArgumentNullException(nameof(configuration));
        _session = session ?? throw new ArgumentNullException(nameof(session));
        _runtimeState = runtimeState ?? throw new ArgumentNullException(nameof(runtimeState));
        _ui = ui ?? throw new ArgumentNullException(nameof(ui));

        RefreshFromConfiguration();
        ApplySnapshot(_runtimeState.Current);

        _configuration.ConfigurationChanged += (_, _) => _ui.Post(RefreshFromConfiguration);
        _runtimeState.SnapshotChanged += (_, snap) => _ui.Post(() => ApplySnapshot(snap));
    }

    public string PageTitle { get; } = "Home";

    public string PageSubtitle { get; } = "What you need before starting your session";

    [ObservableProperty]
    public partial string ConnectionStatus { get; set; } = "Simulator inactive";

    [ObservableProperty]
    public partial string ProfileSummary { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string EquipmentSummary { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string DisplayAssociationLabel { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string HardwareAssociationLabel { get; set; } = string.Empty;

    [ObservableProperty]
    public partial int InstanceCount { get; set; }

    [ObservableProperty]
    public partial int ActiveInstanceCount { get; set; }

    [ObservableProperty]
    public partial string ReadinessLabel { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string BlockReasonLabel { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string WarningsLabel { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string ActiveUxProfileName { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string SessionStatus { get; set; } = string.Empty;

    [ObservableProperty]
    public partial int RuntimeInstanceCount { get; set; }

    [ObservableProperty]
    public partial string LastOperationLabel { get; set; } = "—";

    [ObservableProperty]
    public partial string StartWarningsLabel { get; set; } = "No warnings";

    [ObservableProperty]
    public partial string PrimaryActionHint { get; set; } = "Press Start when preparation is complete.";

    /// <summary>Legacy alias — kept for bindings/tests that still reference ConfigurationSummary.</summary>
    public string ConfigurationSummary => ProfileSummary;

    private void RefreshFromConfiguration()
    {
        var cfg = _configuration.Current;
        var validation = _configuration.Validation;

        InstanceCount = cfg.Instances.Count;
        ActiveInstanceCount = cfg.Instances.Count(i => i.IsEnabled);
        ActiveUxProfileName = cfg.UxProfiles.FirstOrDefault(p => p.Id == cfg.ActiveUxProfileId)?.Name ?? "None";

        var displayBound = cfg.Instances.Count(i => i.IsEnabled && i.DisplayTargetId is not null);
        var hardwareBound = cfg.Instances.Count(i => i.IsEnabled && i.HardwareTargetId is not null);

        ReadinessLabel = validation.IsLaunchable ? "Configuration ready" : "Setup incomplete";
        WarningsLabel = validation.WarningCount == 0
            ? "No warnings"
            : $"{validation.WarningCount} warning(s)";

        BlockReasonLabel = validation.IsLaunchable
            ? "Display and hardware associations ready"
            : DescribeLaunchBlock(cfg, validation);

        DisplayAssociationLabel = ActiveInstanceCount == 0
            ? "No MFD configured"
            : displayBound == ActiveInstanceCount
                ? (displayBound == 1 ? "Display associated" : $"{displayBound} displays associated")
                : $"{displayBound}/{ActiveInstanceCount} displays associated";

        HardwareAssociationLabel = ActiveInstanceCount == 0
            ? "No hardware associated"
            : hardwareBound == ActiveInstanceCount
                ? (hardwareBound == 1 ? "Hardware associated" : $"{hardwareBound} devices associated")
                : $"{hardwareBound}/{ActiveInstanceCount} devices associated";

        ProfileSummary = ActiveInstanceCount == 1
            ? $"1 MFD configured · profile {ActiveUxProfileName}"
            : $"{ActiveInstanceCount} MFDs configured · profile {ActiveUxProfileName}";

        EquipmentSummary = $"{DisplayAssociationLabel} · {HardwareAssociationLabel}";

        PrimaryActionHint = validation.IsLaunchable
            ? "Ready — press Start in the title bar to open the session."
            : "Complete display and hardware associations, then press Start.";
    }

    private static string DescribeLaunchBlock(
        LauncherConfiguration cfg,
        ConfigurationValidationResult validation)
    {
        var enabled = cfg.Instances.Where(i => i.IsEnabled).ToList();
        if (enabled.Count == 0)
        {
            return "Blocked — enable at least one MFD.";
        }

        var missingDisplay = enabled.Count(i => i.DisplayTargetId is null);
        var missingHardware = enabled.Count(i => i.HardwareTargetId is null);
        if (missingDisplay > 0 || missingHardware > 0)
        {
            return $"Blocked — missing associations (display: {missingDisplay}, hardware: {missingHardware}).";
        }

        var first = validation.Issues.FirstOrDefault(i => i.Severity == ValidationSeverity.Error);
        return first is null
            ? "Blocked — configuration is not ready."
            : "Check the configuration issues in Diagnostics.";
    }

    private void ApplySnapshot(RuntimeStateSnapshot snap)
    {
        SessionStatus = ProductChromeLabels.FormatSessionStatus(snap.SessionState);
        ConnectionStatus = ProductChromeLabels.FormatSimulatorStatus(snap.ConnectionState, snap.ConnectionStatusLabel);
        RuntimeInstanceCount = _session.CurrentSession?.RuntimeInstanceCount ?? 0;

        LastOperationLabel = snap.FaultReason
            ?? _session.LastStartResult?.Message
            ?? _session.LastStopResult?.Message
            ?? "—";

        var warningCount = _session.LastStartResult?.Validation?.Warnings.Count
            ?? _session.CurrentSession?.Diagnostics.Count(d => d.Contains("warning", StringComparison.OrdinalIgnoreCase))
            ?? 0;
        StartWarningsLabel = warningCount == 0
            ? "No warnings"
            : $"{warningCount} start warning(s)";
    }
}
