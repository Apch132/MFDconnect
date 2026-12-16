using MFDConnect.Shared.Models.Mfd;
using MFDConnect.Shared.Presentation;
using Microsoft.UI.Xaml;

namespace MFDConnect.UI.Controls.Avionics.Systems;

/// <summary>
/// TURBOPROP layout, composed from the original wireframe.
/// <para>
/// Coordinates below are the wireframe's own 1024 × 1024 measurements scaled into the 768 × 768
/// useful area (<see cref="EngineSceneKit.MockupScale"/>). Reading the reference top to bottom:
/// notch-cornered screen frame, <c>ENG</c> tag left and engine-count tag right, centred title,
/// three-blade propeller front view in the middle with UP / DN pitch markers, TRQ arc plus boxed
/// readout on the left, ITT arc plus boxed readout on the right, Ng and Np numerics under them,
/// the CONDITION LEVER track with its FEATHER / HIGH RPM detents, the six-cell function strip and
/// the hazard-striped caution band at the very bottom.
/// </para>
/// <para>
/// Deviations from the reference, all forced by doctrine 016.7 §11 (never invent information) or
/// by the shell's OSB reserve:
/// </para>
/// <list type="bullet">
/// <item>The L1–R6 side button markers are not drawn: the shell provides the real OSB labels, so
/// reproducing them would be fake hardware.</item>
/// <item>The amber top segment of both arcs and the amber limit triangle above them are omitted.
/// The projector publishes <see cref="EngineGaugeLimitKind.GenericNonNormalized"/> display
/// ranges, not aircraft limits, so colouring a zone from them would invent a limit.</item>
/// <item>Np is annotated in RPM, not %: MSFS publishes propeller speed as RPM and the projector
/// keeps it that way rather than relabelling it as a fraction of an unknown reference. The unit
/// text comes from the gauge, so the caption follows whatever the projector reports.</item>
/// <item>The caution band and the printed alert texts are never reproduced as literals — the band
/// renders projected warnings only, and stays hidden when there are none.</item>
/// <item>The wireframe's screen frame and caution band both start at x = 68 / end at x = 956,
/// which lands under the shell's 56 px OSB strips; both are inset to the first free column.</item>
/// <item>No engine selector box: the turboprop reference carries none (that is the jet layout's
/// affordance) and there is no free band for one. The engine count tag doubles as the selector
/// hit target, and a one-line synthesis under the propeller keeps anomalies on unselected engines
/// visible as doctrine requires.</item>
/// <item>The propeller's dashed motion hints are the kit's full dashed ring rather than the
/// reference's two arc segments — <see cref="PropellerDiscPart"/> owns that geometry.</item>
/// </list>
/// </summary>
internal sealed class TurbopropEngineLayout : EngineFamilyLayoutBase
{
    // --- Measured geometry (wireframe px → scene px) ------------------------------------------

    // Outer notched screen frame. The measured rectangle is 51 / 21 / 717 / 724, whose left, top
    // and right edges fall inside the shell's OSB strips; inset to the first free row / column.
    private const double FrameLeft = 58;              // 68 (inset from 51)
    private const double FrameTop = 30;               // 28 (inset from 21)
    private const double FrameRight = 710;            // 956 (inset from 717)
    private const double FrameBottom = 724;           // 966
    private const double FrameNotch = 20;             // 26

    private const double TagTop = 42;                 // 56
    private const double TagHeight = 26;              // 34
    private const double TagFontSize = 13;            // 17
    private const double EngTagLeft = 80;             // 107
    private const double EngTagWidth = 58;            // 78
    private const double CountTagLeft = 634;          // 845
    private const double CountTagWidth = 52;          // 70

    private const double TitleCenterX = 384;          // 512
    private const double TitleBaselineY = 61;         // 81
    private const double TitleHalfWidth = 300;
    private const double TitleFontSize = 24;          // 32

    private const double PropCenterX = 384;           // 512
    private const double PropCenterY = 291;           // 388
    private const double PropRadius = 154;            // 205

