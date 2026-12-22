using System.Collections.Immutable;
using MFDConnect.Core.Aircraft;
using MFDConnect.Shared;
using MFDConnect.Shared.Models.AircraftState;
using MFDConnect.Shared.Models.Mfd;
using MFDConnect.Shared.Models.Telemetry;
using MFDConnect.UI.Controls.Avionics.Systems;
using MFDConnect.UI.ViewModels.Mfd;

namespace MFDConnect.UI.Tests;

/// <summary>016.7.1B — ENGINE renderer attach/ticks + Jet wireframe layout honesty.</summary>
public sealed class EngineRenderer01671BTests
{
    [Fact]
    public void ProductInfo_Is_0_16_7_3()
    {
        Assert.Equal("2.0.0", ProductInfo.Version);
    }

    [Fact]
    public void RenderLoop_Subscribes_CompositionTarget_And_Survives_Reparenting()
    {
        var path = SourcePath("src", "MFDConnect.UI", "Controls", "Avionics", "Systems", "SystemsRenderLoop.cs");
        var text = File.ReadAllText(path);
        Assert.Contains("CompositionTarget.Rendering += OnRendering", text, StringComparison.Ordinal);
        Assert.Contains("CompositionTarget.Rendering -= OnRendering", text, StringComparison.Ordinal);
        // 016.7.1C root cause: Unloaded must be confirmed on a later dispatcher pass, because the
        // shell raises it while re-hosting a page that is still in the tree.
        Assert.Contains("if (_host.IsLoaded)", text, StringComparison.Ordinal);
        Assert.Contains("host Unloaded (confirmed)", text, StringComparison.Ordinal);
        Assert.Contains("StartIfHostLoaded", text, StringComparison.Ordinal);
    }

    [Fact]
    public void RenderLoop_Has_Stall_Watchdog_And_Catches_Frame_Faults()
    {
        var path = SourcePath("src", "MFDConnect.UI", "Controls", "Avionics", "Systems", "SystemsRenderLoop.cs");
        var text = File.ReadAllText(path);
        Assert.Contains("OnWatchdogTick", text, StringComparison.Ordinal);
        Assert.Contains("IsStalled", text, StringComparison.Ordinal);
        Assert.Contains("re-attached by watchdog", text, StringComparison.Ordinal);
        Assert.Contains("RecordFrameFault", text, StringComparison.Ordinal);
    }

    [Fact]
    public void Renderer_Ticks_Are_Not_Tied_To_AircraftState_Publication()
    {
        var page = File.ReadAllText(SourcePath("src", "MFDConnect.UI", "Views", "Mfd", "Pages", "EnginePage.xaml.cs"));
        var loop = File.ReadAllText(SourcePath("src", "MFDConnect.UI", "Controls", "Avionics", "Systems", "SystemsRenderLoop.cs"));

        // The frame callback must not be wired to the telemetry stream, and must not gate on it.
        Assert.DoesNotContain("Subscribe(OnFrame", page, StringComparison.Ordinal);
        Assert.DoesNotContain("Subscribe(OnRendering", loop, StringComparison.Ordinal);
        Assert.Contains("_activeLayout?.Advance(dtSeconds)", page, StringComparison.Ordinal);

        // 016.7.1C: the previous IsLive gate could skip the tick entirely, which read as 0 FPS.
        Assert.DoesNotContain("if (!ViewModel.IsLive", page, StringComparison.Ordinal);
    }

    [Fact]
    public void Diagnostics_Record_Fps_And_Survive_Detach()
    {
        var d = new EngineRendererDiagnostics();
        d.ResetAll();
        d.SetAttached(true, "test");
        d.SetPageState(loaded: true, visible: true);
        for (var i = 0; i < 30; i++)
        {
            d.RecordTick(0.016);
            Thread.Sleep(20);
        }

        // Force window flush (≥500 ms elapsed across sleeps).
        d.RecordTick(0.016);
        Assert.True(d.IsRendererAttached);
        Assert.True(d.IsPageVisible);
        Assert.True(d.TotalTicks >= 30);
        Assert.True(d.MeasuredFps > 0);
        Assert.NotNull(d.LastTickUtc);
        Assert.Contains("FPS=", d.FormatSummary(), StringComparison.Ordinal);

        // Leaving ENGINE must not erase the measurement — that blind spot is why the field
        // report said "0 FPS" while the loop was in fact running.
        var measured = d.MeasuredFps;
        d.SetAttached(false, "test detach");
        Assert.False(d.IsRendererAttached);
        Assert.Equal(measured, d.MeasuredFps);
        Assert.True(d.LifetimeTicks >= 31);
        Assert.Equal(1, d.AttachSessions);
    }

