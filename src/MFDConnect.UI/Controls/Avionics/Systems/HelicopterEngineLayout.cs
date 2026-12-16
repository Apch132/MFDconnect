using MFDConnect.Shared.Models.Mfd;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace MFDConnect.UI.Controls.Avionics.Systems;

/// <summary>
/// HELICOPTER layout, composed from
/// the original wireframe.
/// <para>
/// Coordinates below are the wireframe's own 1024 × 1024 measurements scaled into the 768 × 768
/// useful area (<see cref="EngineSceneKit.MockupScale"/>). Reading the reference top to bottom:
/// a rounded screen frame, the centred title with a tag at the top right, the helicopter plan view
/// with its main rotor disc, tail boom, tail rotor and FWD reference, the Nr / TRQ / TOT arc
/// gauges across the middle, a horizontal rule, the hazard-striped caution box and the
/// ENG | FUEL | HYD | ELEC | DCS tab bar at the bottom.
/// </para>
/// <para>Deviations from the reference, each forced by doctrine 016.7 §11 or by the shell:</para>
/// <list type="bullet">
/// <item>The square side button markers are not drawn: the shell provides the real OSB labels, so
/// reproducing them would be fake hardware.</item>
/// <item><b>No PREP mode.</b> The reference's <c>PREP</c> state is a mockup artefact and doctrine
/// forbids delivering a placeholder page for this family. The title comes from the live projection
/// and the top-right tag reports the real active engine and count, hidden below two engines
/// because <c>1/1</c> carries no information.</item>
/// <item>The amber over-limit arc segments and the limit triangles above TRQ and TOT are omitted:
/// the projector publishes <see cref="EngineGaugeLimitKind.GenericNonNormalized"/> display ranges,
/// not aircraft limits, so deriving a limit marker from them would invent one.</item>
/// <item>The caution box never reproduces the printed alert texts — it renders projected warnings
/// only and stays hidden when there are none.</item>
/// <item>The tail rotor carries an explicit annotation stating whether its motion is measured or
/// illustrative, so an illustration is never mistaken for a measurement.</item>
/// <item>The frame and the caution box are inset on both flanks so no glyph lands inside the
/// shell's 56 px OSB strips.</item>
/// </list>
/// </summary>
internal sealed class HelicopterEngineLayout : EngineFamilyLayoutBase
{
    // --- Measured geometry (wireframe px → scene px) ------------------------------------------
    private const double FrameLeft = 58;              // 40 (inset past the left OSB strip)
    private const double FrameTop = 32;               // 20 (inset past the top OSB strip)
    private const double FrameWidth = 652;            // 944 (inset on both flanks)
    private const double FrameHeight = 694;           // 984
    private const double FrameRadius = 12;            // 16

    private const double TitleCenterX = 384;          // 512
    private const double TitleBaselineY = 52;         // 69
    private const double TitleHalfWidth = 290;
    private const double TitleFontSize = 22;          // 30

    private const double TagLeft = 634;               // 845
    private const double TagTop = 38;                 // 51
    private const double TagWidth = 58;               // 77
    private const double TagHeight = 26;              // 35

    private const double RotorCenterX = 338;          // 450
    private const double RotorCenterY = 225;          // 300
    private const double RotorRadius = 143;           // 190
    private const double TailNoteTop = 300;           // 400

    // The three gauges are half circles opening upward, so the arc centre sits on their base line.
    private const double GaugeBaseY = 551;            // 735
    private const double GaugeRadius = 79;            // 105
    private const double GaugeArcStart = 180;         // measured: left end of the half circle
    private const double GaugeArcSweep = 180;         // clockwise over the top to the right end
    private const double NrCenterX = 175;             // 233
    private const double TrqCenterX = 384;            // 512
    private const double TotCenterX = 592;            // 790
    private const double GaugeCaptionTop = 411;       // 548
    private const double GaugeCaptionFontSize = 19;   // 25
    private const double GaugeValueTop = 512;         // 683
    private const double GaugeValueFontSize = 34;     // 45
    private const double GaugeUnitTop = 552;          // 736

    private const double RuleY = 588;                 // 784
    private const double SelectorTop = 596;
    private const double SelectorLeft = 255;
    private const double SelectorWidth = 259;
    private const double SelectorHeight = 28;