    private const double PitchMarkerSize = 9;         // 12
    private const double PitchUpTipY = 114;           // 152
    private const double PitchUpTextTop = 96;         // 128
    private const double PitchDownTipY = 459;         // 612
    private const double PitchDownTextTop = 465;      // 620
    private const double PitchFontSize = 15;          // 20

    // Both arcs are mirrored about the scene centre line, so they share radius and sweep.
    private const double ArcCenterY = 279;            // 372
    private const double ArcRadius = 104;             // 138
    private const double TrqCenterX = 204;            // 272
    private const double TrqArcStart = 112;           // measured: bottom end, 0 %
    private const double TrqArcSweep = 130;           // clockwise up the left flank to 100 %
    private const double IttCenterX = 564;            // 752
    private const double IttArcStart = 68;            // measured: bottom end, 200 °C
    private const double IttArcSweep = -130;          // anticlockwise up the right flank to 1000 °C
    private const double ArcScaleFontSize = 14;       // 19

    private const double LeftColumnCenterX = 144;     // 192
    private const double RightColumnCenterX = 624;    // 832
    private const double GaugeCaptionTop = 118;       // 158
    private const double GaugeCaptionFontSize = 22;   // 30
    private const double GaugeUnitTop = 148;          // 198
    private const double GaugeUnitFontSize = 13;      // 18

    private const double BoxTop = 389;                // 518
    private const double BoxWidth = 104;              // 139
    private const double BoxHeight = 42;              // 56
    private const double BoxFontSize = 28;            // 42
    private const double TrqBoxLeft = 100;            // 133
    private const double IttBoxLeft = 564;            // 752

    private const double SpeedCaptionTop = 443;       // 592
    private const double SpeedValueTop = 467;         // 622
    private const double SpeedUnitTop = 510;          // 680
    private const double SpeedCaptionFontSize = 20;   // 26
    private const double SpeedValueFontSize = 33;     // 44
    private const double SpeedUnitFontSize = 12;      // 16

    private const double SynthesisTop = 492;          // 656
    private const double SynthesisFontSize = 12;      // 16

    private const double CondCaptionTop = 515;        // 687
    private const double CondCaptionFontSize = 16;    // 22
    private const double LeverLeft = 186;             // 248
    private const double LeverWidth = 396;            // 528 (−20 detent to +20 detent)
    private const double LeverCenterY = 560;          // 746
    private const double LeverDetentFontSize = 12;    // 16
    private const double LeverEndLabelTop = 550;      // 734
    private const double LeverEndLabelFontSize = 13;  // 18
    private const double FeatherLabelRight = 171;     // 228
    private const double HighRpmLabelLeft = 600;      // 800
    private const double CondValueTop = 590;          // 787
    private const double CondValueFontSize = 13;      // 17

    private const double FuncTop = 615;               // 820
    private const double FuncHeight = 39;             // 52
    private const double FuncLeftGroupLeft = 92;      // 122
    private const double FuncRightGroupLeft = 386;    // 514
    private const double FuncGroupWidth = 294;        // 392
    private const double FuncSplitX = 384;            // 512 (dashed separator)
    private const double FuncFontSize = 15;           // 20

    // The wireframe band spans the full frame width; inset on both flanks to clear the OSB strips.
    private const double HazardLeft = 62;             // 68 (inset from 51)
    private const double HazardTop = 671;             // 894
    private const double HazardWidth = 644;           // 888 (inset from 666)
    private const double HazardHeight = 45;           // 60

