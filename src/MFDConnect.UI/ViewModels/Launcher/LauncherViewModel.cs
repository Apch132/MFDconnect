using MFDConnect.Shared.Models.Telemetry;
using MFDConnect.Core.Hardware;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MFDConnect.Core.Configuration;
using MFDConnect.Shared;
using MFDConnect.Shared.Contracts;
using MFDConnect.Shared.Models;
using MFDConnect.Shared.Models.Session;

namespace MFDConnect.UI.ViewModels.Launcher;

/// <summary>
/// Root ViewModel for the Launcher configurator shell (Header / Nav / Footer).
/// Projects <see cref="IRuntimeStateAuthority"/> — does not own session lifecycle or reconstruct status.
/// </summary>
public partial class LauncherViewModel : ObservableObject
{
    private readonly ILauncherSessionOrchestrator _sessionOrchestrator;
    private readonly ILauncherNavigationService _navigation;
    private readonly IDiagnosticService _diagnostics;
    private readonly ILauncherConfigurationService _configuration;
    private readonly LauncherPhysicalSetupService _physicalSetup;
    private readonly IHardwareProvider _hardwareProvider;
    private readonly IRuntimeStateAuthority _runtimeState;
    private readonly IUiThreadMarshaler _ui;

    public LauncherViewModel(
        ILauncherSessionOrchestrator sessionOrchestrator,
        ILauncherNavigationService navigation,
        IDiagnosticService diagnostics,
        ILauncherConfigurationService configuration,
        LauncherPhysicalSetupService physicalSetup,
        IHardwareProvider hardwareProvider,
        IRuntimeStateAuthority runtimeState,
        IUiThreadMarshaler ui)
    {
        _sessionOrchestrator = sessionOrchestrator ?? throw new ArgumentNullException(nameof(sessionOrchestrator));
        _navigation = navigation ?? throw new ArgumentNullException(nameof(navigation));
        _diagnostics = diagnostics ?? throw new ArgumentNullException(nameof(diagnostics));
        _configuration = configuration ?? throw new ArgumentNullException(nameof(configuration));
        _physicalSetup = physicalSetup ?? throw new ArgumentNullException(nameof(physicalSetup));
        _hardwareProvider = hardwareProvider ?? throw new ArgumentNullException(nameof(hardwareProvider));
        _runtimeState = runtimeState ?? throw new ArgumentNullException(nameof(runtimeState));
        _ui = ui ?? throw new ArgumentNullException(nameof(ui));

        _physicalSetup.Apply(persist: true);

        _runtimeState.SnapshotChanged += OnRuntimeSnapshotChanged;
        _diagnostics.Changed += OnDiagnosticsChanged;
        _navigation.Navigated += OnNavigated;
        _configuration.ConfigurationChanged += (_, _) => _ui.Post(RefreshSessionState);
        _hardwareProvider.DevicesChanged += OnHardwareDevicesChanged;
        RefreshHardware();

        SelectedPage = _navigation.CurrentPage;
        SyncSelectedNavItem(SelectedPage);
        RefreshSessionState();
    }

    public string ProductName { get; } = ProductInfo.Name;

    public string ProductVersion { get; } = ProductInfo.Version;

    public string ThemeLabel { get; } = "MFDConnect";

    public IReadOnlyList<LauncherNavItem> NavItems { get; } =
    (LauncherNavItem[])[
        new(LauncherPageKey.Home, "Home", "\uE80F"),
        new(LauncherPageKey.Displays, "Displays", "\uE7F4"),
        new(LauncherPageKey.Hardware, "Hardware", "\uE772"),
        new(LauncherPageKey.MfdLayout, "Key Bindings", "\uE8A9"),
        new(LauncherPageKey.Settings, "Settings", "\uE713"),
        new(LauncherPageKey.Diagnostics, "Diagnostics", "\uE9D9"),
        new(LauncherPageKey.About, "About", "\uE946"),
    ];

    [ObservableProperty]
    public partial LauncherPageKey SelectedPage { get; set; }

    [ObservableProperty]
    public partial string SessionStatusLabel { get; set; } = "Idle";

