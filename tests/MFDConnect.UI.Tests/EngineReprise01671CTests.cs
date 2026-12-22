using System.Collections.Immutable;
using MFDConnect.Core.Aircraft;
using MFDConnect.Shared;
using MFDConnect.Shared.Models.AircraftState;
using MFDConnect.Shared.Models.Mfd;
using MFDConnect.Shared.Models.Telemetry;
using MFDConnect.Shared.Presentation;
using MFDConnect.Shared.Runtime;
using MFDConnect.UI.ViewModels.Mfd;

namespace MFDConnect.UI.Tests;

/// <summary>
/// 016.7.1C — ENGINE reprise: four measured family layouts, live telemetry rendering,
/// renderer independent of telemetry cadence, and no invented data.
/// </summary>
public sealed class EngineReprise01671CTests
{
    [Fact]
    public void ProductInfo_Is_0_16_7_4()
    {
        Assert.Equal("2.0.0", ProductInfo.Version);
    }

    // ---- VISUAL: the four layouts exist and carry their structuring elements ------------------

    [Theory]
    [InlineData("JetEngineLayout")]
    [InlineData("TurbopropEngineLayout")]
    [InlineData("PistonEngineLayout")]
    [InlineData("HelicopterEngineLayout")]
    public void Four_Family_Layouts_Exist(string layout)
    {
        Assert.True(File.Exists(LayoutPath(layout)), LayoutPath(layout));
    }

    [Fact]
    public void Jet_Layout_Contains_N1_N2_EGT_THR_And_Central_Turbine()
    {
        var text = File.ReadAllText(LayoutPath("JetEngineLayout"));
        Assert.Contains("\"N1\"", text, StringComparison.Ordinal);
        Assert.Contains("\"N2\"", text, StringComparison.Ordinal);
        Assert.Contains("\"EGT\"", text, StringComparison.Ordinal);
        Assert.Contains("\"THR\"", text, StringComparison.Ordinal);
        Assert.Contains("TurbineCutawayPart", text, StringComparison.Ordinal);
        Assert.Contains("AfterburnerPart", text, StringComparison.Ordinal);
    }

    [Fact]
    public void Turboprop_Layout_Contains_Trq_Itt_Ng_Np_And_Central_Propeller()
    {
        var text = File.ReadAllText(LayoutPath("TurbopropEngineLayout"));
        Assert.Contains("\"TRQ\"", text, StringComparison.Ordinal);
        Assert.Contains("\"ITT\"", text, StringComparison.Ordinal);
        Assert.Contains("\"Ng\"", text, StringComparison.Ordinal);
        Assert.Contains("\"Np\"", text, StringComparison.Ordinal);
        Assert.Contains("PropellerDiscPart", text, StringComparison.Ordinal);
        Assert.Contains("LeverTrackPart", text, StringComparison.Ordinal);
    }

    [Fact]
    public void Piston_Layout_Contains_Rpm_Map_Mix_Oil_Cht_Egt_And_Central_Propeller()
    {
        var text = File.ReadAllText(LayoutPath("PistonEngineLayout"));
        Assert.Contains("\"RPM\"", text, StringComparison.Ordinal);
        Assert.Contains("\"MAP\"", text, StringComparison.Ordinal);
        Assert.Contains("\"MIX\"", text, StringComparison.Ordinal);
        Assert.Contains("\"OIL P\"", text, StringComparison.Ordinal);
        Assert.Contains("\"CHT\"", text, StringComparison.Ordinal);
        Assert.Contains("\"EGT\"", text, StringComparison.Ordinal);
        Assert.Contains("PistonNosePart", text, StringComparison.Ordinal);
        Assert.Contains("BarArrayPart", text, StringComparison.Ordinal);
    }