    private readonly TitleRulePart _title;
    private readonly Microsoft.UI.Xaml.Shapes.Rectangle _countTagFrame;
    private readonly Microsoft.UI.Xaml.Controls.TextBlock _countTagText;
    private readonly PropellerDiscPart _propeller;
    private readonly ArcGaugePart _trqArc;
    private readonly ArcGaugePart _ittArc;
    private readonly BoxedReadoutPart _trqBox;
    private readonly BoxedReadoutPart _ittBox;
    private readonly ReadoutPart _ngReadout;
    private readonly ReadoutPart _npReadout;
    private readonly ReadoutPart _condReadout;
    private readonly LeverTrackPart _conditionLever;
    private readonly Microsoft.UI.Xaml.Controls.TextBlock _featherLabel;
    private readonly Microsoft.UI.Xaml.Controls.TextBlock _synthesis;
    private readonly HazardBandPart _hazard;
    private Action<int>? _onSelect;
    private int _engineCount;
    private int _activeEngineIndex;

    public TurbopropEngineLayout()
    {
        // --- Screen chrome --------------------------------------------------------------------
        ScreenFramePart.DrawNotched(Scene, FrameLeft, FrameTop, FrameRight, FrameBottom, EngineSceneKit.InkDim, FrameNotch);
        ScreenFramePart.Tag(Scene, EngTagLeft, TagTop, EngTagWidth, TagHeight, "ENG", EngineSceneKit.Ink, TagFontSize);

        // The count tag is built from the kit primitives rather than ScreenFramePart.Tag because it
        // has to be hidden on single-engine aircraft instead of printing "1/1".
        _countTagFrame = EngineSceneKit.Box(Scene, CountTagLeft, TagTop, CountTagWidth, TagHeight, EngineSceneKit.Ink, 1.4);
        _countTagText = EngineSceneKit.CenteredText(
            Scene,
            string.Empty,
            CountTagLeft + (CountTagWidth / 2),
            TagTop + ((TagHeight - (TagFontSize * 1.35)) / 2),
            TagFontSize,
            EngineSceneKit.Ink,
            slotWidth: CountTagWidth,
            letterSpacing: 0.08);

        // Tapping the count tag hands engine selection back to the page. The reference has no
        // selector box, so the tag itself is the only honest hit target on this layout.
        var tagHit = EngineSceneKit.Box(
            Scene,
            CountTagLeft,
            TagTop,
            CountTagWidth,
            TagHeight,
            null,
            0,
            new Microsoft.UI.Xaml.Media.SolidColorBrush(Microsoft.UI.Colors.Transparent));
        tagHit.PointerPressed += OnCountTagPressed;

        // The turboprop reference draws no rule under the title — the notched screen frame is the
        // only chrome above it.
        _title = new TitleRulePart(
            Scene,
            TitleCenterX,
            TitleBaselineY,
            TitleHalfWidth,
            "ENGINE · TURBOPROP",
            EngineSceneKit.Ink,
            TitleFontSize,
            drawRule: false);

        // --- Centre subject: three-blade propeller front view ---------------------------------
        _propeller = Register(new PropellerDiscPart(
            Scene,
            PropCenterX,
            PropCenterY,
            PropRadius,
            blades: 3,
            EngineSceneKit.Green,
            EngineDisplayScales.TurbopropNpMaxRpm,
            showBlurRing: true));

        // Pitch reference markers above and below the disc.
        EngineSceneKit.CenteredText(Scene, "UP", PropCenterX, PitchUpTextTop, PitchFontSize, EngineSceneKit.Green, slotWidth: 80, letterSpacing: 0.1);
        EngineSceneKit.Pointer(Scene, PropCenterX, PitchUpTipY, PitchMarkerSize, EngineSceneKit.Green, PointerDirection.Up);
        EngineSceneKit.Pointer(Scene, PropCenterX, PitchDownTipY, PitchMarkerSize, EngineSceneKit.Green, PointerDirection.Down);
        EngineSceneKit.CenteredText(Scene, "DN", PropCenterX, PitchDownTextTop, PitchFontSize, EngineSceneKit.Green, slotWidth: 80, letterSpacing: 0.1);

        // --- Left column: TRQ arc + boxed value + Ng ------------------------------------------
        _trqArc = Register(BuildArcGauge(TrqCenterX, TrqArcStart, TrqArcSweep, EngineSceneKit.Green, mirrored: false,
            "0", "25", "50", "75", "100"));
        BuildGaugeCaption(LeftColumnCenterX, "TRQ", "%", EngineSceneKit.Green);
        _trqBox = new BoxedReadoutPart(Scene, TrqBoxLeft, BoxTop, BoxWidth, BoxHeight, EngineSceneKit.Green, BoxFontSize);
        _ngReadout = BuildSpeedReadout(LeftColumnCenterX, "Ng", EngineSceneKit.Nav);

        // --- Right column: ITT arc + boxed value + Np -----------------------------------------
        _ittArc = Register(BuildArcGauge(IttCenterX, IttArcStart, IttArcSweep, EngineSceneKit.Nav, mirrored: true,
            "200", "400", "600", "800", "1000"));
        BuildGaugeCaption(RightColumnCenterX, "ITT", "°C", EngineSceneKit.Nav);
        _ittBox = new BoxedReadoutPart(Scene, IttBoxLeft, BoxTop, BoxWidth, BoxHeight, EngineSceneKit.Nav, BoxFontSize);
        _npReadout = BuildSpeedReadout(RightColumnCenterX, "Np", EngineSceneKit.Nav);

        // --- Per-engine synthesis (replaces the jet layout's selector box) --------------------
        _synthesis = EngineSceneKit.CenteredText(
            Scene,
            string.Empty,
            TitleCenterX,
            SynthesisTop,
            SynthesisFontSize,
            EngineSceneKit.Nav,
            slotWidth: 520,
            letterSpacing: 0.06);
        _synthesis.FontFamily = EngineSceneKit.ValueFont;

        // --- Condition lever ------------------------------------------------------------------
        EngineSceneKit.CenteredText(Scene, "CONDITION LEVER", TitleCenterX, CondCaptionTop, CondCaptionFontSize, EngineSceneKit.Ink, slotWidth: 320, letterSpacing: 0.12);
        _conditionLever = Register(new LeverTrackPart(
            Scene,
            LeverLeft,
            LeverCenterY,
            LeverWidth,
            EngineSceneKit.Green,
            detents:
            (ArcScaleLabel[])[
                new ArcScaleLabel(0, "-20"),
                new ArcScaleLabel(0.25, "-10"),
                new ArcScaleLabel(0.5, "0"),
                new ArcScaleLabel(0.75, "+10"),
                new ArcScaleLabel(1, "+20"),
            ],
            LeverDetentFontSize));

        // FEATHER / HIGH RPM travel ends. The slot widths are trimmed so no glyph reaches into
        // the shell's 56 px OSB strips on either flank.
        _featherLabel = EngineSceneKit.RightText(Scene, "FEATHER", FeatherLabelRight, LeverEndLabelTop, LeverEndLabelFontSize, EngineSceneKit.Nav, slotWidth: 100);
        EngineSceneKit.Text(Scene, "HIGH RPM", HighRpmLabelLeft, LeverEndLabelTop, LeverEndLabelFontSize, EngineSceneKit.Nav);

        // The reference prints no lever number; the projected COND cell is shown under the centre
        // detent so the lever handle is never the only evidence of the signal.
        _condReadout = new ReadoutPart(
            Scene,
            TitleCenterX,
            0,
            string.Empty,
            CondValueTop,
            CondValueFontSize,
            EngineSceneKit.Green,
            slotWidth: 200);

        // --- Function strip -------------------------------------------------------------------
        // Two groups, because the reference colours the first three cells green and the last three
        // navigation cyan, and FunctionStripPart carries a single accent pair per strip.
        _ = new FunctionStripPart(
            Scene,
            FuncLeftGroupLeft,
            FuncTop,
            FuncGroupWidth,
            FuncHeight,
            (string[])["DATA", "TREND", "LIMITS"],
            activeIndex: -1,
            EngineSceneKit.Green,
            EngineSceneKit.Green,
            boxed: true,
            FuncFontSize);
        _ = new FunctionStripPart(
            Scene,
            FuncRightGroupLeft,
            FuncTop,
            FuncGroupWidth,
            FuncHeight,
            (string[])["T/O", "DEICE", "MORE >"],
            activeIndex: -1,
            EngineSceneKit.Nav,
            EngineSceneKit.Nav,
            boxed: true,
            FuncFontSize);
        EngineSceneKit.Stroke(Scene, FuncSplitX, FuncTop - 2, FuncSplitX, FuncTop + FuncHeight + 2, EngineSceneKit.InkDim, 1.2, 0.8, EngineSceneKit.Dashes(5, 4));

        // --- Hazard caution band --------------------------------------------------------------
        _hazard = new HazardBandPart(Scene, HazardLeft, HazardTop, HazardWidth, HazardHeight, EngineSceneKit.Caution);
    }

