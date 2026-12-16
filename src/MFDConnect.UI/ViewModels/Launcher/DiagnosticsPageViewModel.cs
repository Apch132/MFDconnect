using CommunityToolkit.Mvvm.ComponentModel;
using MFDConnect.Shared.Contracts;
using MFDConnect.Shared.Models;
using MFDConnect.Shared.Models.Configuration;
using MFDConnect.Shared.Models.Session;

namespace MFDConnect.UI.ViewModels.Launcher;

public partial class DiagnosticsPageViewModel : ObservableObject
{
    private readonly ILauncherConfigurationService _configuration;
    private readonly ILauncherSessionOrchestrator _session;
    private readonly IDiagnosticService _diagnostics;
    private readonly IRuntimeStateAuthority _runtimeState;
    private readonly IUiThreadMarshaler _ui;

    public DiagnosticsPageViewModel(
        ILauncherConfigurationService configuration,
        ILauncherSessionOrchestrator session,
        IDiagnosticService diagnostics,
        IRuntimeStateAuthority runtimeState,
        IUiThreadMarshaler ui)
    {
        _configuration = configuration ?? throw new ArgumentNullException(nameof(configuration));
        _session = session ?? throw new ArgumentNullException(nameof(session));
        _diagnostics = diagnostics ?? throw new ArgumentNullException(nameof(diagnostics));
        _runtimeState = runtimeState ?? throw new ArgumentNullException(nameof(runtimeState));
        _ui = ui ?? throw new ArgumentNullException(nameof(ui));

        RefreshFromConfiguration();
        ApplySnapshot(_runtimeState.Current);
        RefreshDiagnosticsProjection();

        _configuration.ConfigurationChanged += (_, _) => _ui.Post(RefreshFromConfiguration);
        _runtimeState.SnapshotChanged += (_, snap) => _ui.Post(() =>
        {
            ApplySnapshot(snap);
            RefreshDiagnosticsProjection();
        });
        _diagnostics.Changed += (_, _) => _ui.Post(RefreshDiagnosticsProjection);
    }

    public string PageTitle { get; } = "Diagnostics";

    public string PageSubtitle { get; } = "Why something is not working";

    [ObservableProperty]
    public partial string ConnectionStatus { get; set; } = "Simulator inactive";

    [ObservableProperty]
    public partial IReadOnlyList<ComponentStatus> Providers { get; set; } = [];

    [ObservableProperty]
    public partial IReadOnlyList<ComponentStatus> Services { get; set; } = [];

    [ObservableProperty]
    public partial IReadOnlyList<DiagnosticLogEntry> Logs { get; set; } = [];

    [ObservableProperty]
    public partial int SchemaVersion { get; set; }

    [ObservableProperty]
    public partial int InstanceCount { get; set; }

    [ObservableProperty]
    public partial int DisplayTargetCount { get; set; }

    [ObservableProperty]
    public partial int HardwareTargetCount { get; set; }

    [ObservableProperty]
    public partial int ErrorCount { get; set; }

    [ObservableProperty]
    public partial int WarningCount { get; set; }

    [ObservableProperty]
    public partial string LaunchReadinessLabel { get; set; } = string.Empty;

    [ObservableProperty]
    public partial IReadOnlyList<ConfigurationValidationIssue> ValidationIssues { get; set; } = [];

    [ObservableProperty]
    public partial string SessionIdLabel { get; set; } = "—";

    [ObservableProperty]
    public partial string SessionStateLabel { get; set; } = "Idle";

    [ObservableProperty]
    public partial string SessionTimestampsLabel { get; set; } = "—";

    [ObservableProperty]
    public partial string LastTransitionLabel { get; set; } = "—";

    [ObservableProperty]
    public partial string StopReasonLabel { get; set; } = "—";

    [ObservableProperty]
    public partial string FaultReasonLabel { get; set; } = "—";

    [ObservableProperty]
    public partial string SharedResourcesLabel { get; set; } = "—";

    [ObservableProperty]
    public partial IReadOnlyList<MfdRuntimeInstanceSnapshot> RuntimeInstances { get; set; } = [];

    [ObservableProperty]
    public partial IReadOnlyList<string> SessionDiagnostics { get; set; } = [];

    private void RefreshDiagnosticsProjection()
    {
        var snap = _runtimeState.Current;
        ConnectionStatus = ProductChromeLabels.FormatSimulatorStatus(snap.ConnectionState, snap.ConnectionStatusLabel);
        Providers = _diagnostics.GetProviderStatuses();
        Services = _diagnostics.GetServiceStatuses();
        Logs = _diagnostics.GetRecentLogs();
    }

    private void RefreshFromConfiguration()
    {
        var cfg = _configuration.Current;
        var validation = _configuration.Validation;

        SchemaVersion = cfg.SchemaVersion;
        InstanceCount = cfg.Instances.Count;
        DisplayTargetCount = cfg.DisplayTargets.Count;
        HardwareTargetCount = cfg.HardwareTargets.Count;
        ErrorCount = validation.ErrorCount;
        WarningCount = validation.WarningCount;
        LaunchReadinessLabel = validation.IsLaunchable ? "Configuration ready" : "Setup incomplete";
        ValidationIssues = validation.Issues;
    }

    private void ApplySnapshot(RuntimeStateSnapshot snap)
    {
        SessionStateLabel = ProductChromeLabels.FormatSessionStatus(snap.SessionState, snap.SessionStatusLabel);
        ConnectionStatus = ProductChromeLabels.FormatSimulatorStatus(snap.ConnectionState, snap.ConnectionStatusLabel);
        LastTransitionLabel = snap.LastTransition;
        FaultReasonLabel = snap.FaultReason ?? "—";

        var session = _session.CurrentSession;
        if (session is null)
        {
            SessionIdLabel = "—";
            SessionTimestampsLabel = "—";
            StopReasonLabel = "—";
            SharedResourcesLabel = "—";
            RuntimeInstances = [];
            SessionDiagnostics = [];
            return;
        }

        SessionIdLabel = session.SessionId.Value;
        SessionTimestampsLabel =
            $"created {session.CreatedAtUtc:u}"
            + (session.StartedAtUtc is { } started ? $" · started {started:u}" : string.Empty)
            + (session.StoppedAtUtc is { } stopped ? $" · stopped {stopped:u}" : string.Empty);
        StopReasonLabel = session.StopReason ?? "—";
        if (string.IsNullOrWhiteSpace(snap.FaultReason) && session.FaultReason is { } sessionFault)
        {
            FaultReasonLabel = sessionFault;
        }

        SharedResourcesLabel = session.SharedResources is null
            ? "—"
            : $"{session.SharedResources.Label} · ready={session.SharedResources.IsReady} · keys={session.SharedResources.ResourceKeys.Count}";
        RuntimeInstances = session.Instances;
        SessionDiagnostics = session.Diagnostics;
    }
}
