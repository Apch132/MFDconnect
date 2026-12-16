using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using MFDConnect.Core.Hardware;
using MFDConnect.Shared;
using MFDConnect.Shared.Contracts;
using MFDConnect.Shared.Models;
using MFDConnect.Shared.Models.Builder;
using MFDConnect.Shared.Models.Display;
using MFDConnect.Shared.Models.Hardware;
using MFDConnect.Shared.Models.Mfd;

namespace MFDConnect.UI.ViewModels.Mfd;

/// <summary>
/// HARDWARE — runtime MFD observation page (010.4). Not the Launcher Hardware panel.
/// Read-only status + optional REFRESH/RESCAN via existing providers.
/// Contextual OSB actions owned via <see cref="IMfdContextualActionEngine"/> (016.5).
/// </summary>
public partial class HardwareRuntimePageViewModel : ObservableObject, IMfdContextualActionProvider, IDisposable
{
    private readonly IMfdNavigationService _navigation;
    private readonly IHardwareProvider _hardware;
    private readonly IDisplayProvider _displays;
    private readonly IDiagnosticService _diagnostics;
    private readonly IHardwareInputBus _inputBus;
    private readonly IUiThreadMarshaler _ui;
    private readonly IHardwareInputReaderHost? _inputHost;
    private readonly IHardwareDiscoveryDiagnostics? _discovery;
    private bool _disposed;
    private int _cursorIndex;
    private DateTimeOffset? _lastActivityUtc;
    private string? _lastEventSummary;

    public HardwareRuntimePageViewModel(
        IMfdNavigationService navigation,
        IHardwareProvider hardware,
        IDisplayProvider displays,
        IDiagnosticService diagnostics,
        IHardwareInputBus inputBus,
        IUiThreadMarshaler ui,
        IHardwareInputReaderHost? inputHost = null)
    {
        _navigation = navigation ?? throw new ArgumentNullException(nameof(navigation));
        _hardware = hardware ?? throw new ArgumentNullException(nameof(hardware));
        _displays = displays ?? throw new ArgumentNullException(nameof(displays));
        _diagnostics = diagnostics ?? throw new ArgumentNullException(nameof(diagnostics));
        _inputBus = inputBus ?? throw new ArgumentNullException(nameof(inputBus));
        _ui = ui ?? throw new ArgumentNullException(nameof(ui));
        _inputHost = inputHost;
        _discovery = hardware as IHardwareDiscoveryDiagnostics;

        Rows = [];
        CurrentSection = HardwareRuntimeSection.Root;
        ApplyAll();

        _hardware.DevicesChanged += OnHardwareChanged;
        _displays.DisplaysChanged += OnDisplaysChanged;
        _diagnostics.Changed += OnDiagnosticsChanged;
        _inputBus.InputReceived += OnInputReceived;
        _navigation.ContextualActions.Register(this);
    }

    public MfdPageKey Page => MfdPageKey.Hardware;

    public string PageTitle { get; } = "HARDWARE";

    public string PageSubtitle { get; } = "Runtime observation · physical commands · not Launcher config";

    public ObservableCollection<HardwareRuntimeMenuRow> Rows { get; }

    [ObservableProperty]
    public partial HardwareRuntimeSection CurrentSection { get; set; }

    [ObservableProperty]
    public partial string SectionLabel { get; set; } = "HARDWARE";

    [ObservableProperty]
    public partial string StatusLabel { get; set; } = "Select a section";

    [ObservableProperty]
    public partial string ModeLabel { get; set; } = "OBSERVE";

    public IReadOnlyList<MfdContextualPageAction> GetActions() =>
    (MfdContextualPageAction[])[
        new MfdContextualPageAction(HardwareRuntimeActionIds.Up, "UP", BuilderOsbEdge.Left, 1),
        new MfdContextualPageAction(HardwareRuntimeActionIds.Down, "DOWN", BuilderOsbEdge.Left, 2),
        new MfdContextualPageAction(HardwareRuntimeActionIds.Select, "SELECT", BuilderOsbEdge.Left, 3),
        new MfdContextualPageAction(HardwareRuntimeActionIds.Back, "BACK", BuilderOsbEdge.Left, 4),
        new MfdContextualPageAction(HardwareRuntimeActionIds.Refresh, "REFRESH", BuilderOsbEdge.Left, 5),
    ];

