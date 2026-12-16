using MFDConnect.Shared.Models.Mfd;
using MFDConnect.Shared.Presentation;
using Microsoft.UI.Xaml;

namespace MFDConnect.UI.Controls.Avionics.Systems;

/// <summary>
/// PISTON layout, composed from the original wireframe.
/// <para>
/// Coordinates below are the wireframe's own 1024 × 1024 measurements scaled into the 768 × 768
/// useful area (<see cref="EngineSceneKit.MockupScale"/>). Reading the reference top to bottom:
/// MENU and ENG tags framing the centred title, a round RPM dial top-left and a round MAP dial
/// top-right, the engine nose front view in the middle, the MIX bargraph on the left, the
/// OIL P / T pair on the right, the CHT and EGT bar groups across the bottom and a footer strip
/// of system values.
/// </para>
/// <para>Deviations from the reference, each forced by doctrine 016.7 §11 or by the shell:</para>
/// <list type="bullet">
/// <item>The <c>-01-</c>…<c>-10-</c> side button markers are not drawn: the shell provides the
/// real OSB labels, so reproducing them would be fake hardware.</item>
/// <item><b>CHT and EGT are per engine, not per cylinder.</b> SimConnect exposes exactly one CHT
/// and one EGT per engine and there is no per-cylinder variable, so the reference's six cylinder
/// columns cannot be reproduced without inventing five values. The bar-group composition is kept
/// but the columns follow the real propulsive engine count, are labelled <c>E1…En</c>, and carry a
/// <c>PER ENGINE</c> annotation so they can never be read as cylinders. Unused slots are hidden
/// rather than left empty.</item>
/// <item>The footer keeps only cells the ENGINE scope actually feeds — fuel flow and oil
/// temperature. OAT, VOLTS, AMPS and FUEL QTY belong to the environment, electrical and fuel
/// facets and are not part of the engine presentation, so they are omitted instead of printed as
/// permanent placeholders.</item>
/// <item>No amber or red arc segment on the dials, and no limit tick on the oil pressure bar: the
/// projector publishes <see cref="EngineGaugeLimitKind.GenericNonNormalized"/> display ranges,
/// not aircraft limits, so painting a zone from them would invent a limit.</item>
/// <item>The MIX track and the CHT caption sit at wireframe x = 160 / 145, which clears the
/// shell's 56 px OSB strip; the footer and the oil group are inset on the right flank.</item>
/// </list>
/// </summary>
internal sealed class PistonEngineLayout : EngineFamilyLayoutBase
{
    /// <summary>Bar slots built for the CHT / EGT groups — the maximum propulsive engine count.</summary>
    private const int TemperatureSlots = 4;

    // --- Measured geometry (wireframe px → scene px) ------------------------------------------
    private const double TitleCenterX = 384;          // 512
    private const double TitleBaselineY = 44;         // 44 (lowered from 33: the wireframe baseline
                                                      //     lands inside the shell's 28 px top strip)
    private const double TitleHalfWidth = 300;
    private const double TitleFontSize = 22;          // 30

    private const double TagTop = 30;                 // 22
    private const double TagHeight = 24;              // 32
    private const double MenuTagLeft = 66;            // 88
    private const double MenuTagWidth = 62;           // 83
    private const double EngTagLeft = 640;            // 853
    private const double EngTagWidth = 52;            // 69

    private const double RpmCenterX = 178;            // 238
    private const double RpmCenterY = 196;            // 262
    private const double MapCenterX = 590;            // 786
    private const double DialRadius = 88;             // 118
    private const double DialArcStart = 140;          // measured: lower-left end of the scale
    private const double DialArcSweep = 260;          // clockwise over the top to the lower-right end

    private const double NoseCenterX = 384;           // 512
    private const double NoseCenterY = 375;           // 500
    private const double NoseRadius = 131;            // 175

