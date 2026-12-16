using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MFDConnect.Core.Aircraft;
using MFDConnect.Core.Navigation;
using MFDConnect.Shared.Models.Telemetry;
using MFDConnect.Shared.Contracts;
using MFDConnect.Shared.Models.AircraftState;
using MFDConnect.Shared.Models.Mfd;
using MFDConnect.Shared.Presentation;
using MFDConnect.Shared.Runtime;

namespace MFDConnect.UI.ViewModels.Mfd;

/// <summary>
/// ENGINE page VM — family layouts from EnginePresentationProjector (016.7.1).
/// Display interpolation lives in views; this holds honest presentation targets.
/// </summary>
public partial class EnginePageViewModel : ObservableObject, IDisposable, IMfdContextualActionProvider
{
    private readonly IAircraftStateService _aircraft;
    private readonly IUiThreadMarshaler _ui;
    private IDisposable? _subscription;
    private bool _disposed;
    private readonly UiFrameGate _updates = new();
    private void QueueLatest(Action apply) => _updates.Offer(_ui, () => { if (!_disposed) apply(); });
    private int _activeEngineIndex;
    private PropulsionFamily _lastFamily = PropulsionFamily.Unknown;
    private bool _live;

    public EnginePageViewModel(IAircraftStateService aircraft, IUiThreadMarshaler ui)
    {
        _aircraft = aircraft ?? throw new ArgumentNullException(nameof(aircraft));
        _ui = ui ?? throw new ArgumentNullException(nameof(ui));
        Synthesis = [];
        PrimaryGauges = [];
        SecondaryGauges = [];
        Warnings = [];
        ApplyState(_aircraft.Current, resetSelection: true);
        Subscribe();
    }

    private void Subscribe()
    {
        _subscription ??= _aircraft.Subscribe(_ => QueueLatest(() =>
        {
            if (_subscription != null) ApplyState(_aircraft.Current, resetSelection: false);
        }));
    }

    private readonly EngineSelection _selection = new();
    public int EngineGeneration { get; private set; }
    public EngineMonitorPresentation? Monitor { get; private set; }
    public bool Systems => _selection.Systems;
    public MfdPageKey Page => MfdPageKey.Engine;
    public IReadOnlyList<MfdContextualPageAction> GetActions() => _selection.Actions();
    public bool TryInvoke(string actionId)
    {
        if (!_live || _disposed || !_selection.Invoke(actionId)) return false;
        _activeEngineIndex = _selection.Index;
        ApplyState(_aircraft.Current, false);
        return true;
    }

    public string PageTitle { get; } = "ENGINE";

    public ObservableCollection<EngineSynthesisRow> Synthesis { get; }

    public ObservableCollection<EngineGaugePresentation> PrimaryGauges { get; }

    public ObservableCollection<EngineGaugePresentation> SecondaryGauges { get; }

    public ObservableCollection<EngineWarningItem> Warnings { get; }

    /// <summary>
    /// Last projected presentation. The family layouts bind to this record directly so the whole
    /// scene is driven by one honest projection rather than a scattering of view-model flags.
    /// </summary>
    public EngineSystemsPresentation Presentation { get; private set; } =
        EnginePresentationProjector.Project(null);

    [ObservableProperty]
    public partial string TitleText { get; set; } = "ENGINE";

    [ObservableProperty]
    public partial string FamilyLabel { get; set; } = "UNKNOWN";

    [ObservableProperty]
    public partial PropulsionFamily Family { get; set; } = PropulsionFamily.Unknown;

    [ObservableProperty]
    public partial int PropulsiveEngineCount { get; set; }

    [ObservableProperty]
    public partial int ActiveEngineIndex { get; set; }

    [ObservableProperty]
    public partial bool ShowEngineSelector { get; set; }

    [ObservableProperty]
    public partial bool ShowSynthesisStrip { get; set; }

    [ObservableProperty]
    public partial bool IsJet { get; set; }

    [ObservableProperty]
    public partial bool IsTurboprop { get; set; }

    [ObservableProperty]
    public partial bool IsPiston { get; set; }