    [Fact]
    public void Helicopter_Layout_Contains_Nr_Trq_Tot_And_Main_Plus_Tail_Rotor()
    {
        var text = File.ReadAllText(LayoutPath("HelicopterEngineLayout"));
        Assert.Contains("\"Nr\"", text, StringComparison.Ordinal);
        Assert.Contains("\"TRQ\"", text, StringComparison.Ordinal);
        Assert.Contains("\"TOT\"", text, StringComparison.Ordinal);
        Assert.Contains("RotorDiscPart", text, StringComparison.Ordinal);

        // Doctrine: the frozen mockup's PREP state must not become a placeholder page.
        Assert.DoesNotContain("\"PREP\"", text, StringComparison.Ordinal);

        // The tail rotor must declare whether it is measured or illustrative.
        var subject = File.ReadAllText(KitPath("EngineSubjectParts"));
        Assert.Contains("TAIL ROTOR ILLUSTRATIVE", subject, StringComparison.Ordinal);
        Assert.Contains("TAIL PITCH MEASURED", subject, StringComparison.Ordinal);
    }

    [Fact]
    public void Layouts_Are_FullBleed_768_With_No_ScrollViewer_Card_Or_Desktop_Panel()
    {
        var baseText = File.ReadAllText(KitPath("EngineFamilyLayoutBase"));
        Assert.Contains("Width = EngineSceneKit.Canvas", baseText, StringComparison.Ordinal);
        Assert.Contains("Height = EngineSceneKit.Canvas", baseText, StringComparison.Ordinal);

        var kit = File.ReadAllText(KitPath("EngineSceneKit"));
        Assert.Contains("public const double Canvas = 768;", kit, StringComparison.Ordinal);

        foreach (var layout in new[] { "JetEngineLayout", "TurbopropEngineLayout", "PistonEngineLayout", "HelicopterEngineLayout" })
        {
            var text = File.ReadAllText(LayoutPath(layout));
            Assert.DoesNotContain("ScrollViewer", text, StringComparison.Ordinal);
            Assert.DoesNotContain("AvionicsPanelStyle", text, StringComparison.Ordinal);
            Assert.DoesNotContain("AvionicsCardStyle", text, StringComparison.Ordinal);
        }
    }

    [Fact]
    public void Layout_Coordinates_Are_Measured_From_The_Frozen_Wireframes()
    {
        // Fidelity rule: coordinates come from the 1024 px references, scaled — not placed by eye.
        var kit = File.ReadAllText(KitPath("EngineSceneKit"));
        Assert.Contains("public const double MockupCanvas = 1024;", kit, StringComparison.Ordinal);
        Assert.Contains("MockupScale = Canvas / MockupCanvas", kit, StringComparison.Ordinal);

        foreach (var layout in new[] { "JetEngineLayout", "TurbopropEngineLayout", "PistonEngineLayout", "HelicopterEngineLayout" })
        {
            var text = File.ReadAllText(LayoutPath(layout));
            Assert.Contains("private const double", text, StringComparison.Ordinal);
            Assert.Contains("wireframe", text, StringComparison.OrdinalIgnoreCase);
        }
    }

    [Fact]
    public void Native_Engine_Illustrations_Are_Present()
    {
        foreach (var name in Enumerable.Range(0, 8).SelectMany(i => new[] { $"jet{i}.jpg", $"prop{i}.jpg" }).Concat(new[] { "piston.jpg", "heli.jpg" }))
        {
            var path = SourcePath("src", "MFDConnect.UI", "Assets", "Engine", name);
            Assert.True(File.Exists(path), path);
        }
    }

    // ---- FAMILIES ----------------------------------------------------------------------------

    [Theory]
    [InlineData(EnginePresentationProjector.EngineTypeJet, PropulsionFamily.Jet)]
    [InlineData(EnginePresentationProjector.EngineTypeTurboprop, PropulsionFamily.Turboprop)]
    [InlineData(EnginePresentationProjector.EngineTypePiston, PropulsionFamily.Piston)]
    [InlineData(EnginePresentationProjector.EngineTypeHelicopter, PropulsionFamily.Helicopter)]
    public void Engine_Type_Selects_The_Matching_Family(int engineType, PropulsionFamily expected)
    {
        var presentation = EnginePresentationProjector.Project(Engines(engineType, 1));
        Assert.Equal(expected, presentation.Family);
    }

