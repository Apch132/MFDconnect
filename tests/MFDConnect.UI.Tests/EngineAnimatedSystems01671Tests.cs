using System.Collections.Immutable;
using MFDConnect.Shared;
using MFDConnect.Shared.Contracts;
using MFDConnect.Shared.Models.AircraftState;
using MFDConnect.Shared.Models.Mfd;
using MFDConnect.Shared.Models.Telemetry;
using MFDConnect.UI.ViewModels.Mfd;

namespace MFDConnect.UI.Tests;

/// <summary>016.7.1 — ENGINE full-bleed, reset, navigation honesty, ProductInfo.</summary>
public sealed class EngineAnimatedSystems01671Tests
{
    [Fact]
    public void ProductInfo_Is_0_16_7_1()
    {
        Assert.Equal("2.0.0", ProductInfo.Version);
    }

    [Fact]
    public void EnginePage_Root_Is_FullBleed_768()
    {
        var path = Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "..",
            "src", "MFDConnect.UI", "Views", "Mfd", "Pages", "EnginePage.xaml");
        path = Path.GetFullPath(path);
        Assert.True(File.Exists(path), path);
        var xaml = File.ReadAllText(path);
        Assert.Contains("Width=\"768\"", xaml, StringComparison.Ordinal);
        Assert.Contains("Height=\"768\"", xaml, StringComparison.Ordinal);
        Assert.Contains("Background=\"Black\"", xaml, StringComparison.Ordinal);
        Assert.DoesNotContain("LauncherSectionBorderStyle", xaml, StringComparison.Ordinal);
        Assert.DoesNotContain("ScrollViewer", xaml, StringComparison.Ordinal);
    }

    [Fact]
    public void Workspace_Enables_UnderChrome_For_Engine()
    {
        var path = Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "..",
            "src", "MFDConnect.UI", "Views", "Mfd", "MfdWorkspaceView.xaml.cs");
        path = Path.GetFullPath(path);
        var text = File.ReadAllText(path);
        Assert.Contains("MfdPageKey.Engine", text, StringComparison.Ordinal);
        Assert.Contains("SetMapUnderChrome", text, StringComparison.Ordinal);
    }

    [Fact]
    public void EnginePageViewModel_Family_Change_Requests_Visual_Reset()
    {
        var aircraft = new StubAircraftStateService();
        var ui = new ImmediateUiMarshaler();
        using var vm = new EnginePageViewModel(aircraft, ui);

        var resets = 0;
        vm.VisualResetRequested += () => resets++;

        aircraft.Publish(CreateState(engineType: 0)); // Piston
        aircraft.Publish(CreateState(engineType: 1)); // Jet
        aircraft.Publish(CreateState(engineType: 5)); // Turboprop

        Assert.True(resets >= 2);
        Assert.Equal(PropulsionFamily.Turboprop, vm.Family);
    }

    [Fact]
    public void Engine_Has_No_Module_To_Module_Navigation_From_Page()
    {
        var ctor = typeof(EnginePageViewModel).GetConstructors().Single();
        Assert.DoesNotContain(
            ctor.GetParameters(),
            p => p.ParameterType.Name.Contains("Navigation", StringComparison.Ordinal));
    }

    [Fact]
    public void Hud_Home_Map_Sources_Untouched_Markers()
    {
        var workspace = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "..",
            "src", "MFDConnect.UI", "Views", "Mfd", "MfdWorkspaceView.xaml.cs"));
        var text = File.ReadAllText(workspace);
        Assert.Contains("MfdPageKey.Hud", text, StringComparison.Ordinal);
        Assert.Contains("SetFullBleedContent(true)", text, StringComparison.Ordinal);
        Assert.Contains("MfdPageKey.Map", text, StringComparison.Ordinal);
    }

    private static AircraftState CreateState(int engineType)
    {
        var at = DateTimeOffset.UtcNow;
        var d = TelemetryValue<double>.Current(0.0, at);
        var i = TelemetryValue<int>.Current(1, at);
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
            Engines: new AircraftEngines(
                i,
                ImmutableArray.Create(TelemetryValue<double>.Current(0.5, at)),
                EngineType: TelemetryValue<int>.Current(engineType, at)),
            FlightControls: new AircraftFlightControls(d, d, d, d),
            Navigation: new AircraftNavigation(s, d, s));
    }

    private sealed class ImmediateUiMarshaler : IUiThreadMarshaler
    {
        public bool CheckAccess() => true;

        public void Post(Action action) => action();
    }

    private sealed class StubAircraftStateService : IAircraftStateService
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