    public bool TryInvoke(string actionId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(actionId);

        switch (actionId)
        {
            case HardwareRuntimeActionIds.Open:
            case HardwareRuntimeActionIds.Root:
            case HardwareRuntimeActionIds.Mfd:
            case HardwareRuntimeActionIds.Display:
            case HardwareRuntimeActionIds.Inputs:
            case HardwareRuntimeActionIds.Diagnostics:
            case HardwareRuntimeActionIds.Up:
            case HardwareRuntimeActionIds.Down:
            case HardwareRuntimeActionIds.Select:
            case HardwareRuntimeActionIds.Back:
            case HardwareRuntimeActionIds.Refresh:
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
            case HardwareRuntimeActionIds.Open:
            case HardwareRuntimeActionIds.Root:
                EnterSection(HardwareRuntimeSection.Root);
                break;
            case HardwareRuntimeActionIds.Mfd:
                EnterSection(HardwareRuntimeSection.Mfd);
                break;
            case HardwareRuntimeActionIds.Display:
                EnterSection(HardwareRuntimeSection.Display);
                break;
            case HardwareRuntimeActionIds.Inputs:
                EnterSection(HardwareRuntimeSection.Inputs);
                break;
            case HardwareRuntimeActionIds.Diagnostics:
                EnterSection(HardwareRuntimeSection.Diagnostics);
                break;
            case HardwareRuntimeActionIds.Up:
                MoveCursor(-1);
                break;
            case HardwareRuntimeActionIds.Down:
                MoveCursor(1);
                break;
            case HardwareRuntimeActionIds.Select:
                SelectCurrent();
                break;
            case HardwareRuntimeActionIds.Back:
                GoBackInMenu();
                break;
            case HardwareRuntimeActionIds.Refresh:
                RefreshProviders();
                break;
            default:
                return;
        }

        ApplyAll();
    }

    private void EnterSection(HardwareRuntimeSection section)
    {
        CurrentSection = section;
        _cursorIndex = 0;
        StatusLabel = section == HardwareRuntimeSection.Root
            ? "Select a section"
            : "UP/DOWN · SELECT · BACK";
        ModeLabel = "OBSERVE";
    }

    private void MoveCursor(int delta)
    {
        var count = BuildRows().Count;
        if (count <= 0)
        {
            return;
        }

        _cursorIndex = HardwareRuntimePresentationProjector.ClampIndex(_cursorIndex + delta, count);
        StatusLabel = "UP/DOWN · SELECT · BACK";
    }

    private void SelectCurrent()
    {
        var rows = BuildRows();
        if (rows.Count == 0)
        {
            return;
        }

        _cursorIndex = HardwareRuntimePresentationProjector.ClampIndex(_cursorIndex, rows.Count);
        var row = rows[_cursorIndex];

        switch (CurrentSection)
        {
            case HardwareRuntimeSection.Root:
                if (row.Id == "root.refresh")
                {
                    RefreshProviders();
                    return;
                }

                EnterSection(row.Id switch
                {
                    "root.mfd" => HardwareRuntimeSection.Mfd,
                    "root.display" => HardwareRuntimeSection.Display,
                    "root.inputs" => HardwareRuntimeSection.Inputs,
                    "root.diagnostics" => HardwareRuntimeSection.Diagnostics,
                    _ => HardwareRuntimeSection.Root,
                });
                return;

            default:
                StatusLabel = row.Capability switch
                {
                    HardwareRuntimeItemCapability.NotImplemented =>
                        HardwareRuntimePresentationProjector.NotImplementedLabel,
                    HardwareRuntimeItemCapability.Unavailable =>
                        HardwareRuntimePresentationProjector.UnavailableLabel,
                    HardwareRuntimeItemCapability.ReadOnly => "Read-only",
                    HardwareRuntimeItemCapability.Action => StatusLabel,
                    _ => StatusLabel,
                };
                break;
        }
    }