    private const double HazardLeft = 131;            // 175
    private const double HazardTop = 630;             // 810
    private const double HazardWidth = 506;           // 675
    private const double HazardHeight = 58;           // 77

    private const double TabTop = 700;                // 935
    private const double TabHeight = 28;              // 37
    private const double TabLeft = 138;               // 184
    private const double TabWidth = 492;              // 656
    private const double TabFontSize = 14;            // 19

    private readonly TitleRulePart _title;
    private readonly Microsoft.UI.Xaml.Shapes.Rectangle _tagFrame;
    private readonly TextBlock _tagText;
    private readonly RotorDiscPart _rotor;
    private readonly ArcGaugePart _nrArc;
    private readonly ArcGaugePart _trqArc;
    private readonly ArcGaugePart _totArc;
    private readonly ReadoutPart _nrReadout;
    private readonly ReadoutPart _trqReadout;
    private readonly ReadoutPart _totReadout;
    private readonly EngineSelectorPart _selector;
    private readonly HazardBandPart _hazard;

    public HelicopterEngineLayout()
    {
        // --- Screen chrome --------------------------------------------------------------------
        ScreenFramePart.DrawRounded(Scene, FrameLeft, FrameTop, FrameWidth, FrameHeight, EngineSceneKit.GreenDim, FrameRadius);
        _title = new TitleRulePart(
            Scene,
            TitleCenterX,
            TitleBaselineY,
            TitleHalfWidth,
            "ENGINE · HELICOPTER",
            EngineSceneKit.Green,
            TitleFontSize,
            drawRule: false);

        // The reference prints PREP here. Doctrine forbids a placeholder state, so the tag reports
        // the live active engine instead and disappears on single-engine rotorcraft.
        _tagFrame = EngineSceneKit.Box(Scene, TagLeft, TagTop, TagWidth, TagHeight, EngineSceneKit.Green, 1.4);
        _tagText = EngineSceneKit.CenteredText(
            Scene,
            string.Empty,
            TagLeft + (TagWidth / 2),
            TagTop + ((TagHeight - 18) / 2),
            13,
            EngineSceneKit.Green,
            slotWidth: TagWidth,
            letterSpacing: 0.08);

        // --- Centre subject: plan view with main and tail rotors ------------------------------
        var tailNote = EngineSceneKit.CenteredText(
            Scene,
            string.Empty,
            RotorCenterX + (RotorRadius * 1.36),
            TailNoteTop,
            10,
            EngineSceneKit.InkDim,
            slotWidth: 200);
        _rotor = Register(new RotorDiscPart(
            Scene,
            RotorCenterX,
            RotorCenterY,
            RotorRadius,
            EngineSceneKit.Green,
            tailNote));

        // --- Nr / TRQ / TOT half-circle gauges ------------------------------------------------
        // Nr keeps the reference's needle; TRQ and TOT read from their filled sweep, as printed.
        _nrArc = Register(BuildGauge(NrCenterX, EngineSceneKit.Green, showNeedle: true, "0", "50", "100"));
        _nrReadout = BuildReadout(NrCenterX, "Nr", "%", EngineSceneKit.Green);

        _trqArc = Register(BuildGauge(TrqCenterX, EngineSceneKit.Green, showNeedle: false, "0", "50", "100"));
        _trqReadout = BuildReadout(TrqCenterX, "TRQ", "%", EngineSceneKit.Green);

        _totArc = Register(BuildGauge(TotCenterX, EngineSceneKit.Green, showNeedle: false, "300", "600", "900"));
        _totReadout = BuildReadout(TotCenterX, "TOT", "°C", EngineSceneKit.Green);

        // --- Rule, selector, caution box, tab bar ---------------------------------------------
        EngineSceneKit.Stroke(Scene, FrameLeft + 22, RuleY, FrameLeft + FrameWidth - 22, RuleY, EngineSceneKit.GreenDim, 1.6, 0.9);
        _selector = new EngineSelectorPart(Scene, SelectorLeft, SelectorTop, SelectorWidth, SelectorHeight);
        _hazard = new HazardBandPart(Scene, HazardLeft, HazardTop, HazardWidth, HazardHeight, EngineSceneKit.Caution);

        _ = new FunctionStripPart(
            Scene,
            TabLeft,
            TabTop,
            TabWidth,
            TabHeight,
            (string[])["ENG", "FUEL", "HYD", "ELEC", "DCS"],
            activeIndex: 0,
            EngineSceneKit.Green,
            EngineSceneKit.GreenDim,
            boxed: false,
            TabFontSize);

        // Active-tab box and marker, as printed on the reference.
        var cellWidth = TabWidth / 5;
        EngineSceneKit.Box(Scene, TabLeft + 6, TabTop, cellWidth - 12, TabHeight, EngineSceneKit.Green, 1.4);
        EngineSceneKit.Pointer(Scene, TabLeft + (cellWidth / 2), TabTop + TabHeight + 8, 6, EngineSceneKit.Green, PointerDirection.Up);
    }