    private const double MixCaptionTop = 318;         // 424
    private const double MixLeft = 120;               // 160
    private const double MixTop = 349;                // 465
    private const double MixWidth = 41;               // 55
    private const double MixHeight = 169;             // 225

    private const double OilCaptionCenterX = 596;     // 795
    private const double OilCaptionTop = 372;         // 496
    private const double OilBarLeft = 512;            // 683
    private const double OilBarWidth = 158;           // 211
    private const double OilBarHeight = 19;           // 25
    private const double OilPressureTop = 414;        // 552
    private const double OilTemperatureTop = 459;     // 612
    private const double OilValueRight = 706;         // 960 (inset: the wireframe value column sits
                                                      //      under the shell's right OSB strip)

    private const double TempCaptionTop = 566;        // 755
    private const double TempBarTop = 592;            // 790
    private const double TempBarHeight = 92;          // 123
    private const double TempSlotWidth = 30;          // 40
    private const double TempBarWidth = 20;           // 27
    private const double ChtCaptionCenterX = 116;     // 155
    private const double ChtBarLeft = 168;            // 224
    private const double EgtCaptionCenterX = 420;     // 560
    private const double EgtBarLeft = 470;            // 627

    private const double FooterTop = 696;             // 928
    private const double FooterLeft = 234;            // reduced strip, centred in the useful width
    private const double FooterWidth = 300;

    private readonly TitleRulePart _title;
    private readonly RoundDialPart _rpmDial;
    private readonly RoundDialPart _mapDial;
    private readonly ReadoutPart _rpmReadout;
    private readonly ReadoutPart _mapReadout;
    private readonly PistonNosePart _nose;
    private readonly VerticalBarPart _mixBar;
    private readonly HorizontalBarPart _oilPressureBar;
    private readonly HorizontalBarPart _oilTemperatureBar;
    private readonly ReadoutPart _oilPressureValue;
    private readonly ReadoutPart _oilTemperatureValue;
    private readonly BarArrayPart _chtBars;
    private readonly BarArrayPart _egtBars;
    private readonly EngineSelectorPart _selector;
    private readonly WarningBandPart _band;
    private readonly FooterStripPart _footer;