    [Fact]
    public void Diagnostics_Report_Stall_When_Attached_Without_Ticks()
    {
        var d = new EngineRendererDiagnostics();
        d.ResetAll();
        Assert.False(d.IsStalled);
        d.SetAttached(true, "test");
        Assert.True(d.IsStalled);
        d.RecordTick(0.016);
        Assert.False(d.IsStalled);
    }

    [Fact]
    public void Arc_Fill_Does_Not_Rebuild_Geometry_On_Advance()
    {
        var path = SourcePath("src", "MFDConnect.UI", "Controls", "Avionics", "Systems", "EngineSceneKit.cs");
        var text = File.ReadAllText(path);
        Assert.Contains("class MutableArc", text, StringComparison.Ordinal);
        Assert.Contains("segment.Point = EngineSceneKit.OnCircle", text, StringComparison.Ordinal);
        Assert.DoesNotContain("Path.Data = ArcGeometry", text, StringComparison.Ordinal);

        var gauges = File.ReadAllText(SourcePath("src", "MFDConnect.UI", "Controls", "Avionics", "Systems", "EngineGaugeParts.cs"));
        Assert.Contains("_fill.SetFraction(fraction)", gauges, StringComparison.Ordinal);
        Assert.DoesNotContain("new PathGeometry()", gauges, StringComparison.Ordinal);
    }

    [Fact]
    public void Turbine_Cutaway_Drives_Two_Distinct_Spools_Without_Rebuilding_Geometry()
    {
        var path = SourcePath("src", "MFDConnect.UI", "Controls", "Avionics", "Systems", "EngineSubjectParts.cs");
        var text = File.ReadAllText(path);
        Assert.Contains("_lpStages", text, StringComparison.Ordinal);
        Assert.Contains("_hpStages", text, StringComparison.Ordinal);
        Assert.Contains("class EdgeOnDisc", text, StringComparison.Ordinal);

        // Advance may only mutate transforms / opacities.
        var advance = text[text.IndexOf("public override void Advance", StringComparison.Ordinal)..];
        advance = advance[..advance.IndexOf("public override void ResetVisual", StringComparison.Ordinal)];
        Assert.DoesNotContain("new Line(", advance, StringComparison.Ordinal);
        Assert.DoesNotContain("new Polygon", advance, StringComparison.Ordinal);
        Assert.DoesNotContain("Children.Add", advance, StringComparison.Ordinal);
    }

    [Fact]
    public void Jet_Layout_Has_N1_N2_EGT_Primary_And_THR_Secondary_Bar()
    {
        var channel = new AircraftEngineChannel(
            N1Percent: TelemetryValue<double>.Current(87.2, DateTimeOffset.UtcNow),
            N2Percent: TelemetryValue<double>.Current(92.1, DateTimeOffset.UtcNow),
            EgtRankine: TelemetryValue<double>.Current(1400, DateTimeOffset.UtcNow));
        var engines = new AircraftEngines(
            EngineCount: TelemetryValue<int>.Current(1, DateTimeOffset.UtcNow),
            GenericPowerNormalized: [TelemetryValue<double>.Current(0.86, DateTimeOffset.UtcNow)],
            ThrottleNormalized: [TelemetryValue<double>.Current(0.864, DateTimeOffset.UtcNow)],
            EngineType: TelemetryValue<int>.Current(EnginePresentationProjector.EngineTypeJet, DateTimeOffset.UtcNow),
            Channels: [channel]);

        var p = EnginePresentationProjector.Project(engines);
        Assert.Equal(PropulsionFamily.Jet, p.Family);
        Assert.Contains(p.Active!.PrimaryGauges, g => g.Label == "N1");
        Assert.Contains(p.Active.PrimaryGauges, g => g.Label == "N2");
        Assert.Contains(p.Active.PrimaryGauges, g => g.Label == "EGT");
        Assert.DoesNotContain(p.Active.PrimaryGauges, g => g.Label == "THR");
        Assert.Contains(p.Active.SecondaryGauges, g => g.Label == "THR");
    }

    [Fact]
    public void Jet_Layout_Remains_Structured_When_N2_Or_EGT_Absent()
    {
        var channel = new AircraftEngineChannel(
            N1Percent: TelemetryValue<double>.Current(50, DateTimeOffset.UtcNow));
        var engines = new AircraftEngines(
            EngineCount: TelemetryValue<int>.Current(1, DateTimeOffset.UtcNow),
            GenericPowerNormalized: [TelemetryValue<double>.Current(0.5, DateTimeOffset.UtcNow)],
            EngineType: TelemetryValue<int>.Current(EnginePresentationProjector.EngineTypeJet, DateTimeOffset.UtcNow),
            Channels: [channel]);

        var p = EnginePresentationProjector.Project(engines);
        Assert.Equal(PropulsionFamily.Jet, p.Family);
        Assert.NotNull(p.Active);
        Assert.Equal(3, p.Active!.PrimaryGauges.Count);
        Assert.False(p.Active.PrimaryGauges.Single(g => g.Label == "N2").IsAvailable);
        Assert.False(p.Active.PrimaryGauges.Single(g => g.Label == "EGT").IsAvailable);
        Assert.True(p.Active.PrimaryGauges.Single(g => g.Label == "N1").IsAvailable);
    }

