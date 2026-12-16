using MFDConnect.Shared.Models.Mfd;
using MFDConnect.Shared.Presentation;

namespace MFDConnect.UI.Controls.Avionics.Systems;

/// <summary>
/// JET layout, composed from the original wireframe.
/// <para>
/// Coordinates below are the wireframe's own 1024 × 1024 measurements scaled into the 768 × 768
/// useful area (<see cref="EngineSceneKit.MockupScale"/>). The L1–R6 button columns of the
/// wireframe are intentionally absent: the shell already provides the physical OSB labels, so
/// reproducing them would draw fake hardware. Everything else follows the reference —
/// N1 and N2 arcs on the left, EGT dial and THR bargraph on the right, the turbine cutaway
/// across the middle, the engine selector under it and the alert band at the bottom.
/// </para>
/// </summary>
internal sealed class JetEngineLayout : EngineFamilyLayoutBase
{
    // --- Measured geometry (wireframe px → scene px) ------------------------------------------
    private const double TitleCenterX = 384;      // 512
    private const double TitleBaselineY = 56;     // 68
    private const double TitleHalfWidth = 330;

    private const double N1CenterX = 154;         // 205
    private const double N1CenterY = 204;         // 272
    private const double N2CenterY = 548;         // 730
    private const double SpoolRadius = 88;        // 118
    private const double SpoolArcStart = 118;     // measured: bottom-left end
    private const double SpoolArcSweep = 184;     // through the left flank up to the top end

    private const double EgtCenterX = 628;        // 838
    private const double EgtCenterY = 189;        // 252
    private const double EgtRadius = 66;          // 88
    private const double EgtArcStart = 152;
    private const double EgtArcSweep = 236;

    private const double TurbineLeft = 180;       // 250
    private const double TurbineWidth = 475;      // 650
    private const double TurbineCenterY = 356;    // 475
    private const double TurbineHeight = 214;     // 285

    private const double ThrLeft = 634;           // 845
    private const double ThrTop = 420;            // 560
    private const double ThrWidth = 28;           // 37
    private const double ThrHeight = 172;         // 230

    private const double SelectorLeft = 255;      // 340
    private const double SelectorTop = 644;       // 858
    private const double SelectorWidth = 259;     // 345
    private const double SelectorHeight = 36;     // 47

    // The wireframe band starts at x=48 (36 scaled), which sits under the shell's 56 px OSB
    // strip. Inset to the first free column instead of drawing under the labels.
    private const double BandLeft = 62;
    private const double BandTop = 701;           // 935
    private const double BandWidth = 644;
    private const double BandHeight = 30;         // 40

    private readonly TitleRulePart _title;
    private readonly ArcGaugePart _n1Arc;
    private readonly ArcGaugePart _n2Arc;
    private readonly ArcGaugePart _egtArc;
    private readonly VerticalBarPart _thrBar;
    private readonly ReadoutPart _n1Readout;
    private readonly ReadoutPart _n2Readout;
    private readonly ReadoutPart _egtReadout;
    private readonly ReadoutPart _thrReadout;
    private readonly TurbineCutawayPart _turbine;
    private readonly AfterburnerPart _afterburner;
    private readonly EngineSelectorPart _selector;
    private readonly WarningBandPart _band;
    private readonly Microsoft.UI.Xaml.Controls.TextBlock _powerState;
    private readonly Microsoft.UI.Xaml.Controls.TextBlock _apu;