    public PistonEngineLayout()
    {
        // --- Screen chrome --------------------------------------------------------------------
        ScreenFramePart.Tag(Scene, MenuTagLeft, TagTop, MenuTagWidth, TagHeight, "MENU", EngineSceneKit.Green, 12);
        ScreenFramePart.Tag(Scene, EngTagLeft, TagTop, EngTagWidth, TagHeight, "ENG", EngineSceneKit.Green, 12);
        _title = new TitleRulePart(
            Scene,
            TitleCenterX,
            TitleBaselineY,
            TitleHalfWidth,
            "ENGINE · PISTON",
            EngineSceneKit.Green,
            TitleFontSize,
            drawRule: false);

        // --- RPM dial (×100 scale, as printed on the reference) --------------------------------
        _rpmDial = Register(new RoundDialPart(
            Scene,
            RpmCenterX,
            RpmCenterY,
            DialRadius,
            DialArcStart,
            DialArcSweep,
            EngineSceneKit.Green,
            tickIntervals: 25,
            majorEvery: 5,
            scaleLabels:
            (ArcScaleLabel[])[
                new ArcScaleLabel(0.0, "0", 20),
                new ArcScaleLabel(0.2, "10", 20),
                new ArcScaleLabel(0.4, "20", 20),
                new ArcScaleLabel(0.6, "30", 20),
                new ArcScaleLabel(0.8, "40", 20),
                new ArcScaleLabel(1.0, "50", 20),
            ]));
        _rpmReadout = new ReadoutPart(
            Scene,
            RpmCenterX,
            RpmCenterY - DialRadius - 34,
            "RPM",
            RpmCenterY + 24,
            26,
            EngineSceneKit.Green,
            unit: "RPM",
            unitTop: RpmCenterY + 56,
            captionFontSize: 20,
            slotWidth: 170);
        EngineSceneKit.CenteredText(Scene, "x100", RpmCenterX, RpmCenterY + 78, 11, EngineSceneKit.InkDim, slotWidth: 90);

        // --- MAP dial -------------------------------------------------------------------------
        _mapDial = Register(new RoundDialPart(
            Scene,
            MapCenterX,
            RpmCenterY,
            DialRadius,
            DialArcStart,
            DialArcSweep,
            EngineSceneKit.Nav,
            tickIntervals: 25,
            majorEvery: 5,
            scaleLabels:
            (ArcScaleLabel[])[
                new ArcScaleLabel(0.0, "10", 20),
                new ArcScaleLabel(0.2, "20", 20),
                new ArcScaleLabel(0.4, "30", 20),
                new ArcScaleLabel(0.6, "40", 20),
                new ArcScaleLabel(0.8, "50", 20),
                new ArcScaleLabel(1.0, "60", 20),
            ]));
        _mapReadout = new ReadoutPart(
            Scene,
            MapCenterX,
            RpmCenterY - DialRadius - 34,
            "MAP",
            RpmCenterY + 24,
            26,
            EngineSceneKit.Nav,
            unit: "inHg",
            unitTop: RpmCenterY + 56,
            captionFontSize: 20,
            slotWidth: 170);

        // --- Centre subject: nose, cowl and two-blade propeller -------------------------------
        _nose = Register(new PistonNosePart(
            Scene,
            NoseCenterX,
            NoseCenterY,
            NoseRadius,
            EngineSceneKit.Green,
            EngineDisplayScales.PistonRpmMax));

        // --- MIX bargraph ---------------------------------------------------------------------
        EngineSceneKit.CenteredText(Scene, "MIX", MixLeft + (MixWidth / 2), MixCaptionTop, 17, EngineSceneKit.Green, slotWidth: 120, letterSpacing: 0.1);
        _mixBar = Register(new VerticalBarPart(
            Scene,
            MixLeft,
            MixTop,
            MixWidth,
            MixHeight,
            EngineSceneKit.Green,
            scaleLabels:
            (ArcScaleLabel[])[
                new ArcScaleLabel(0.0, "IDLE"),
                new ArcScaleLabel(0.25, "25%"),
                new ArcScaleLabel(0.5, "50%"),
                new ArcScaleLabel(0.75, "75%"),
                new ArcScaleLabel(1.0, "FULL"),
            ],
            labelsOnLeft: false));

        // --- OIL pressure / temperature -------------------------------------------------------
        EngineSceneKit.CenteredText(Scene, "OIL P / T", OilCaptionCenterX, OilCaptionTop, 17, EngineSceneKit.Nav, slotWidth: 200, letterSpacing: 0.1);

        EngineSceneKit.Text(Scene, "P", OilBarLeft - 14, OilPressureTop - 20, 12, EngineSceneKit.Nav);
        EngineSceneKit.RightText(Scene, "PSI", OilBarLeft + OilBarWidth, OilPressureTop - 20, 11, EngineSceneKit.InkMuted, 60);
        // limitFraction stays null: the display range is not an aircraft limit.
        _oilPressureBar = Register(new HorizontalBarPart(
            Scene,
            OilBarLeft,
            OilPressureTop,
            OilBarWidth,
            OilBarHeight,
            EngineSceneKit.Nav));
        AddBarScale(OilBarLeft, OilBarWidth, OilPressureTop + OilBarHeight + 3, "0", "50", "100");
        _oilPressureValue = new ReadoutPart(
            Scene,
            OilValueRight - 24,
            0,
            string.Empty,
            OilPressureTop - 6,
            22,
            EngineSceneKit.Nav,
            slotWidth: 76);

        EngineSceneKit.Text(Scene, "T", OilBarLeft - 14, OilTemperatureTop - 20, 12, EngineSceneKit.Nav);
        EngineSceneKit.RightText(Scene, "°F", OilBarLeft + OilBarWidth, OilTemperatureTop - 20, 11, EngineSceneKit.InkMuted, 60);
        _oilTemperatureBar = Register(new HorizontalBarPart(
            Scene,
            OilBarLeft,
            OilTemperatureTop,
            OilBarWidth,
            OilBarHeight,
            EngineSceneKit.Nav));
        AddBarScale(OilBarLeft, OilBarWidth, OilTemperatureTop + OilBarHeight + 3, "100", "200", "300");
        _oilTemperatureValue = new ReadoutPart(
            Scene,
            OilValueRight - 24,
            0,
            string.Empty,
            OilTemperatureTop - 6,
            22,
            EngineSceneKit.Nav,
            slotWidth: 76);

        // --- CHT / EGT bar groups — one column per engine, never per cylinder -----------------
        EngineSceneKit.CenteredText(Scene, "CHT", ChtCaptionCenterX, TempCaptionTop, 16, EngineSceneKit.Green, slotWidth: 120, letterSpacing: 0.1);
        EngineSceneKit.CenteredText(Scene, "°F · PER ENGINE", ChtCaptionCenterX, TempCaptionTop + 20, 10, EngineSceneKit.InkDim, slotWidth: 140);
        _chtBars = Register(BuildTemperatureBars(ChtBarLeft, EngineSceneKit.Green, "250", "375", "500"));

        EngineSceneKit.CenteredText(Scene, "EGT", EgtCaptionCenterX, TempCaptionTop, 16, EngineSceneKit.Caution, slotWidth: 120, letterSpacing: 0.1);
        EngineSceneKit.CenteredText(Scene, "°F · PER ENGINE", EgtCaptionCenterX, TempCaptionTop + 20, 10, EngineSceneKit.InkDim, slotWidth: 140);
        _egtBars = Register(BuildTemperatureBars(EgtBarLeft, EngineSceneKit.Caution, "500", "1250", "2000"));

        _chtBars.SetScale(
            EngineDisplayScales.PistonChtMinF,
            EngineDisplayScales.PistonChtMaxF);
        _egtBars.SetScale(
            EngineDisplayScales.PistonEgtMinF,
            EngineDisplayScales.PistonEgtMaxF);

        // --- Engine selector (twins) + footer + alert band ------------------------------------
        _selector = new EngineSelectorPart(Scene, 255, 528, 259, 30);
        _footer = new FooterStripPart(Scene, FooterLeft, FooterTop, FooterWidth, (string[])["FUEL FLOW", "OIL T"], EngineSceneKit.InkMuted);
        _band = new WarningBandPart(Scene, 62, 640, 644, 28);
    }