    [ObservableProperty]
    public partial bool IsHelicopter { get; set; }

    [ObservableProperty]
    public partial bool IsUnknownFamily { get; set; } = true;

    [ObservableProperty]
    public partial string JetPowerStateText { get; set; } = TelemetryDisplay.Placeholder;

    [ObservableProperty]
    public partial bool AfterburnerActive { get; set; }

    [ObservableProperty]
    public partial bool AfterburnerSignalAvailable { get; set; }

    [ObservableProperty]
    public partial bool ConditionLeverVisible { get; set; }

    [ObservableProperty]
    public partial double ConditionLeverNormalized { get; set; }

    [ObservableProperty]
    public partial bool MixtureVisible { get; set; }

    [ObservableProperty]
    public partial double MixtureNormalized { get; set; }

    [ObservableProperty]
    public partial bool FeatherVisual { get; set; }

    [ObservableProperty]
    public partial bool ApuVisible { get; set; }

    [ObservableProperty]
    public partial string ApuStatusText { get; set; } = TelemetryDisplay.Placeholder;

    [ObservableProperty]
    public partial bool HasEngineCount { get; set; }

    [ObservableProperty]
    public partial string StatusLabel { get; set; } = "Unavailable";

    [ObservableProperty]
    public partial bool RequiresVisualReset { get; set; }

    // Animation targets (views read these each frame)
    public double? TargetN1 { get; private set; }
    public double? TargetN2 { get; private set; }
    public double? TargetRpm { get; private set; }
    public double? TargetPropRpm { get; private set; }
    public double? TargetThrottle { get; private set; }
    public double? TargetRotorRpmPct { get; private set; }
    public double? TargetTailPitchPct { get; private set; }
    public bool TailPitchIsMeasured { get; private set; }

    public event Action? PresentationChanged;
    public event Action? VisualResetRequested;

    public void BeginLiveDisplay()
    {
        if (_disposed) return;
        Subscribe();
        _live = true;
        ApplyState(_aircraft.Current, false);
    }

    public void EndLiveDisplay()
    {
        _live = false;
        _subscription?.Dispose();
        _subscription = null;
    }

    public bool IsLive => _live;

    [RelayCommand]
    private void SelectEngine(int index)
    {
        if (Monitor != null && !_selection.Invoke($"mfd.engine.{index + 1}")) return;
        if (index == _activeEngineIndex)
        {
            return;
        }

        _activeEngineIndex = index;
        ApplyState(_aircraft.Current, resetSelection: false);
    }

    [RelayCommand]
    private void NextEngine()
    {
        if (PropulsiveEngineCount <= 1)
        {
            return;
        }

        _activeEngineIndex = (_activeEngineIndex + 1) % PropulsiveEngineCount;
        _selection.Invoke($"mfd.engine.{_activeEngineIndex + 1}");
        ApplyState(_aircraft.Current, resetSelection: false);
    }