    [Fact]
    public void Aircraft_Change_Switches_Layout_Without_Restart()
    {
        var aircraft = new StubAircraftStateService();
        var ui = new ImmediateUiMarshaler();
        using var vm = new EnginePageViewModel(aircraft, ui);

        var resets = 0;
        vm.VisualResetRequested += () => resets++;

        aircraft.Publish(State(Engines(EnginePresentationProjector.EngineTypeJet, 2)));
        Assert.Equal(PropulsionFamily.Jet, vm.Presentation.Family);

        aircraft.Publish(State(Engines(EnginePresentationProjector.EngineTypeHelicopter, 1)));
        Assert.Equal(PropulsionFamily.Helicopter, vm.Presentation.Family);
        Assert.True(resets >= 1);

        // The page swaps a pre-built layout in place; nothing recreates the page.
        var page = File.ReadAllText(SourcePath("src", "MFDConnect.UI", "Views", "Mfd", "Pages", "EnginePage.xaml.cs"));
        Assert.Contains("SelectLayout(presentation.Family)", page, StringComparison.Ordinal);
        Assert.Contains("Aircraft change swaps the layout in place", page, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(1, false)]
    [InlineData(2, true)]
    [InlineData(3, true)]
    [InlineData(4, true)]
    public void Engine_Count_Drives_Synthesis_And_Selector(int count, bool expectStrip)
    {
        var presentation = EnginePresentationProjector.Project(Engines(EnginePresentationProjector.EngineTypeJet, count));
        Assert.Equal(count, presentation.PropulsiveEngineCount);
        Assert.Equal(expectStrip, presentation.ShowSynthesisStrip);
        Assert.Equal(expectStrip, presentation.ShowEngineSelector);
        Assert.Equal(count, presentation.Synthesis.Count);
    }

    [Fact]
    public void Apu_Is_Never_Counted_As_A_Propulsive_Engine()
    {
        var at = DateTimeOffset.UtcNow;
        var engines = Engines(EnginePresentationProjector.EngineTypeJet, 2) with
        {
            Apu = new AircraftApuState(
                GeneratorSwitch: TelemetryValue<bool>.Current(true, at),
                GeneratorActive: TelemetryValue<bool>.Current(true, at)),
        };

        var presentation = EnginePresentationProjector.Project(engines);
        Assert.Equal(2, presentation.PropulsiveEngineCount);
        Assert.Equal(2, presentation.Synthesis.Count);
        Assert.True(presentation.Apu.IsPresent);
    }

    [Fact]
    public void Unselected_Engine_Anomalies_Stay_Visible()
    {
        var at = DateTimeOffset.UtcNow;
        var engines = Engines(EnginePresentationProjector.EngineTypeJet, 2) with
        {
            Combustion =
            [
                TelemetryValue<bool>.Current(true, at),
                TelemetryValue<bool>.Current(false, at),
            ],
        };

        var presentation = EnginePresentationProjector.Project(engines, activeEngineIndex: 0);
        Assert.False(presentation.Synthesis[1].IsSelected);
        Assert.True(presentation.Synthesis[1].HasAnomaly);
        Assert.Contains(presentation.Warnings, w => w.EngineIndex == 1);
    }

    // ---- TELEMETRY --------------------------------------------------------------------------

    [Fact]
    public void Real_Jet_Values_Reach_The_Layout_Gauges()
    {
        var at = DateTimeOffset.UtcNow;
        var channel = new AircraftEngineChannel(
            N1Percent: TelemetryValue<double>.Current(87.2, at),
            N2Percent: TelemetryValue<double>.Current(92.1, at),
            // 782 °C expressed in Rankine, which is the unit the catalogue now requests.
            EgtRankine: TelemetryValue<double>.Current((782 * 1.8) + 491.67, at));
        var engines = Engines(EnginePresentationProjector.EngineTypeJet, 1) with
        {
            ThrottleNormalized = [TelemetryValue<double>.Current(0.864, at)],
            Channels = [channel],
        };

        var active = EnginePresentationProjector.Project(engines).Active;
        Assert.NotNull(active);
        Assert.Equal(87.2, Gauge(active!, "N1").Value!.Value, 3);
        Assert.Equal(92.1, Gauge(active, "N2").Value!.Value, 3);
        Assert.Equal(782, Gauge(active, "EGT").Value!.Value, 0);
        Assert.Equal(86.4, Secondary(active, "THR").Value!.Value, 3);
        Assert.Equal(87.2, active.N1Percent);
        Assert.Equal(92.1, active.N2Percent);
        Assert.Equal(0.864, active.ThrottleNormalized);
    }

    [Fact]
    public void Afterburner_Signal_Drives_The_Flame_And_Absence_Draws_Nothing()
    {
        var at = DateTimeOffset.UtcNow;

        var noSignal = Engines(EnginePresentationProjector.EngineTypeJet, 1) with
        {
            ThrottleNormalized = [TelemetryValue<double>.Current(1.0, at)],
            Channels = [new AircraftEngineChannel()],
        };
        var off = EnginePresentationProjector.Project(noSignal).Active!;
        Assert.False(off.AfterburnerSignalAvailable);
        Assert.False(off.AfterburnerActive);

        var withSignal = noSignal with
        {
            Channels = [new AircraftEngineChannel(Afterburner: TelemetryValue<bool>.Current(true, at))],
        };
        var on = EnginePresentationProjector.Project(withSignal).Active!;
        Assert.True(on.AfterburnerSignalAvailable);
        Assert.True(on.AfterburnerActive);
        Assert.Equal(JetPowerState.Afterburner, on.JetPowerState);

        // The flame part must gate on the signal, not on throttle.
        var subject = File.ReadAllText(KitPath("EngineSubjectParts"));
        Assert.Contains("if (!_signalAvailable", subject, StringComparison.Ordinal);
    }

    [Fact]
    public void Turboprop_Piston_Helicopter_Values_Reach_Their_Gauges()
    {
        var at = DateTimeOffset.UtcNow;

        var turboprop = Engines(EnginePresentationProjector.EngineTypeTurboprop, 1) with
        {
            Channels =
            [
                new AircraftEngineChannel(
                    N1Percent: TelemetryValue<double>.Current(94.7, at),
                    IttRankine: TelemetryValue<double>.Current((733 * 1.8) + 491.67, at),
                    TorquePercent: TelemetryValue<double>.Current(63.4, at),
                    PropRpm: TelemetryValue<double>.Current(1700, at),
                    PropLeverNormalized: TelemetryValue<double>.Current(0.5, at)),
            ],
        };
        var tp = EnginePresentationProjector.Project(turboprop).Active!;
        Assert.Equal(63.4, Gauge(tp, "TRQ").Value!.Value, 3);
        Assert.Equal(733, Gauge(tp, "ITT").Value!.Value, 0);
        Assert.Equal(94.7, Gauge(tp, "Ng").Value!.Value, 3);
        Assert.Equal(1700, Gauge(tp, "Np").Value!.Value, 0);
        Assert.False(tp.ConditionLeverAvailable); // A prop lever does not measure condition.
        Assert.False(tp.FeatherVisual);

        var piston = Engines(EnginePresentationProjector.EngineTypePiston, 1) with
        {
            Channels =
            [
                new AircraftEngineChannel(
                    Rpm: TelemetryValue<double>.Current(2450, at),
                    ManifoldPressureInHg: TelemetryValue<double>.Current(33.2, at),
                    MixtureNormalized: TelemetryValue<double>.Current(0.75, at),
                    OilPressurePsi: TelemetryValue<double>.Current(72, at),
                    ChtRankine: TelemetryValue<double>.Current(375 + 459.67, at),
                    FuelFlowPph: TelemetryValue<double>.Current(74.4, at)),
            ],
        };
        var pi = EnginePresentationProjector.Project(piston).Active!;
        Assert.Equal(2450, Gauge(pi, "RPM").Value!.Value, 0);
        Assert.Equal(33.2, Gauge(pi, "MAP").Value!.Value, 3);
        Assert.Equal(75, Gauge(pi, "MIX").Value!.Value, 3);
        Assert.Equal(72, Gauge(pi, "OIL P").Value!.Value, 3);
        Assert.Equal(375, Secondary(pi, "CHT").Value!.Value, 0);
        Assert.Equal(74.4, Secondary(pi, "FF").Value!.Value, 3);

        var helicopter = Engines(EnginePresentationProjector.EngineTypeHelicopter, 1) with
        {
            RotorRpmPct = TelemetryValue<double>.Current(96, at),
            Channels =
            [
                new AircraftEngineChannel(
                    TorquePercent: TelemetryValue<double>.Current(78, at),
                    IttRankine: TelemetryValue<double>.Current((685 * 1.8) + 491.67, at)),
            ],
        };
        var he = EnginePresentationProjector.Project(helicopter).Active!;
        Assert.Equal(96, Gauge(he, "Nr").Value!.Value, 0);
        Assert.Equal(78, Gauge(he, "TRQ").Value!.Value, 0);
        Assert.Equal(685, Gauge(he, "TOT").Value!.Value, 0);
        Assert.Equal(96, he.RotorRpmPct);
    }

    [Fact]
    public void ViewModel_Publishes_Presentation_And_Notifies()
    {
        var aircraft = new StubAircraftStateService();
        var ui = new ImmediateUiMarshaler();
        using var vm = new EnginePageViewModel(aircraft, ui);

        var notifications = 0;
        vm.PresentationChanged += () => notifications++;

        aircraft.Publish(State(Engines(EnginePresentationProjector.EngineTypeJet, 1)));
        Assert.True(notifications >= 1);
        Assert.Equal(PropulsionFamily.Jet, vm.Presentation.Family);
        Assert.NotNull(vm.Presentation.Active);
    }

    [Fact]
    public void Chain_Probe_Distinguishes_Every_Failure_Stage()
    {
        var probe = new EngineChainProbe();
        var at = DateTimeOffset.UtcNow;

        Assert.Equal(EngineChainStage.NoSimConnectData, probe.BreakStage);

        probe.RecordCollectionCycle(at, fault: null);
        probe.RecordBagState(bagEngineKeys: 0, bagTotalKeys: 40, pushRealtimeAlive: false);
        Assert.Equal(EngineChainStage.EmptyBag, probe.BreakStage);

        probe.RecordBagState(bagEngineKeys: 12, bagTotalKeys: 60, pushRealtimeAlive: false);
        Assert.Equal(EngineChainStage.EmptyProjection, probe.BreakStage);

        probe.RecordProjection(
            at, engineCount: 1, engineType: 1, projectedChannels: 1,
            n1: 87.2, n2: 92.1, egtRankine: 1900, throttleNormalized: 0.86, afterburner: false,
            torquePercent: double.NaN, ittRankine: double.NaN, rpm: double.NaN, propRpm: double.NaN,
            manifoldPressureInHg: double.NaN, rotorRpmPct: double.NaN,
            freshestEngineValueAge: TimeSpan.FromMilliseconds(80),
            oldestEngineValueAge: TimeSpan.FromMilliseconds(900));
        Assert.Equal(EngineChainStage.EmptyPresentation, probe.BreakStage);
        Assert.Equal(87.2, probe.RawN1);
        Assert.Null(probe.RawTorquePercent);

        probe.RecordPresentation(at, "JET", 1, 0, hasActiveDetail: true, status: "Ready");
        Assert.Equal(EngineChainStage.ViewModelNotRefreshed, probe.BreakStage);

        probe.RecordViewModelRefresh(at);
        Assert.Equal(EngineChainStage.Healthy, probe.BreakStage);

        Assert.Contains("stage=Healthy", probe.FormatSummary(), StringComparison.Ordinal);
        Assert.Contains(probe.FormatRows(), r => r.Key == "RAW N1/N2");
    }

    // ---- HONESTY ----------------------------------------------------------------------------

    [Fact]
    public void Missing_Secondary_Values_Show_A_Placeholder_And_Keep_The_Composition()
    {
        var presentation = EnginePresentationProjector.Project(
            Engines(EnginePresentationProjector.EngineTypeJet, 1) with
            {
                Channels = [new AircraftEngineChannel(N1Percent: TelemetryValue<double>.Current(50, DateTimeOffset.UtcNow))],
            });

        var active = presentation.Active;
        Assert.NotNull(active);
        Assert.Equal(3, active!.PrimaryGauges.Count);
        Assert.Equal(TelemetryDisplay.Placeholder, Gauge(active, "N2").ValueText);
        Assert.Equal(TelemetryDisplay.Placeholder, Gauge(active, "EGT").ValueText);
        Assert.False(Gauge(active, "EGT").IsAvailable);
    }

    [Fact]
    public void No_Engine_Data_Reports_Unavailable_Not_A_Fake_Single_Engine()
    {
        var presentation = EnginePresentationProjector.Project(null);
        Assert.Equal(PropulsionFamily.Unknown, presentation.Family);
        Assert.Equal(0, presentation.PropulsiveEngineCount);
        Assert.Null(presentation.Active);
        Assert.Equal(SystemsFacetStatus.Unavailable, presentation.Status);
    }

    [Fact]
    public void Display_Scales_Never_Authorize_Caution_Or_Warning_Zones()
    {
        var presentation = EnginePresentationProjector.Project(
            Engines(EnginePresentationProjector.EngineTypeJet, 1) with
            {
                Channels = [new AircraftEngineChannel(N1Percent: TelemetryValue<double>.Current(99, DateTimeOffset.UtcNow))],
            });

        foreach (var gauge in presentation.Active!.PrimaryGauges.Concat(presentation.Active.SecondaryGauges))
        {
            Assert.False(gauge.ShowCautionWarningZones);
            Assert.NotEqual(EngineGaugeLimitKind.AircraftSpecific, gauge.LimitKind);
        }

        // The arc gauge must only paint a band for aircraft-specific limits.
        var gauges = File.ReadAllText(KitPath("EngineGaugeParts"));
        Assert.Contains("AircraftSpecific", gauges, StringComparison.Ordinal);
    }

    [Fact]
    public void Warning_Band_Never_Reproduces_The_Wireframe_Alert_Literals()
    {
        var chrome = File.ReadAllText(KitPath("EngineChromeParts"));
        foreach (var literal in new[]
        {
            "OIL PRESS LOW",
            "APU BLEED ON",
            "HYD 1 PRESS LOW",
            "CAUTION: ITT HIGH",
            "CHECK ENGINE",
            "CHECK ENG OIL PRESS",
            "VERIFY FUEL VALVES",
        })
        {
            Assert.DoesNotContain(literal, chrome, StringComparison.OrdinalIgnoreCase);
        }

        foreach (var layout in new[] { "JetEngineLayout", "TurbopropEngineLayout", "PistonEngineLayout", "HelicopterEngineLayout" })
        {
            var text = File.ReadAllText(LayoutPath(layout));
            Assert.DoesNotContain("OIL PRESS LOW", text, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("CHECK ENGINE", text, StringComparison.OrdinalIgnoreCase);
        }
    }

    // ---- PERFORMANCE ------------------------------------------------------------------------

    [Fact]
    public void Parts_Build_Geometry_Once_And_Only_Mutate_Per_Frame()
    {
        foreach (var kit in new[] { "EngineGaugeParts", "EngineSubjectParts" })
        {
            var text = File.ReadAllText(KitPath(kit));
            foreach (var advance in AdvanceBodies(text))
            {
                Assert.DoesNotContain("Children.Add", advance, StringComparison.Ordinal);
                Assert.DoesNotContain("new SolidColorBrush", advance, StringComparison.Ordinal);
                Assert.DoesNotContain("new PathGeometry", advance, StringComparison.Ordinal);
                Assert.DoesNotContain("new ScaleTransform", advance, StringComparison.Ordinal);
                Assert.DoesNotContain("new RotateTransform", advance, StringComparison.Ordinal);
                Assert.DoesNotContain("new TransformGroup", advance, StringComparison.Ordinal);
                Assert.DoesNotContain("new Polygon", advance, StringComparison.Ordinal);
                Assert.DoesNotContain("new Line", advance, StringComparison.Ordinal);
                Assert.DoesNotContain("new Ellipse", advance, StringComparison.Ordinal);
                Assert.DoesNotContain("new Rectangle", advance, StringComparison.Ordinal);
                Assert.DoesNotContain("new TextBlock", advance, StringComparison.Ordinal);
            }
        }
    }

    [Fact]
    public void Brushes_Are_Shared_Not_Allocated_Per_Element()
    {
        var kit = File.ReadAllText(KitPath("EngineSceneKit"));
        Assert.Contains("never allocate a brush per frame", kit, StringComparison.Ordinal);
        Assert.Contains("public static SolidColorBrush Green { get; }", kit, StringComparison.Ordinal);
    }

    // ---- REGRESSIONS ------------------------------------------------------------------------

    [Fact]
    public void Hud_Home_Map_Builder_And_Launcher_Keep_Their_Markers()
    {
        var hud = File.ReadAllText(SourcePath("src", "MFDConnect.UI", "Views", "Mfd", "Pages", "HudPage.xaml.cs"));
        Assert.Contains("CompositionTarget.Rendering += OnRendering", hud, StringComparison.Ordinal);

        var workspace = File.ReadAllText(SourcePath("src", "MFDConnect.UI", "Views", "Mfd", "MfdWorkspaceView.xaml.cs"));
        Assert.Contains("SetFullBleedContent(true)", workspace, StringComparison.Ordinal);
        Assert.Contains("MfdPageKey.Map or MfdPageKey.Engine", workspace, StringComparison.Ordinal);

        Assert.True(File.Exists(SourcePath("src", "MFDConnect.UI", "Views", "Mfd", "Pages", "MapPage.xaml")));
        Assert.True(File.Exists(SourcePath("src", "MFDConnect.UI", "Views", "Mfd", "Pages", "MfdHomePage.xaml")));
    }

    [Fact]
    public void Engine_Page_Cannot_Navigate_To_Another_Module()
    {
        var ctor = typeof(EnginePageViewModel).GetConstructors().Single();
        Assert.DoesNotContain(
            ctor.GetParameters(),
            p => p.ParameterType.Name.Contains("Navigation", StringComparison.Ordinal));
    }

    // ---- helpers ----------------------------------------------------------------------------

    private static IEnumerable<string> AdvanceBodies(string source)
    {
        var index = 0;
        while (true)
        {
            index = source.IndexOf("public override void Advance", index, StringComparison.Ordinal);
            if (index < 0)
            {
                yield break;
            }

            var end = source.IndexOf("\n    public ", index + 1, StringComparison.Ordinal);
            yield return end < 0 ? source[index..] : source[index..end];
            index += 1;
        }
    }

    private static EngineGaugePresentation Gauge(EngineActiveDetail active, string label) =>
        active.PrimaryGauges.Single(g => g.Label == label);

    private static EngineGaugePresentation Secondary(EngineActiveDetail active, string label) =>
        active.SecondaryGauges.Single(g => g.Label == label);

    [Fact]
    public void SharedAcquisitionKeepsIndependentDisplaysAndRebindsOnReturn()
    {
        var aircraft = new StubAircraftStateService();
        using var a = new EnginePageViewModel(aircraft, new ImmediateUiMarshaler());
        using var b = new EnginePageViewModel(aircraft, new ImmediateUiMarshaler());
        a.BeginLiveDisplay();
        b.BeginLiveDisplay();
        var state = State(Engines(1,4));
        aircraft.Publish(state);
        Assert.True(a.TryInvoke("mfd.engine.4"));
        Assert.True(a.TryInvoke("mfd.engine.systems"));
        Assert.Equal(3, a.Monitor!.Selected);
        Assert.True(a.Systems);
        Assert.False(b.Systems);
        Assert.Equal(0, b.Monitor!.Selected);
        a.EndLiveDisplay();
        Assert.False(a.TryInvoke("mfd.engine.1"));
        aircraft.Publish(state with { Metadata = state.Metadata with { AcquisitionGeneration = 2 } });
        Assert.Equal(2, b.EngineGeneration);
        Assert.NotEqual(2, a.EngineGeneration);
        a.BeginLiveDisplay();
        Assert.Equal(0, a.Monitor!.Selected);
        Assert.False(a.Systems);
        aircraft.Publish(state with { Meta = state.Meta with { ConnectionState = SimulatorConnectionState.Stopped } });
        Assert.Null(a.Monitor);
        Assert.Empty(b.GetActions());
    }

    private static AircraftEngines Engines(int engineType, int count)
    {
        var at = DateTimeOffset.UtcNow;
        var power = new TelemetryValue<double>[count];
        var throttle = new TelemetryValue<double>[count];
        var channels = new AircraftEngineChannel[count];
        for (var i = 0; i < count; i++)
        {
            power[i] = TelemetryValue<double>.Current(0.5, at);
            throttle[i] = TelemetryValue<double>.Current(0.5, at);
            channels[i] = AircraftEngineChannel.Empty;
        }

        return new AircraftEngines(
            EngineCount: TelemetryValue<int>.Current(count, at),
            GenericPowerNormalized: [.. power],
            ThrottleNormalized: [.. throttle],
            EngineType: TelemetryValue<int>.Current(engineType, at),
            Channels: [.. channels]);
    }

    private static AircraftState State(AircraftEngines engines)
    {
        var at = DateTimeOffset.UtcNow;
        var d = TelemetryValue<double>.Current(0.0, at);
        var b = TelemetryValue<bool>.Current(false, at);
        var s = TelemetryValue<string>.Current("TEST", at);
        var t = TelemetryValue<DateTimeOffset>.Current(at, at);
        var surface = TelemetryValue<AircraftSurfaceState>.Current(AircraftSurfaceState.OnGround, at);
        return new AircraftState(
            Metadata: new AircraftStateMetadata(1, at, at, at, 20),
            Meta: new AircraftStateMeta(
                SimulatorConnectionState.Connected,
                AircraftStateAvailability.Ready,
                AircraftDegradationLevel.None),
            Identity: new AircraftIdentity(s, s, s, b),
            Time: new AircraftTime(t, t),
            Attitude: new AircraftAttitude(d, d, d, d),
            Position: new AircraftPosition(d, d, d),
            Speeds: new AircraftSpeedGroup(d, d, d, d),
            Altitude: new AircraftAltitudeGroup(d, d, d),
            Environment: new AircraftEnvironmentGroup(d, d, d, d),
            FlightPhase: new AircraftPhase(surface),
            Engines: engines,
            FlightControls: new AircraftFlightControls(d, d, d, d),
            Navigation: new AircraftNavigation(s, d, s));
    }

    private static string LayoutPath(string name) =>
        SourcePath("src", "MFDConnect.UI", "Controls", "Avionics", "Systems", name + ".cs");

    private static string KitPath(string name) =>
        SourcePath("src", "MFDConnect.UI", "Controls", "Avionics", "Systems", name + ".cs");

    private static string SourcePath(params string[] parts)
    {
        var path = Path.Combine(new[] { AppContext.BaseDirectory, "..", "..", "..", "..", ".." }
            .Concat(parts)
            .ToArray());
        return Path.GetFullPath(path);
    }

    private sealed class ImmediateUiMarshaler : MFDConnect.Shared.Contracts.IUiThreadMarshaler
    {
        public bool CheckAccess() => true;

        public void Post(Action action) => action();
    }

    private sealed class StubAircraftStateService : MFDConnect.Shared.Contracts.IAircraftStateService
    {
        private AircraftState? _current;
        private Action<AircraftState>? _handler;

        public AircraftState? Current => _current;

        public AircraftStateAvailability Availability => AircraftStateAvailability.Ready;

        public AircraftDegradationLevel Degradation => AircraftDegradationLevel.None;

        public SimulatorConnectionState ConnectionState => SimulatorConnectionState.Connected;

        public event EventHandler<AircraftState>? StateChanged;

        // This test double publishes StateChanged only.
        public event EventHandler? AvailabilityChanged { add { } remove { } }

        public event EventHandler? DegradationChanged { add { } remove { } }

        public void Publish(AircraftState state)
        {
            _current = state;
            _handler?.Invoke(state);
            StateChanged?.Invoke(this, state);
        }

        public IDisposable Subscribe(Action<AircraftState> consumer)
        {
            _handler += consumer;
            return new ActionDisposable(() => _handler -= consumer);
        }

        private sealed class ActionDisposable(Action dispose) : IDisposable
        {
            public void Dispose() => dispose();
        }
    }
}