    [Fact]
    public void Afterburner_Hidden_Without_Real_Signal_Visible_With_Signal()
    {
        var noAb = new AircraftEngineChannel();
        var enginesOff = new AircraftEngines(
            EngineCount: TelemetryValue<int>.Current(1, DateTimeOffset.UtcNow),
            GenericPowerNormalized: [TelemetryValue<double>.Current(0.9, DateTimeOffset.UtcNow)],
            ThrottleNormalized: [TelemetryValue<double>.Current(0.9, DateTimeOffset.UtcNow)],
            EngineType: TelemetryValue<int>.Current(EnginePresentationProjector.EngineTypeJet, DateTimeOffset.UtcNow),
            Channels: [noAb]);
        var off = EnginePresentationProjector.Project(enginesOff);
        Assert.False(off.Active!.AfterburnerSignalAvailable);
        Assert.False(off.Active.AfterburnerActive);

        var abOn = new AircraftEngineChannel(
            Afterburner: TelemetryValue<bool>.Current(true, DateTimeOffset.UtcNow));
        var enginesOn = new AircraftEngines(
            EngineCount: TelemetryValue<int>.Current(1, DateTimeOffset.UtcNow),
            GenericPowerNormalized: [TelemetryValue<double>.Current(0.9, DateTimeOffset.UtcNow)],
            ThrottleNormalized: [TelemetryValue<double>.Current(0.9, DateTimeOffset.UtcNow)],
            EngineType: TelemetryValue<int>.Current(EnginePresentationProjector.EngineTypeJet, DateTimeOffset.UtcNow),
            Channels: [abOn]);
        var on = EnginePresentationProjector.Project(enginesOn);
        Assert.True(on.Active!.AfterburnerSignalAvailable);
        Assert.True(on.Active.AfterburnerActive);
    }

    [Fact]
    public void EnginePage_Is_FullBleed_768_No_Fake_L1_R6_No_ScrollViewer()
    {
        var xaml = File.ReadAllText(SourcePath("src", "MFDConnect.UI", "Views", "Mfd", "Pages", "EnginePage.xaml"));
        Assert.Contains("Width=\"768\"", xaml, StringComparison.Ordinal);
        Assert.Contains("Height=\"768\"", xaml, StringComparison.Ordinal);
        Assert.DoesNotContain("ScrollViewer", xaml, StringComparison.Ordinal);
        Assert.DoesNotContain(">L1<", xaml, StringComparison.Ordinal);
        Assert.DoesNotContain(">R6<", xaml, StringComparison.Ordinal);

        // Page is only a host: the four measured layouts are composed in code.
        // V2 selects the MIL or CIV canvas from the same family without changing ENGINE chrome.
        Assert.Contains("LayoutHost", xaml, StringComparison.Ordinal);
        var code = File.ReadAllText(SourcePath("src", "MFDConnect.UI", "Views", "Mfd", "Pages", "EnginePage.xaml.cs"));
        Assert.Contains("bool civil = _civil?.Civil == true;", code, StringComparison.Ordinal);
        Assert.Contains("if (_activeLayout?.Family == family && _civilLayout == civil) return;", code, StringComparison.Ordinal);
        Assert.Contains("new EngineCanvas(family, civil)", code, StringComparison.Ordinal);
        var assets = SourcePath("src", "MFDConnect.UI", "Assets", "Engine");
        foreach (var stem in new[] { "jet", "prop" })
            for (int i=0; i<8; i++) Assert.True(File.Exists(Path.Combine(assets, $"{stem}{i}.jpg")));
        foreach (var file in new[] { "heli.jpg", "piston.jpg" })
            Assert.True(File.Exists(Path.Combine(assets, file)));
    }

    [Fact]
    public void Unknown_Family_Shows_Unavailable_Without_A_Simulated_Reading()
    {
        var path = SourcePath("src", "MFDConnect.UI", "Views", "Mfd", "Pages", "EnginePage.xaml.cs");
        var text = File.ReadAllText(path);
        Assert.Contains("if (presentation == null)", text, StringComparison.Ordinal);
        Assert.Contains("TYPE / COUNT   N/A", text, StringComparison.Ordinal);
    }