    private void RefreshProviders()
    {
        _hardware.Refresh();
        _displays.Refresh();
        StatusLabel = "REFRESHed · observation rescanned";
        ModeLabel = "OBSERVE";
    }

    private void GoBackInMenu()
    {
        if (CurrentSection == HardwareRuntimeSection.Root)
        {
            _navigation.GoBack();
            return;
        }

        EnterSection(HardwareRuntimeSection.Root);
    }

    private void OnHardwareChanged(object? sender, EventArgs e) =>
        _ui.Post(ApplyAll);

    private void OnDisplaysChanged(object? sender, EventArgs e) =>
        _ui.Post(ApplyAll);

    private void OnDiagnosticsChanged(object? sender, EventArgs e) =>
        _ui.Post(ApplyAll);

    private void OnInputReceived(object? sender, HardwareInputEvent e)
    {
        _lastActivityUtc = e.TimestampUtc;
        _lastEventSummary = SummarizeEvent(e);
        _ui.Post(ApplyAll);
    }

    private void ApplyAll()
    {
        var rows = BuildRows();
        _cursorIndex = HardwareRuntimePresentationProjector.ClampIndex(_cursorIndex, rows.Count);
        rows = BuildRows();

        SectionLabel = HardwareRuntimePresentationProjector.SectionLabel(CurrentSection);
        Rows.Clear();
        foreach (var row in rows)
        {
            Rows.Add(row);
        }
    }

    private IReadOnlyList<HardwareRuntimeMenuRow> BuildRows() =>
        CurrentSection switch
        {
            HardwareRuntimeSection.Mfd => ProjectMfdRows(),
            HardwareRuntimeSection.Display => ProjectDisplayRows(),
            HardwareRuntimeSection.Inputs => ProjectInputsRows(),
            HardwareRuntimeSection.Diagnostics => ProjectDiagnosticsRows(),
            _ => HardwareRuntimePresentationProjector.ProjectRoot(_cursorIndex),
        };

