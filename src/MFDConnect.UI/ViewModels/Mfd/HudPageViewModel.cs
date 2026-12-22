using CommunityToolkit.Mvvm.ComponentModel;
using MFDConnect.Shared.Contracts;
using MFDConnect.Shared.Models.AircraftState;
using MFDConnect.Shared.Models.Builder;
using MFDConnect.Shared.Models.Mfd;
using MFDConnect.Shared.Presentation;
using MFDConnect.Shared.Presentation.Hud;

namespace MFDConnect.UI.ViewModels.Mfd;

public enum HudFlirMode { Off, WhiteHot, BlackHot }

/// <summary>
/// HUD — primary MFD page. Telemetry updates set interpolator targets;
/// the view advances display cadence via CompositionTarget when the WinUI tree is live.
/// Contextual stubs prepared for 016.5 (Declutter / Overlay / Brightness / Symbology) — not implemented.
/// </summary>
public partial class HudPageViewModel : ObservableObject, IMfdContextualActionProvider, IDisposable
{
    private readonly IAircraftStateService _aircraft;
    private readonly IMfdNavigationService _navigation;
    private readonly IUiThreadMarshaler _ui;
    private readonly IDisposable _subscription;
    private readonly HudDisplayInterpolator _interpolator = new();
    private bool _disposed;
    private readonly UiFrameGate _updates = new();
    private void QueueLatest(Action apply) => _updates.Offer(_ui, () => { if (!_disposed) apply(); });
    private bool _liveDisplay;

    public HudPageViewModel(
        IAircraftStateService aircraft,
        IMfdNavigationService navigation,
        IUiThreadMarshaler ui)
    {
        _aircraft = aircraft ?? throw new ArgumentNullException(nameof(aircraft));
        _navigation = navigation ?? throw new ArgumentNullException(nameof(navigation));
        _ui = ui ?? throw new ArgumentNullException(nameof(ui));

        ApplyState(_aircraft.Current);
        Symbology = _interpolator.Displayed;
        _subscription = _aircraft.Subscribe(_ => QueueLatest(() => ApplyState(_aircraft.Current)));
        _navigation.ContextualActions.Register(this);
    }

    public MfdPageKey Page => MfdPageKey.Hud;

    public HudFlirMode Flir { get; private set; }
    internal AircraftState? FlirState => _aircraft.Current;
    internal string FlirLabel => Flir switch
    {
        HudFlirMode.WhiteHot => "WHOT",
        HudFlirMode.BlackHot => "BHOT",
        _ => "OFF"
    };

    public string PageTitle { get; } = "HUD";

    /// <summary>Display interpolator — advanced by the view on CompositionTarget.Rendering.</summary>
    public HudDisplayInterpolator Interpolator => _interpolator;

    [ObservableProperty]
    public partial HudSymbologyModel Symbology { get; set; } = HudSymbologyModel.Empty;

    [ObservableProperty]
    public partial string SequenceLabel { get; set; } = TelemetryDisplay.Placeholder;

    [ObservableProperty]
    public partial bool HasAirspeed { get; set; }

    [ObservableProperty]
    public partial bool HasAltitude { get; set; }

    public IReadOnlyList<MfdContextualPageAction> GetActions() =>
    (MfdContextualPageAction[])[
        new MfdContextualPageAction(HudActionIds.Flir, "FLIR", BuilderOsbEdge.Bottom, 5, StateLabel: FlirLabel),
        new MfdContextualPageAction(
            HudActionIds.Declutter, "DECLUTTER", BuilderOsbEdge.Left, 1, IsImplemented: false),
        new MfdContextualPageAction(
            HudActionIds.Overlay, "OVERLAY", BuilderOsbEdge.Left, 2, IsImplemented: false),
        new MfdContextualPageAction(
            HudActionIds.Brightness, "BRIGHT", BuilderOsbEdge.Right, 1, IsImplemented: false),
        new MfdContextualPageAction(
            HudActionIds.Symbology, "SYM", BuilderOsbEdge.Right, 2, IsImplemented: false),
    ];

    public bool TryInvoke(string actionId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(actionId);

        if (actionId == HudActionIds.Flir)
        {
            Flir = Flir switch
            {
                HudFlirMode.Off => HudFlirMode.WhiteHot,
                HudFlirMode.WhiteHot => HudFlirMode.BlackHot,
                _ => HudFlirMode.Off
            };
            _navigation.ContextualActions.RefreshActiveActions();
            return true;
        }

        // Prepared stubs — owned no-ops until a later module implements them.
        return actionId is HudActionIds.Declutter
            or HudActionIds.Overlay
            or HudActionIds.Brightness
            or HudActionIds.Symbology;
    }

    private void ApplyState(AircraftState? state)
    {
        var projected = HudSymbologyProjector.Project(state);
        _interpolator.SetTarget(projected);

        // When the view drives the display (CompositionTarget ~60 Hz), only update the target and
        // let AdvanceDisplay interpolate — snapping here would collapse motion to the telemetry
        // cadence (the "1 FPS" feel). Headless / first frame still publishes immediately.
        if (!_liveDisplay && _interpolator.Tick(1.0))
        {
            Symbology = _interpolator.Displayed;
        }

        if (state is null)
        {
            SequenceLabel = TelemetryDisplay.Placeholder;
            HasAirspeed = false;
            HasAltitude = false;
            return;
        }

        SequenceLabel = state.Metadata.Sequence.ToString();
        HasAirspeed = projected.HasIas;
        HasAltitude = projected.HasAltitude;
    }

    /// <summary>The view calls this when its CompositionTarget render loop starts driving the display.</summary>
    public void BeginLiveDisplay() => _liveDisplay = true;

    /// <summary>The view calls this when it stops driving the display (unloaded).</summary>
    public void EndLiveDisplay() => _liveDisplay = false;

    /// <summary>Called by the live view each composition frame.</summary>
    public void AdvanceDisplay(double dtSeconds)
    {
        if (_interpolator.Tick(dtSeconds))
        {
            Symbology = _interpolator.Displayed;
        }
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _navigation.ContextualActions.Unregister(this);
        _subscription.Dispose();
    }
}