    [ObservableProperty]
    public partial string GeneralStatusLabel { get; set; } = "Ready";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanStart))]
    [NotifyPropertyChangedFor(nameof(CanStop))]
    public partial bool IsSessionRunning { get; set; }

    [ObservableProperty]
    public partial string ConnectionStatusLabel { get; set; } = "Disconnected";

    [ObservableProperty]
    public partial LauncherNavItem? SelectedNavItem { get; set; }

    [ObservableProperty]
    public partial int RuntimeInstanceCount { get; set; }

    [ObservableProperty]
    public partial int ReadyInstanceCount { get; set; }

    [ObservableProperty]
    public partial int FaultedInstanceCount { get; set; }

    [ObservableProperty]
    public partial string SessionMessage { get; set; } = string.Empty;

    /// <summary>UI projection — active UX profile name for shell chrome.</summary>
    [ObservableProperty]
    public partial string ActiveProfileLabel { get; set; } = "No active profile";

    /// <summary>UI projection — hardware readiness for shell chrome.</summary>
    [ObservableProperty]
    public partial string HardwareStatusLabel { get; set; } = "Hardware setup";

    /// <summary>UI projection — compact save / config status for status bar.</summary>
    [ObservableProperty]
    public partial string SaveStatusLabel { get; set; } = "Ready";

    [ObservableProperty]
    public partial SimulatorConnectionState SimulatorState { get; set; }

    [ObservableProperty]
    public partial SessionState PowerState { get; set; }

    [ObservableProperty]
    public partial int DetectedMfds { get; set; }

    private void RefreshHardware() => DetectedMfds = HardwarePresentationProjector.Project(_hardwareProvider.GetDevices()).PhysicalMfds.Count(d => d.IsPresent);

    public bool CanStart =>
        _sessionOrchestrator.CanStart && _configuration.Validation.IsLaunchable;

    public bool CanStop => _sessionOrchestrator.CanStop;

    partial void OnSelectedPageChanged(LauncherPageKey value)
    {
        SyncSelectedNavItem(value);

        if (_navigation.CurrentPage != value)
        {
            _navigation.Navigate(value);
        }
    }

    partial void OnSelectedNavItemChanged(LauncherNavItem? value)
    {
        if (value is not null && SelectedPage != value.Key)
        {
            SelectedPage = value.Key;
        }
    }

    [RelayCommand(CanExecute = nameof(CanStart))]
    private async Task StartAsync()
    {
        await _sessionOrchestrator.StartAsync().ConfigureAwait(true);
        RefreshSessionState();
    }

    [RelayCommand(CanExecute = nameof(CanStop))]
    private async Task StopAsync()
    {
        await _sessionOrchestrator.StopAsync().ConfigureAwait(true);
        RefreshSessionState();
    }

    private void OnRuntimeSnapshotChanged(object? sender, RuntimeStateSnapshot snapshot) =>
        _ui.Post(() => ApplySnapshot(snapshot));

    private void OnDiagnosticsChanged(object? sender, EventArgs e) =>
        _ui.Post(RefreshSessionState);

    private void OnHardwareDevicesChanged(object? sender, EventArgs e)
    {
        _physicalSetup.Apply(persist: true);
        _ui.Post(RefreshHardware);
        _ui.Post(RefreshSessionState);
    }

    private void OnNavigated(object? sender, EventArgs e)
    {
        if (SelectedPage != _navigation.CurrentPage)
        {
            SelectedPage = _navigation.CurrentPage;
        }
    }

    private void RefreshSessionState() => ApplySnapshot(_runtimeState.Current);

    private void ApplySnapshot(RuntimeStateSnapshot snap)
    {
        SimulatorState = snap.ConnectionState;
        PowerState = snap.SessionState;
        SessionStatusLabel = ProductChromeLabels.FormatSessionStatus(snap.SessionState);
        IsSessionRunning = snap.SessionState == SessionState.Running;
        ConnectionStatusLabel = ProductChromeLabels.FormatSimulatorStatus(snap.ConnectionState, snap.ConnectionStatusLabel);

        var session = _sessionOrchestrator.CurrentSession;
        RuntimeInstanceCount = session?.RuntimeInstanceCount ?? 0;
        ReadyInstanceCount = session?.ReadyInstanceCount ?? 0;
        FaultedInstanceCount = session?.FaultedInstanceCount ?? 0;

        SessionMessage = snap.FaultReason
            ?? _sessionOrchestrator.LastStartResult?.Message
            ?? _sessionOrchestrator.LastStopResult?.Message
            ?? string.Empty;

        var isLaunchable = _configuration.Validation.IsLaunchable;
        GeneralStatusLabel = ProductChromeLabels.FormatGeneralStatus(snap.SessionState, isLaunchable);

        var cfg = _configuration.Current;
        var profileName = cfg.UxProfiles.FirstOrDefault(p => p.Id == cfg.ActiveUxProfileId)?.Name
            ?? cfg.DisplayName;
        ActiveProfileLabel = ProductChromeLabels.FormatProfileLabel(profileName);

        HardwareStatusLabel = ProductChromeLabels.FormatHardwareStatus(
            snap.SessionState,
            isLaunchable,
            ReadyInstanceCount,
            RuntimeInstanceCount);

        SaveStatusLabel = isLaunchable ? "Configuration ready" : "Setup required";

        OnPropertyChanged(nameof(CanStart));
        OnPropertyChanged(nameof(CanStop));
        StartCommand.NotifyCanExecuteChanged();
        StopCommand.NotifyCanExecuteChanged();
    }

    private void SyncSelectedNavItem(LauncherPageKey page)
    {
        var match = NavItems.FirstOrDefault(i => i.Key == page);
        if (!Equals(SelectedNavItem, match))
        {
            SelectedNavItem = match;
        }

        foreach (var item in NavItems)
        {
            item.IsSelected = item.Key == page;
        }
    }
}

/// <summary>015.8 — presentation nav row with explicit selected flag for reliable rail chrome.</summary>
public sealed partial class LauncherNavItem : ObservableObject
{
    public LauncherNavItem(LauncherPageKey key, string label, string glyph)
    {
        Key = key;
        Label = label;
        Glyph = glyph;
    }

    public LauncherPageKey Key { get; }

    public string Label { get; }

    public string Glyph { get; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(SelectedChromeOpacity))]
    [NotifyPropertyChangedFor(nameof(SelectedVisibility))]
    [NotifyPropertyChangedFor(nameof(IdleVisibility))]
    public partial bool IsSelected { get; set; }

    public double SelectedChromeOpacity => IsSelected ? 1 : 0;

    public Microsoft.UI.Xaml.Visibility SelectedVisibility =>
        IsSelected ? Microsoft.UI.Xaml.Visibility.Visible : Microsoft.UI.Xaml.Visibility.Collapsed;

    public Microsoft.UI.Xaml.Visibility IdleVisibility =>
        IsSelected ? Microsoft.UI.Xaml.Visibility.Collapsed : Microsoft.UI.Xaml.Visibility.Visible;

    public override string ToString() => Label;
}