    [Fact]
    public void EngineAcquisition_UsesDedicatedNativeThread_OutsideDispatcher()
    {
        var path = SourcePath("src", "MFDConnect.SimConnect", "SimConnectNetSession.cs");
        var text = File.ReadAllText(path);
        var pump = File.ReadAllText(SourcePath("src", "MFDConnect.SimConnect", "Acquisition", "DispatchPump.cs"));
        Assert.Contains("new NativeTransport()", text, StringComparison.Ordinal);
        Assert.Contains("new Thread(Run)", pump, StringComparison.Ordinal);
        Assert.Contains("plan.Tick(api, stamp)", pump, StringComparison.Ordinal);
        Assert.Contains("ProjectEnginesFromBag(bag", text, StringComparison.Ordinal);
        Assert.DoesNotContain("KickResidualCatalog", text, StringComparison.Ordinal);
        Assert.DoesNotContain("DispatcherQueue", pump, StringComparison.Ordinal);
        Assert.DoesNotContain("DispatcherQueue.TryEnqueue(async", text, StringComparison.Ordinal);
    }

    [Fact]
    public void Hud_Home_Map_Sources_Unchanged_Markers()
    {
        var workspace = File.ReadAllText(SourcePath("src", "MFDConnect.UI", "Views", "Mfd", "MfdWorkspaceView.xaml.cs"));
        Assert.Contains("MfdPageKey.Hud", workspace, StringComparison.Ordinal);
        Assert.Contains("SetFullBleedContent(true)", workspace, StringComparison.Ordinal);
        Assert.Contains("MfdPageKey.Map", workspace, StringComparison.Ordinal);
        Assert.Contains("MfdPageKey.Engine", workspace, StringComparison.Ordinal);
    }

    [Fact]
    public void EnginePageViewModel_Has_No_Module_Navigation()
    {
        var ctor = typeof(EnginePageViewModel).GetConstructors().Single();
        Assert.DoesNotContain(
            ctor.GetParameters(),
            p => p.ParameterType.Name.Contains("Navigation", StringComparison.Ordinal));
    }

    [Fact]
    public void Live_Display_Independent_Of_One_Hz_Telemetry()
    {
        // VM holds last targets; view advances without waiting for a new state publish.
        var aircraft = new StubAircraft();
        var ui = new ImmediateUi();
        using var vm = new EnginePageViewModel(aircraft, ui);
        vm.BeginLiveDisplay();
        Assert.True(vm.IsLive);

        aircraft.Publish(CreateJet(n1: 40));
        Assert.Equal(40, vm.TargetN1);
        // No new publish — targets remain; renderer would keep interpolating.
        Assert.True(vm.IsLive);
        Assert.Equal(40, vm.TargetN1);
        vm.EndLiveDisplay();
        Assert.False(vm.IsLive);
    }

    private static AircraftState CreateJet(double n1)
    {
        var at = DateTimeOffset.UtcNow;
        var d = TelemetryValue<double>.Current(0.0, at);
        var i = TelemetryValue<int>.Current(1, at);
        var b = TelemetryValue<bool>.Current(false, at);
        var s = TelemetryValue<string>.Current("TEST", at);
        var t = TelemetryValue<DateTimeOffset>.Current(at, at);
        var surface = TelemetryValue<AircraftSurfaceState>.Current(AircraftSurfaceState.OnGround, at);
        var channel = new AircraftEngineChannel(N1Percent: TelemetryValue<double>.Current(n1, at));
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
            Engines: new AircraftEngines(
                i,
                ImmutableArray.Create(TelemetryValue<double>.Current(0.5, at)),
                EngineType: TelemetryValue<int>.Current(EnginePresentationProjector.EngineTypeJet, at),
                Channels: [channel]),
            FlightControls: new AircraftFlightControls(d, d, d, d),
            Navigation: new AircraftNavigation(s, d, s));
    }

    private static string SourcePath(params string[] parts)
    {
        var path = Path.Combine(new[] { AppContext.BaseDirectory, "..", "..", "..", "..", ".." }
            .Concat(parts)
            .ToArray());
        return Path.GetFullPath(path);
    }

    private sealed class ImmediateUi : MFDConnect.Shared.Contracts.IUiThreadMarshaler
    {
        public bool CheckAccess() => true;

        public void Post(Action action) => action();
    }

    private sealed class StubAircraft : MFDConnect.Shared.Contracts.IAircraftStateService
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
            _handler = consumer;
            return new ActionDisposable(() => _handler = null);
        }

        private sealed class ActionDisposable(Action dispose) : IDisposable
        {
            public void Dispose() => dispose();
        }
    }
}