    private void ApplyState(AircraftState? state, bool resetSelection)
    {
        var engines = state?.Engines;
        if (resetSelection)
        {
            _activeEngineIndex = 0;
        }

        bool connected = state?.Meta.ConnectionState is SimulatorConnectionState.Connected or SimulatorConnectionState.Degraded;
        var panel = connected ? EngineMonitor.Project(engines, _activeEngineIndex) : null;
        EngineGeneration = state?.Metadata.AcquisitionGeneration ?? 0;
        _selection.Observe(EngineGeneration, panel?.Family ?? PropulsionFamily.Unknown,
            panel?.Summary.Length ?? 0);
        if (panel != null && panel.Selected != _selection.Index)
            panel = EngineMonitor.Project(engines, _selection.Index);
        Monitor = panel;
        if (panel != null) _activeEngineIndex = panel.Selected;
        var presentation = EnginePresentationProjector.Project(engines, _activeEngineIndex);
        Presentation = presentation;

        // TEMPORARY (016.7.1C) — publishes the presentation and view-model ends of the chain so a
        // field diagnosis can separate "no presentation" from "view model never refreshed".
        var now = DateTimeOffset.UtcNow;
        EngineChainProbe.Current.RecordPresentation(
            now,
            presentation.FamilyLabel,
            presentation.PropulsiveEngineCount,
            presentation.ActiveEngineIndex,
            presentation.Active is not null,
            presentation.StatusLabel);
        EngineChainProbe.Current.RecordViewModelRefresh(now);

        if (presentation.Family != _lastFamily)
        {
            _lastFamily = presentation.Family;
            _activeEngineIndex = presentation.ActiveEngineIndex;
            RequiresVisualReset = true;
            VisualResetRequested?.Invoke();
        }

        TitleText = presentation.TitleText;
        FamilyLabel = presentation.FamilyLabel;
        Family = presentation.Family;
        PropulsiveEngineCount = presentation.PropulsiveEngineCount;
        HasEngineCount = presentation.PropulsiveEngineCount > 0;
        ActiveEngineIndex = presentation.ActiveEngineIndex;
        _activeEngineIndex = presentation.ActiveEngineIndex;
        ShowEngineSelector = presentation.ShowEngineSelector;
        ShowSynthesisStrip = presentation.ShowSynthesisStrip;
        StatusLabel = presentation.StatusLabel;

        IsJet = presentation.Family == PropulsionFamily.Jet;
        IsTurboprop = presentation.Family == PropulsionFamily.Turboprop;
        IsPiston = presentation.Family == PropulsionFamily.Piston;
        IsHelicopter = presentation.Family == PropulsionFamily.Helicopter;
        IsUnknownFamily = presentation.Family == PropulsionFamily.Unknown;

        Replace(Synthesis, presentation.Synthesis);
        Replace(Warnings, presentation.Warnings);

        ApuVisible = presentation.Apu.IsPresent;
        ApuStatusText = presentation.Apu.StatusText;

        var active = presentation.Active;
        if (active is null)
        {
            PrimaryGauges.Clear();
            SecondaryGauges.Clear();
            JetPowerStateText = TelemetryDisplay.Placeholder;
            AfterburnerActive = false;
            AfterburnerSignalAvailable = false;
            ConditionLeverVisible = false;
            MixtureVisible = false;
            FeatherVisual = false;
            ClearTargets();
            PresentationChanged?.Invoke();
            return;
        }

        Replace(PrimaryGauges, active.PrimaryGauges);
        Replace(SecondaryGauges, active.SecondaryGauges);

        JetPowerStateText = active.JetPowerState switch
        {
            JetPowerState.Idle => "IDLE",
            JetPowerState.Military => "MILITARY",
            JetPowerState.Afterburner => "AFTERBURNER",
            _ => TelemetryDisplay.Placeholder,
        };
        AfterburnerActive = active.AfterburnerActive;
        AfterburnerSignalAvailable = active.AfterburnerSignalAvailable;
        ConditionLeverVisible = active.ConditionLeverAvailable;
        ConditionLeverNormalized = active.ConditionLeverNormalized ?? 0;
        MixtureVisible = active.MixtureAvailable;
        MixtureNormalized = active.MixtureNormalized ?? 0;
        FeatherVisual = active.FeatherVisual;

        TargetN1 = active.N1Percent;
        TargetN2 = active.N2Percent;
        TargetRpm = active.Rpm;
        TargetPropRpm = active.PropRpm;
        TargetThrottle = active.ThrottleNormalized;
        TargetRotorRpmPct = active.RotorRpmPct;
        TargetTailPitchPct = active.TailRotorPitchPct;
        TailPitchIsMeasured = active.TailRotorPitchIsMeasured;

        PresentationChanged?.Invoke();
    }

    private void ClearTargets()
    {
        TargetN1 = TargetN2 = TargetRpm = TargetPropRpm = TargetThrottle = null;
        TargetRotorRpmPct = TargetTailPitchPct = null;
        TailPitchIsMeasured = false;
    }

    public void AcknowledgeVisualReset() => RequiresVisualReset = false;

    private static void Replace<T>(ObservableCollection<T> target, IReadOnlyList<T> source)
    {
        target.Clear();
        foreach (var item in source)
        {
            target.Add(item);
        }
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        EndLiveDisplay();
    }
}