    private IReadOnlyList<HardwareRuntimeMenuRow> ProjectMfdRows()
    {
        var mfd = SelectPrimaryMfd(_hardware.GetDevices());
        var reader = SelectPrimaryReader(_inputHost);

        string connection;
        HardwareRuntimeItemCapability connectionCap;
        if (mfd is null)
        {
            connection = _hardware.DeviceCount == 0 ? "DISCONNECTED" : "UNAVAILABLE";
            connectionCap = _hardware.DeviceCount == 0
                ? HardwareRuntimeItemCapability.ReadOnly
                : HardwareRuntimeItemCapability.Unavailable;
        }
        else
        {
            connection = FormatConnection(mfd.ConnectionStatus, mfd.IsPresent);
            connectionCap = HardwareRuntimeItemCapability.ReadOnly;
        }

        var identity = mfd?.Name;
        var identityCap = string.IsNullOrWhiteSpace(identity)
            ? HardwareRuntimeItemCapability.Unavailable
            : HardwareRuntimeItemCapability.ReadOnly;

        string vidPid;
        HardwareRuntimeItemCapability vidPidCap;
        if (mfd?.Identity.VendorId is { } vid && mfd.Identity.ProductId is { } pid)
        {
            vidPid = $"0x{vid:X4} / 0x{pid:X4}";
            vidPidCap = HardwareRuntimeItemCapability.ReadOnly;
        }
        else
        {
            vidPid = HardwareRuntimePresentationProjector.UnavailableLabel;
            vidPidCap = HardwareRuntimeItemCapability.Unavailable;
        }

        string inputStream;
        HardwareRuntimeItemCapability inputStreamCap;
        if (_inputHost is null)
        {
            inputStream = HardwareRuntimePresentationProjector.UnavailableLabel;
            inputStreamCap = HardwareRuntimeItemCapability.Unavailable;
        }
        else if (reader is null)
        {
            inputStream = _inputHost.IsRunning ? "NO READER" : "STOPPED";
            inputStreamCap = HardwareRuntimeItemCapability.ReadOnly;
        }
        else
        {
            inputStream = FormatRuntimeState(reader.State);
            inputStreamCap = HardwareRuntimeItemCapability.ReadOnly;
        }

        var lastUtc = _lastActivityUtc
            ?? reader?.CurrentSnapshot?.CapturedUtc
            ?? mfd?.LastObservedUtc;
        string lastActivity;
        HardwareRuntimeItemCapability lastCap;
        if (lastUtc is null)
        {
            lastActivity = HardwareRuntimePresentationProjector.UnavailableLabel;
            lastCap = HardwareRuntimeItemCapability.Unavailable;
        }
        else
        {
            lastActivity = lastUtc.Value.ToString("HH:mm:ss") + "Z";
            lastCap = HardwareRuntimeItemCapability.ReadOnly;
        }

        var status = string.IsNullOrWhiteSpace(mfd?.Status)
            ? HardwareRuntimePresentationProjector.UnavailableLabel
            : mfd!.Status;
        var statusCap = mfd is null
            ? HardwareRuntimeItemCapability.Unavailable
            : HardwareRuntimeItemCapability.ReadOnly;

        string anomaly;
        HardwareRuntimeItemCapability anomalyCap;
        if (!string.IsNullOrWhiteSpace(mfd?.ReadError))
        {
            anomaly = mfd!.ReadError!;
            anomalyCap = HardwareRuntimeItemCapability.ReadOnly;
        }
        else if (mfd?.ConnectionStatus == HardwareConnectionStatus.Faulted
                 || reader?.State == HardwareRuntimeState.Faulted)
        {
            anomaly = "FAULTED";
            anomalyCap = HardwareRuntimeItemCapability.ReadOnly;
        }
        else if (reader?.CurrentSnapshot?.LastError is { Length: > 0 } snapErr)
        {
            anomaly = snapErr;
            anomalyCap = HardwareRuntimeItemCapability.ReadOnly;
        }
        else if (mfd is null)
        {
            anomaly = HardwareRuntimePresentationProjector.UnavailableLabel;
            anomalyCap = HardwareRuntimeItemCapability.Unavailable;
        }
        else
        {
            anomaly = "NONE";
            anomalyCap = HardwareRuntimeItemCapability.ReadOnly;
        }

        return HardwareRuntimePresentationProjector.ProjectMfd(
            _cursorIndex,
            connection,
            connectionCap,
            identity ?? HardwareRuntimePresentationProjector.UnavailableLabel,
            identityCap,
            vidPid,
            vidPidCap,
            inputStream,
            inputStreamCap,
            lastActivity,
            lastCap,
            status,
            statusCap,
            anomaly,
            anomalyCap);
    }

    private IReadOnlyList<HardwareRuntimeMenuRow> ProjectDisplayRows()
    {
        var d1 = SelectPrimaryD1(_displays.GetDisplays());

        string presence;
        HardwareRuntimeItemCapability presenceCap;
        if (d1 is null)
        {
            presence = "ABSENT";
            presenceCap = HardwareRuntimeItemCapability.ReadOnly;
        }
        else if (!d1.IsAvailable)
        {
            presence = "UNAVAILABLE";
            presenceCap = HardwareRuntimeItemCapability.Unavailable;
        }
        else
        {
            presence = d1.Classification switch
            {
                D1Classification.Confirmed => "DETECTED (CONFIRMED)",
                D1Classification.Probable => "DETECTED (PROBABLE)",
                _ => "CANDIDATE",
            };
            presenceCap = HardwareRuntimeItemCapability.ReadOnly;
        }

        string resolution;
        HardwareRuntimeItemCapability resolutionCap;
        if (d1 is null)
        {
            resolution = HardwareRuntimePresentationProjector.UnavailableLabel;
            resolutionCap = HardwareRuntimeItemCapability.Unavailable;
        }
        else
        {
            resolution = $"{d1.BoundsWidth}×{d1.BoundsHeight}";
            resolutionCap = HardwareRuntimeItemCapability.ReadOnly;
        }

        string classification;
        HardwareRuntimeItemCapability classCap;
        if (d1 is null)
        {
            classification = HardwareRuntimePresentationProjector.UnavailableLabel;
            classCap = HardwareRuntimeItemCapability.Unavailable;
        }
        else
        {
            classification = d1.Classification.ToString().ToUpperInvariant();
            classCap = HardwareRuntimeItemCapability.ReadOnly;
        }

        return HardwareRuntimePresentationProjector.ProjectDisplay(
            _cursorIndex,
            presence,
            presenceCap,
            resolution,
            resolutionCap,
            classification,
            classCap);
    }