    public JetEngineLayout()
    {
        _title = new TitleRulePart(Scene, TitleCenterX, TitleBaselineY, TitleHalfWidth, "ENGINE · JET", EngineSceneKit.Nav);

        // --- Left column: N1 over N2 ----------------------------------------------------------
        _n1Arc = Register(BuildSpoolArc(N1CenterY));
        _n1Readout = BuildSpoolReadout(N1CenterY, "N1");
        _n2Arc = Register(BuildSpoolArc(N2CenterY));
        _n2Readout = BuildSpoolReadout(N2CenterY, "N2");

        // --- Right column: EGT dial ----------------------------------------------------------
        _egtArc = Register(new ArcGaugePart(
            Scene,
            EgtCenterX,
            EgtCenterY,
            EgtRadius,
            EgtArcStart,
            EgtArcSweep,
            EngineSceneKit.Green,
            trackThickness: 2,
            fillThickness: 5,
            tickIntervals: 24,
            majorEvery: 4,
            minorTickLength: 5,
            majorTickLength: 10,
            ticksOutward: true,
            showNeedle: true,
            needleLength: EgtRadius * 0.52,
            scaleLabels:
            (ArcScaleLabel[])[
                new ArcScaleLabel(0, "400", 22),
                new ArcScaleLabel(0.5, "1200", 24),
                new ArcScaleLabel(1, "1600", 22),
            ],
            scaleFontSize: 11));
        _egtReadout = new ReadoutPart(
            Scene,
            EgtCenterX,
            EgtCenterY - 78,
            "EGT",
            EgtCenterY + 42,
            26,
            EngineSceneKit.Green,
            unit: "°C",
            unitTop: EgtCenterY + 72,
            captionFontSize: 17,
            slotWidth: 180);
        // Second scale annotation on the left flank, as printed on the wireframe.
        EngineSceneKit.RightText(Scene, "800", EgtCenterX - EgtRadius - 12, EgtCenterY - 12, 11, EngineSceneKit.InkMuted, 46);

        // --- Right column: THR bargraph ------------------------------------------------------
        _thrBar = Register(new VerticalBarPart(
            Scene,
            ThrLeft,
            ThrTop,
            ThrWidth,
            ThrHeight,
            EngineSceneKit.Green,
            scaleLabels:
            (ArcScaleLabel[])[
                new ArcScaleLabel(0, "0"),
                new ArcScaleLabel(0.25, "25"),
                new ArcScaleLabel(0.5, "50"),
                new ArcScaleLabel(0.75, "75"),
                new ArcScaleLabel(1, "100"),
            ],
            labelsOnLeft: true,
            showMarker: true));
        _thrReadout = new ReadoutPart(
            Scene,
            ThrLeft + (ThrWidth / 2),
            ThrTop - 26,
            "THR",
            ThrTop + ThrHeight + 12,
            24,
            EngineSceneKit.Green,
            unit: "%",
            unitTop: ThrTop + ThrHeight + 44,
            captionFontSize: 16,
            slotWidth: 140);

        // --- Centre subject: turbine cutaway + afterburner -----------------------------------
        _turbine = Register(new TurbineCutawayPart(Scene, TurbineLeft, TurbineCenterY, TurbineWidth, TurbineHeight));
        _afterburner = Register(new AfterburnerPart(
            Scene,
            TurbineLeft + TurbineWidth + 6,
            TurbineCenterY,
            length: 62,
            height: TurbineHeight * 0.46));

        _powerState = EngineSceneKit.CenteredText(
            Scene,
            TelemetryDisplay.Placeholder,
            TurbineLeft + (TurbineWidth / 2),
            TurbineCenterY + (TurbineHeight / 2) + 16,
            14,
            EngineSceneKit.Nav,
            slotWidth: 260,
            letterSpacing: 0.1);

        // --- Engine selector ------------------------------------------------------------------
        _selector = new EngineSelectorPart(Scene, SelectorLeft, SelectorTop, SelectorWidth, SelectorHeight);

        _apu = EngineSceneKit.CenteredText(
            Scene,
            string.Empty,
            TitleCenterX,
            SelectorTop + SelectorHeight + 8,
            13,
            EngineSceneKit.Nav,
            slotWidth: 260,
            letterSpacing: 0.08);

        // --- Alert band -----------------------------------------------------------------------
        _band = new WarningBandPart(Scene, BandLeft, BandTop, BandWidth, BandHeight);
    }

    public override PropulsionFamily Family => PropulsionFamily.Jet;