    public override PropulsionFamily Family => PropulsionFamily.Turboprop;

    public override void SetSelectHandler(Action<int> handler) => _onSelect = handler;

    public override void Apply(EngineSystemsPresentation presentation)
    {
        ArgumentNullException.ThrowIfNull(presentation);
        _title.SetText(presentation.TitleText);
        _hazard.Apply(presentation.Warnings);
        ApplyCountTag(presentation);
        ApplySynthesis(presentation);

        var active = presentation.Active;
        if (active is null)
        {
            // Keep the composition and park everything — a missing channel must not blank the page.
            _trqArc.Apply(null);
            _ittArc.Apply(null);
            _trqBox.Apply(null);
            _ittBox.Apply(null);
            _ngReadout.Apply(null);
            _npReadout.Apply(null);
            _condReadout.Apply(null);
            _propeller.SetTargets(null, feather: false);
            _conditionLever.Apply(false, 0.5);
            _featherLabel.Foreground = EngineSceneKit.Nav;
            return;
        }

        var trq = EngineGaugeLookup.Find(active.PrimaryGauges, "TRQ");
        var itt = EngineGaugeLookup.Find(active.PrimaryGauges, "ITT");
        var ng = EngineGaugeLookup.Find(active.PrimaryGauges, "Ng");
        var np = EngineGaugeLookup.Find(active.PrimaryGauges, "Np");
        var cond = EngineGaugeLookup.Find(active.SecondaryGauges, "COND");

        _trqArc.Apply(trq);
        _trqBox.Apply(trq);
        _ittArc.Apply(itt);
        _ittBox.Apply(itt);
        _ngReadout.Apply(ng);
        _npReadout.Apply(np);
        _condReadout.Apply(cond);

        // Propeller rotation follows measured propeller speed; engine RPM is the fallback only
        // because a free turbine without a published Np still spins the disc it drives.
        _propeller.SetTargets(active.PropRpm ?? active.Rpm, active.FeatherVisual);

        // Lever position and feather both come from the projector — neither is ever guessed here.
        _conditionLever.Apply(active.ConditionLeverAvailable && active.ConditionLeverNormalized.HasValue, active.ConditionLeverNormalized ?? 0);
        _featherLabel.Foreground = active.FeatherVisual ? EngineSceneKit.Caution : EngineSceneKit.Nav;
    }