    private IReadOnlyList<HardwareRuntimeMenuRow> ProjectInputsRows()
    {
        var reader = SelectPrimaryReader(_inputHost);
        var snapshot = reader?.CurrentSnapshot;

        string buttons;
        HardwareRuntimeItemCapability buttonsCap;
        string axis;
        HardwareRuntimeItemCapability axisCap;
        string threePos;
        HardwareRuntimeItemCapability threePosCap;

        if (snapshot is null)
        {
            var mfd = SelectPrimaryMfd(_hardware.GetDevices());
            var caps = mfd?.Capabilities;
            if (caps?.ButtonCount is int btn)
            {
                buttons = $"0/{btn} pressed · no live snapshot";
                buttonsCap = HardwareRuntimeItemCapability.ReadOnly;
            }
            else
            {
                buttons = HardwareRuntimePresentationProjector.UnavailableLabel;
                buttonsCap = HardwareRuntimeItemCapability.Unavailable;
            }

            if (caps?.AxisCount is int ax)
            {
                axis = $"{ax} expected · no live value";
                axisCap = HardwareRuntimeItemCapability.ReadOnly;
            }
            else
            {
                axis = HardwareRuntimePresentationProjector.UnavailableLabel;
                axisCap = HardwareRuntimeItemCapability.Unavailable;
            }

            if (caps?.ThreePositionSwitchCount is int sw)
            {
                threePos = $"{sw} expected · no live position";
                threePosCap = HardwareRuntimeItemCapability.ReadOnly;
            }
            else
            {
                threePos = HardwareRuntimePresentationProjector.UnavailableLabel;
                threePosCap = HardwareRuntimeItemCapability.Unavailable;
            }
        }
        else
        {
            var pressed = snapshot.Buttons.Count(b => b.IsPressed);
            buttons = $"{pressed}/{snapshot.Buttons.Count} pressed";
            buttonsCap = HardwareRuntimeItemCapability.ReadOnly;

            if (snapshot.Axes.Count == 0)
            {
                axis = HardwareRuntimePresentationProjector.UnavailableLabel;
                axisCap = HardwareRuntimeItemCapability.Unavailable;
            }
            else
            {
                var primary = snapshot.Axes[0];
                axis = $"n={primary.NormalizedValue:0.000} · raw={primary.RawValue:0.###}";
                axisCap = HardwareRuntimeItemCapability.ReadOnly;
            }

            if (snapshot.Switches.Count == 0)
            {
                threePos = HardwareRuntimePresentationProjector.UnavailableLabel;
                threePosCap = HardwareRuntimeItemCapability.Unavailable;
            }
            else
            {
                threePos = FormatSwitch(snapshot.Switches[0].Position);
                threePosCap = HardwareRuntimeItemCapability.ReadOnly;
            }
        }

        string lastEvent;
        HardwareRuntimeItemCapability lastCap;
        if (string.IsNullOrWhiteSpace(_lastEventSummary))
        {
            lastEvent = HardwareRuntimePresentationProjector.UnavailableLabel;
            lastCap = HardwareRuntimeItemCapability.Unavailable;
        }
        else
        {
            lastEvent = _lastEventSummary!;
            lastCap = HardwareRuntimeItemCapability.ReadOnly;
        }

        return HardwareRuntimePresentationProjector.ProjectInputs(
            _cursorIndex,
            buttons,
            buttonsCap,
            axis,
            axisCap,
            threePos,
            threePosCap,
            lastEvent,
            lastCap);
    }