    public override void SetSelectHandler(Action<int> handler) => _selector.SetSelectHandler(handler);

    public override void Apply(EngineSystemsPresentation presentation)
    {
        ArgumentNullException.ThrowIfNull(presentation);
        _title.SetText(presentation.TitleText);
        _selector.Apply(presentation.Synthesis, presentation.ShowSynthesisStrip);
        _band.Apply(presentation.Warnings);
        _apu.Text = presentation.Apu.IsPresent ? presentation.Apu.StatusText : string.Empty;

        var active = presentation.Active;
        if (active is null)
        {
            _n1Arc.Apply(null);
            _n2Arc.Apply(null);
            _egtArc.Apply(null);
            _thrBar.Apply(null);
            _n1Readout.Apply(null);
            _n2Readout.Apply(null);
            _egtReadout.Apply(null);
            _thrReadout.Apply(null);
            _turbine.SetTargets(null, null);
            _turbine.ExhaustIntensity = 0;
            _afterburner.SetState(false, false, null);
            _powerState.Text = TelemetryDisplay.Placeholder;
            return;
        }

        var n1 = EngineGaugeLookup.Find(active.PrimaryGauges, "N1");
        var n2 = EngineGaugeLookup.Find(active.PrimaryGauges, "N2");
        var egt = EngineGaugeLookup.Find(active.PrimaryGauges, "EGT");
        var thr = EngineGaugeLookup.Find(active.SecondaryGauges, "THR");

        _n1Arc.Apply(n1);
        _n1Readout.Apply(n1);
        _n2Arc.Apply(n2);
        _n2Readout.Apply(n2);
        _egtArc.Apply(egt);
        _egtReadout.Apply(egt);
        _thrBar.Apply(thr);
        _thrReadout.Apply(thr);

        _turbine.SetTargets(active.N1Percent, active.N2Percent);
        // Exhaust heat follows EGT within its display scale — no 3D effect, no invented limit.
        _turbine.ExhaustIntensity = egt is { IsAvailable: true, Value: { } egtC }
            ? Math.Clamp(
                (egtC - EngineDisplayScales.JetEgtMinC)
                / (EngineDisplayScales.JetEgtMaxC - EngineDisplayScales.JetEgtMinC),
                0,
                1)
            : 0;

        _afterburner.SetState(active.AfterburnerSignalAvailable, active.AfterburnerActive, active.ThrottleNormalized);

        _powerState.Text = active.JetPowerState switch
        {
            JetPowerState.Idle => "IDLE",
            JetPowerState.Military => "MILITARY",
            JetPowerState.Afterburner => "AFTERBURNER",
            _ => TelemetryDisplay.Placeholder,
        };
        _powerState.Foreground = active.JetPowerState == JetPowerState.Afterburner
            ? EngineSceneKit.Flame
            : EngineSceneKit.Nav;
    }

    private ArcGaugePart BuildSpoolArc(double centerY) => new(
        Scene,
        N1CenterX,
        centerY,
        SpoolRadius,
        SpoolArcStart,
        SpoolArcSweep,
        EngineSceneKit.Green,
        trackThickness: 2,
        fillThickness: 5,
        tickIntervals: 20,
        majorEvery: 5,
        minorTickLength: 5,
        majorTickLength: 11,
        ticksOutward: true,
        showNeedle: true,
        needleLength: SpoolRadius * 0.46,
        scaleLabels:
        (ArcScaleLabel[])[
            new ArcScaleLabel(0, "0", 20),
            new ArcScaleLabel(0.5, "50", 22),
            new ArcScaleLabel(1, "100", 20),
        ],
        scaleFontSize: 12);

    private ReadoutPart BuildSpoolReadout(double centerY, string caption) => new(
        Scene,
        N1CenterX + 30,
        centerY - 18,
        caption,
        centerY + 12,
        28,
        EngineSceneKit.Green,
        unit: "%",
        unitTop: centerY + 46,
        captionFontSize: 22,
        slotWidth: 150);
}