    public override PropulsionFamily Family => PropulsionFamily.Piston;

    public override void SetSelectHandler(Action<int> handler) => _selector.SetSelectHandler(handler);

    public override void Apply(EngineSystemsPresentation presentation)
    {
        ArgumentNullException.ThrowIfNull(presentation);
        _title.SetText(presentation.TitleText);
        _selector.Apply(presentation.Synthesis, presentation.ShowSynthesisStrip);
        _band.Apply(presentation.Warnings);
        ApplyTemperatureGroups(presentation);

        var active = presentation.Active;
        if (active is null)
        {
            // Keep the composition and park everything — a missing channel must not blank the page.
            _rpmDial.Apply(null);
            _mapDial.Apply(null);
            _rpmReadout.Apply(null);
            _mapReadout.Apply(null);
            _mixBar.ApplyNormalized(false, 0);
            _oilPressureBar.Apply(null);
            _oilTemperatureBar.Apply(null);
            _oilPressureValue.Apply(null);
            _oilTemperatureValue.Apply(null);
            _nose.SetTargets(null);
            _footer.SetValue(0, TelemetryDisplay.Placeholder, false);
            _footer.SetValue(1, TelemetryDisplay.Placeholder, false);
            return;
        }

        var rpm = EngineGaugeLookup.Find(active.PrimaryGauges, "RPM");
        var map = EngineGaugeLookup.Find(active.PrimaryGauges, "MAP");
        var oilPressure = EngineGaugeLookup.Find(active.PrimaryGauges, "OIL P");
        var oilTemperature = EngineGaugeLookup.Find(active.SecondaryGauges, "OIL T");
        var fuelFlow = EngineGaugeLookup.Find(active.SecondaryGauges, "FF");

        _rpmDial.Apply(rpm);
        _rpmReadout.Apply(rpm);
        _mapDial.Apply(map);
        _mapReadout.Apply(map);
        _oilPressureBar.Apply(oilPressure);
        _oilPressureValue.Apply(oilPressure);
        _oilTemperatureBar.Apply(oilTemperature);
        _oilTemperatureValue.Apply(oilTemperature);
        _mixBar.ApplyNormalized(active.MixtureAvailable, active.MixtureNormalized ?? 0);
        _nose.SetTargets(active.Rpm);

        _footer.SetValue(0, fuelFlow?.ValueText ?? TelemetryDisplay.Placeholder, fuelFlow?.IsAvailable == true);
        _footer.SetValue(1, oilTemperature?.ValueText ?? TelemetryDisplay.Placeholder, oilTemperature?.IsAvailable == true);
    }