    private IReadOnlyList<HardwareRuntimeMenuRow> ProjectDiagnosticsRows()
    {
        var mfd = SelectPrimaryMfd(_hardware.GetDevices());
        var reader = SelectPrimaryReader(_inputHost);
        var providers = _diagnostics.GetProviderStatuses();
        var hardwareStatus = FirstStatus(providers, "HardwareProvider");
        var d1Status = FirstStatus(providers, "D1Classifier")
            ?? FirstStatus(providers, "DisplayProvider");

        string health;
        HardwareRuntimeItemCapability healthCap;
        if (mfd?.ConnectionStatus == HardwareConnectionStatus.Faulted
            || reader?.State == HardwareRuntimeState.Faulted
            || !string.IsNullOrWhiteSpace(mfd?.ReadError))
        {
            health = "FAULTED";
            healthCap = HardwareRuntimeItemCapability.ReadOnly;
        }
        else if (_hardware.HasPendingHardwareChange || _displays.HasPendingDisplayChange)
        {
            health = "DEGRADED";
            healthCap = HardwareRuntimeItemCapability.ReadOnly;
        }
        else if (mfd is null && _displays.MfdCandidateCount == 0)
        {
            health = "DEGRADED";
            healthCap = HardwareRuntimeItemCapability.ReadOnly;
        }
        else if (mfd is not null || _displays.MfdCandidateCount > 0)
        {
            health = "NOMINAL";
            healthCap = HardwareRuntimeItemCapability.ReadOnly;
        }
        else
        {
            health = HardwareRuntimePresentationProjector.UnavailableLabel;
            healthCap = HardwareRuntimeItemCapability.Unavailable;
        }

        string message;
        HardwareRuntimeItemCapability messageCap;
        if (!string.IsNullOrWhiteSpace(mfd?.ReadError))
        {
            message = mfd!.ReadError!;
            messageCap = HardwareRuntimeItemCapability.ReadOnly;
        }
        else if (!string.IsNullOrWhiteSpace(_discovery?.LastGlobalError))
        {
            message = _discovery!.LastGlobalError!;
            messageCap = HardwareRuntimeItemCapability.ReadOnly;
        }
        else if (!string.IsNullOrWhiteSpace(hardwareStatus) || !string.IsNullOrWhiteSpace(d1Status))
        {
            message = string.Join(" · ", new[] { hardwareStatus, d1Status }.Where(s => !string.IsNullOrWhiteSpace(s)));
            messageCap = HardwareRuntimeItemCapability.ReadOnly;
        }
        else
        {
            message = HardwareRuntimePresentationProjector.UnavailableLabel;
            messageCap = HardwareRuntimeItemCapability.Unavailable;
        }

        string freshness;
        HardwareRuntimeItemCapability freshnessCap;
        if (_discovery?.LastRefreshUtc is { } refreshUtc)
        {
            freshness = refreshUtc.ToString("HH:mm:ss") + "Z";
            freshnessCap = HardwareRuntimeItemCapability.ReadOnly;
        }
        else if (mfd?.LastObservedUtc is { } observed)
        {
            freshness = observed.ToString("HH:mm:ss") + "Z";
            freshnessCap = HardwareRuntimeItemCapability.ReadOnly;
        }
        else
        {
            freshness = HardwareRuntimePresentationProjector.UnavailableLabel;
            freshnessCap = HardwareRuntimeItemCapability.Unavailable;
        }

        var pending = (_hardware.HasPendingHardwareChange || _displays.HasPendingDisplayChange)
            ? "YES"
            : "NO";

        return HardwareRuntimePresentationProjector.ProjectDiagnostics(
            _cursorIndex,
            health,
            healthCap,
            message,
            messageCap,
            freshness,
            freshnessCap,
            pending,
            HardwareRuntimeItemCapability.ReadOnly,
            ProductInfo.Version);
    }