    private void ApplyCountTag(EngineSystemsPresentation presentation)
    {
        _engineCount = presentation.PropulsiveEngineCount;
        _activeEngineIndex = presentation.ActiveEngineIndex;

        // "1/1" carries no information, so the tag is hidden below two propulsive engines.
        var show = _engineCount >= 2;
        var visibility = show ? Visibility.Visible : Visibility.Collapsed;
        _countTagFrame.Visibility = visibility;
        _countTagText.Visibility = visibility;
        if (show)
        {
            _countTagText.Text = $"{_activeEngineIndex + 1}/{_engineCount}";
        }
    }

    private void ApplySynthesis(EngineSystemsPresentation presentation)
    {
        var rows = presentation.Synthesis;
        if (!presentation.ShowSynthesisStrip || rows.Count == 0)
        {
            _synthesis.Visibility = Visibility.Collapsed;
            return;
        }

        // Every engine stays listed, selected or not, so an anomaly on an unselected channel can
        // never hide behind the active-engine view.
        var text = string.Empty;
        var anomaly = false;
        for (var i = 0; i < rows.Count; i++)
        {
            var row = rows[i];
            var cell = row.HasAnomaly ? $"{row.Label} {row.PowerText} {row.AnomalyHint}" : $"{row.Label} {row.PowerText}";
            text = i == 0 ? cell : $"{text}   ·   {cell}";
            anomaly |= row.HasAnomaly;
        }

        _synthesis.Text = text;
        _synthesis.Foreground = anomaly ? EngineSceneKit.Caution : EngineSceneKit.InkMuted;
        _synthesis.Visibility = Visibility.Visible;
    }