    public override PropulsionFamily Family => PropulsionFamily.Helicopter;

    public override void SetSelectHandler(Action<int> handler) => _selector.SetSelectHandler(handler);

    public override void Apply(EngineSystemsPresentation presentation)
    {
        ArgumentNullException.ThrowIfNull(presentation);
        _title.SetText(presentation.TitleText);
        _selector.Apply(presentation.Synthesis, presentation.ShowSynthesisStrip);
        _hazard.Apply(presentation.Warnings);

        // "1/1" carries no information, so the tag is hidden below two propulsive engines.
        var showTag = presentation.PropulsiveEngineCount >= 2;
        var tagVisibility = showTag ? Visibility.Visible : Visibility.Collapsed;
        _tagFrame.Visibility = tagVisibility;
        _tagText.Visibility = tagVisibility;
        if (showTag)
        {
            _tagText.Text = $"{presentation.ActiveEngineIndex + 1}/{presentation.PropulsiveEngineCount}";
        }

        var active = presentation.Active;
        if (active is null)
        {
            // Keep the composition and park everything — a missing channel must not blank the page.
            _nrArc.Apply(null);
            _trqArc.Apply(null);
            _totArc.Apply(null);
            _nrReadout.Apply(null);
            _trqReadout.Apply(null);
            _totReadout.Apply(null);
            _rotor.SetTargets(null, null, tailMeasured: false);
            return;
        }

        var nr = EngineGaugeLookup.Find(active.PrimaryGauges, "Nr");
        var trq = EngineGaugeLookup.Find(active.PrimaryGauges, "TRQ");
        var tot = EngineGaugeLookup.Find(active.PrimaryGauges, "TOT");

        _nrArc.Apply(nr);
        _nrReadout.Apply(nr);
        _trqArc.Apply(trq);
        _trqReadout.Apply(trq);
        _totArc.Apply(tot);
        _totReadout.Apply(tot);

        // Main rotor follows Nr; the tail rotor declares whether its motion is measured.
        _rotor.SetTargets(active.RotorRpmPct, active.TailRotorPitchPct, active.TailRotorPitchIsMeasured);
    }

    private ArcGaugePart BuildGauge(
        double centerX,
        Microsoft.UI.Xaml.Media.Brush accent,
        bool showNeedle,
        string low,
        string mid,
        string high) => new(
        Scene,
        centerX,
        GaugeBaseY,
        GaugeRadius,
        GaugeArcStart,
        GaugeArcSweep,
        accent,
        trackThickness: 2,
        fillThickness: 6,
        tickIntervals: 20,
        majorEvery: 5,
        minorTickLength: 6,
        majorTickLength: 12,
        ticksOutward: false,
        showNeedle: showNeedle,
        needleLength: GaugeRadius * 0.46,
        scaleLabels:
        (ArcScaleLabel[])[
            new ArcScaleLabel(0, low, 16),
            new ArcScaleLabel(0.5, mid, 18),
            new ArcScaleLabel(1, high, 16),
        ],
        scaleFontSize: 12);

    private ReadoutPart BuildReadout(
        double centerX,
        string caption,
        string unit,
        Microsoft.UI.Xaml.Media.Brush accent) => new(
        Scene,
        centerX,
        GaugeCaptionTop,
        caption,
        GaugeValueTop,
        GaugeValueFontSize,
        accent,
        unit: unit,
        unitTop: GaugeUnitTop,
        captionFontSize: GaugeCaptionFontSize,
        slotWidth: 180,
        captionBrush: EngineSceneKit.Green);
}