    private static ObservedHardwareDevice? SelectPrimaryMfd(IReadOnlyList<ObservedHardwareDevice> devices) =>
        devices.FirstOrDefault(d => d.IsMfdCandidate && d.IsPresent)
        ?? devices.FirstOrDefault(d => d.IsMfdCandidate)
        ?? devices.FirstOrDefault(d => d.Classification == HardwareClassification.PhysicalMfd);

    private static DisplayInfo? SelectPrimaryD1(IReadOnlyList<DisplayInfo> displays) =>
        displays.FirstOrDefault(d =>
            d.IsMfdCandidate
            && (d.Classification is D1Classification.Confirmed or D1Classification.Probable))
        ?? displays.FirstOrDefault(d => d.IsMfdCandidate);

    private static IHardwareInputReader? SelectPrimaryReader(IHardwareInputReaderHost? host) =>
        host?.ActiveReaders.FirstOrDefault();

    private static string FormatConnection(HardwareConnectionStatus status, bool isPresent) =>
        status switch
        {
            HardwareConnectionStatus.Faulted => "FAULTED",
            HardwareConnectionStatus.Connecting => "CONNECTING",
            HardwareConnectionStatus.Present when isPresent => "CONNECTED",
            HardwareConnectionStatus.Absent => "DISCONNECTED",
            _ => isPresent ? "CONNECTED" : "DISCONNECTED",
        };

    private static string FormatRuntimeState(HardwareRuntimeState state) =>
        state switch
        {
            HardwareRuntimeState.Ready => "READY",
            HardwareRuntimeState.Connecting => "CONNECTING",
            HardwareRuntimeState.Faulted => "FAULTED",
            HardwareRuntimeState.Stopping => "STOPPING",
            HardwareRuntimeState.Stopped => "STOPPED",
            HardwareRuntimeState.Disconnected => "DISCONNECTED",
            _ => state.ToString().ToUpperInvariant(),
        };

    private static string FormatSwitch(SwitchLogicalPosition position) =>
        position switch
        {
            SwitchLogicalPosition.Position1 => "POS1",
            SwitchLogicalPosition.Position2 => "POS2",
            SwitchLogicalPosition.Position3 => "POS3",
            _ => "UNKNOWN",
        };

    private static string SummarizeEvent(HardwareInputEvent e) =>
        e switch
        {
            ButtonPressedEvent b => $"BTN ↓ {ShortControl(b.ControlId)}",
            ButtonReleasedEvent b => $"BTN ↑ {ShortControl(b.ControlId)}",
            AxisChangedEvent a => $"AXIS {a.NormalizedValue:0.00}",
            SwitchPositionChangedEvent s => $"SW {FormatSwitch(s.Position)}",
            EncoderSteppedEvent enc => $"ENC {enc.Direction}",
            DeviceConnectedEvent => "DEVICE CONNECTED",
            DeviceDisconnectedEvent => "DEVICE DISCONNECTED",
            DeviceFaultedEvent f => $"FAULTED {f.Error}",
            _ => e.GetType().Name,
        };

    private static string ShortControl(string? controlId)
    {
        if (string.IsNullOrWhiteSpace(controlId))
        {
            return "?";
        }

        var slash = controlId.LastIndexOf('/');
        return slash >= 0 && slash < controlId.Length - 1
            ? controlId[(slash + 1)..]
            : controlId;
    }

    private static string? FirstStatus(IReadOnlyList<ComponentStatus> statuses, string name) =>
        statuses.FirstOrDefault(s => s.Name.Equals(name, StringComparison.OrdinalIgnoreCase))?.Status;

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _navigation.ContextualActions.Unregister(this);
        _hardware.DevicesChanged -= OnHardwareChanged;
        _displays.DisplaysChanged -= OnDisplaysChanged;
        _diagnostics.Changed -= OnDiagnosticsChanged;
        _inputBus.InputReceived -= OnInputReceived;
    }
}