    private void OnCountTagPressed(object sender, Microsoft.UI.Xaml.Input.PointerRoutedEventArgs e)
    {
        if (_onSelect is null || _engineCount < 2)
        {
            return;
        }

        _onSelect((_activeEngineIndex + 1) % _engineCount);
    }

    /// <summary>
    /// Builds one flank arc. Needle suppressed and no zone band drawn: the reference reads its
    /// value from the boxed numeric, and the display range is not an aircraft limit.
    /// </summary>
    private ArcGaugePart BuildArcGauge(
        double centerX,
        double startDegrees,
        double sweepDegrees,
        Microsoft.UI.Xaml.Media.Brush accent,
        bool mirrored,
        string floorLabel,
        string quarterLabel,
        string halfLabel,
        string threeQuarterLabel,
        string ceilingLabel)
    {
        // Scale annotations sit inside the arc, as measured; the two end labels are nudged out
        // along the axis so they clear the arc tips exactly as on the reference.
        var nudge = mirrored ? -1.0 : 1.0;
        return new ArcGaugePart(
            Scene,
            centerX,
            ArcCenterY,
            ArcRadius,
            startDegrees,
            sweepDegrees,
            accent,
            trackThickness: 2,
            fillThickness: 6,
            tickIntervals: 8,
            majorEvery: 2,
            minorTickLength: 6,
            majorTickLength: 12,
            ticksOutward: false,
            showNeedle: false,
            scaleLabels:
            (ArcScaleLabel[])[
                new ArcScaleLabel(0, floorLabel, -18, 6 * nudge),
                new ArcScaleLabel(0.25, quarterLabel, -28),
                new ArcScaleLabel(0.5, halfLabel, -30),
                new ArcScaleLabel(0.75, threeQuarterLabel, -28),
                new ArcScaleLabel(1, ceilingLabel, -18, 8 * nudge),
            ],
            scaleFontSize: ArcScaleFontSize);
    }

    private void BuildGaugeCaption(double centerX, string caption, string unit, Microsoft.UI.Xaml.Media.Brush accent)
    {
        EngineSceneKit.CenteredText(Scene, caption, centerX, GaugeCaptionTop, GaugeCaptionFontSize, accent, slotWidth: 160, letterSpacing: 0.1);
        EngineSceneKit.CenteredText(Scene, unit, centerX, GaugeUnitTop, GaugeUnitFontSize, EngineSceneKit.InkMuted, slotWidth: 120);
    }

    private ReadoutPart BuildSpeedReadout(double centerX, string caption, Microsoft.UI.Xaml.Media.Brush accent) => new(
        Scene,
        centerX,
        SpeedCaptionTop,
        caption,
        SpeedValueTop,
        SpeedValueFontSize,
        accent,
        unit: TelemetryDisplay.Placeholder,
        unitTop: SpeedUnitTop,
        captionFontSize: SpeedCaptionFontSize,
        unitFontSize: SpeedUnitFontSize,
        slotWidth: 190,
        captionBrush: EngineSceneKit.Ink);
}