    /// <summary>
    /// Feeds the CHT / EGT arrays from the per-engine temperature rows. Columns beyond the real
    /// propulsive engine count are hidden, and a column without a value stays empty instead of
    /// showing a level the simulator never published.
    /// </summary>
    private void ApplyTemperatureGroups(EngineSystemsPresentation presentation)
    {
        var rows = presentation.TemperaturesOrEmpty;
        for (var slot = 0; slot < TemperatureSlots; slot++)
        {
            var used = slot < rows.Count;
            _chtBars.SetColumnVisible(slot, used);
            _egtBars.SetColumnVisible(slot, used);
            if (!used)
            {
                continue;
            }

            var row = rows[slot];
            var label = $"E{row.EngineIndex + 1}";
            _chtBars.SetColumnLabel(slot, label);
            _egtBars.SetColumnLabel(slot, label);
            _chtBars.SetChannel(slot, row.CylinderHeadTemperature.IsAvailable ? row.CylinderHeadTemperature.Value : null);
            _egtBars.SetChannel(slot, row.ExhaustGasTemperature.IsAvailable ? row.ExhaustGasTemperature.Value : null);
        }
    }

    /// <summary>
    /// Builds one temperature group. Scale annotations are the wireframe's printed values, which
    /// match the display range the projector publishes for the same cell.
    /// </summary>
    private BarArrayPart BuildTemperatureBars(
        double left,
        Microsoft.UI.Xaml.Media.Brush accent,
        string low,
        string mid,
        string high) => new(
        Scene,
        left,
        TempBarTop,
        TempSlotWidth,
        TempBarWidth,
        TempBarHeight,
        TemperatureSlots,
        accent,
        columnLabels: (string[])["E1", "E2", "E3", "E4"],
        scaleLabels:
        (ArcScaleLabel[])[
            new ArcScaleLabel(0, low),
            new ArcScaleLabel(0.5, mid),
            new ArcScaleLabel(1, high),
        ]);

    private void AddBarScale(double left, double width, double top, string low, string mid, string high)
    {
        EngineSceneKit.Text(Scene, low, left, top, 10, EngineSceneKit.InkDim);
        EngineSceneKit.CenteredText(Scene, mid, left + (width / 2), top, 10, EngineSceneKit.InkDim, slotWidth: 60);
        EngineSceneKit.RightText(Scene, high, left + width, top, 10, EngineSceneKit.InkDim, 50);
    }
}
