using System.Collections.Immutable;
using MFDConnect.Core.Aircraft;
using MFDConnect.Core.Navigation;
using MFDConnect.Shared;
using MFDConnect.Shared.Models.AircraftState;
using MFDConnect.Shared.Models.Mfd;
using MFDConnect.Shared.Models.Telemetry;
using MFDConnect.Shared.Presentation;

namespace MFDConnect.Core.Tests;

public sealed class NavigationSystems0099Tests
{
    private static readonly DateTimeOffset T0 = DateTimeOffset.Parse("2026-07-21T12:00:00Z");

    [Fact]
    public void ProductInfo_Is_0_9_9()
    {
        Assert.Equal("2.0.0", ProductInfo.Version);
    }

    [Fact]
    public void Projector_Available_ShowsMappedNavAndHonestUnavailable()
    {
        var state = CreateState(
            headingMag: 090,
            headingTrue: 100,
            tas: 140,
            gs: 130,
            windDir: 180,
            windSpd: 20,
            wpIdent: "SEA",
            wpDist: 26.0,
            radios: CreateRadios(
                nav1: 110.3,
                nav2: 111.0,
                dme: 12.5,
                obs: 275,
                cdi: 20,
                gsi: -10,
                bearing: 280,
                dtk: 275,
                gpsDist: 26.0,
                xtk: 0.2) with { NavHasDme = TelemetryValue<bool>.Current(true, T0) });

        var p = NavigationSystemsProjector.Project(state);
        Assert.Equal(SystemsFacetStatus.Available, p.Status);
        Assert.True(p.HeadingMagnetic.IsAvailable);
        Assert.True(p.SelectedCourse.IsAvailable);
        Assert.True(p.CdiHorizontal.IsAvailable);
        Assert.True(p.Bearing.IsAvailable);
        Assert.True(p.Dme.IsAvailable);
        var systems = state.Systems!;
        foreach (var flag in new[] { TelemetryValue<bool>.Current(false, T0),
                     TelemetryValue<bool>.Stale(true, T0), TelemetryValue<bool>.NeverReceived() })
        {
            var without = state with { Systems = systems with { Radios = systems.Radios with { NavHasDme = flag } } };
            Assert.False(NavigationSystemsProjector.Project(without).Dme.IsAvailable);
        }
        Assert.True(p.WaypointIdent.IsAvailable);
        Assert.True(p.Eta.IsAvailable);
        Assert.True(p.WindCorrection.IsAvailable);
        Assert.False(p.Track.IsAvailable);
        Assert.False(p.GroundTrack.IsAvailable);
        Assert.False(p.ToFrom.IsAvailable);
        Assert.False(p.Drift.IsAvailable);
        Assert.NotEqual("0", p.Track.ValueText);
        Assert.NotEqual("0", p.ToFrom.ValueText);
        Assert.Contains(p.NavSources, s => s.Id == "nav1");
        Assert.Contains(p.OverviewRows, r => r.Label == "HDG MAG" && r.IsAvailable);
        Assert.Contains(p.HsiRows, r => r.Label == "CRS / OBS" && r.IsAvailable);
        Assert.Contains(p.WindRows, r => r.Label == "WIND CORR" && r.IsAvailable);
    }

    [Fact]
    public void Projector_NullState_Unavailable()
    {
        var empty = NavigationSystemsProjector.Project(null);
        Assert.Equal(SystemsFacetStatus.Unavailable, empty.Status);
        Assert.Equal("Unavailable", empty.StatusLabel);
        Assert.Empty(empty.NavSources);
        Assert.Contains(empty.OverviewRows, r => !r.IsAvailable && r.ValueText != "0");
    }

    [Fact]
    public void Projector_PartialCore_ReportsPartial()
    {
        var state = CreateState(
            headingMag: 045,
            headingTrue: null,
            tas: null,
            gs: null,
            windDir: null,
            windSpd: null,
            wpIdent: null,
            wpDist: null,
            radios: CreateRadios(
                nav1: null,
                nav2: null,
                dme: null,
                obs: null,
                cdi: null,
                gsi: null,
                bearing: null,
                dtk: null,
                gpsDist: null,
                xtk: null));

        var p = NavigationSystemsProjector.Project(state);
        Assert.Equal(SystemsFacetStatus.Partial, p.Status);
        Assert.True(p.HeadingMagnetic.IsAvailable);
        Assert.False(p.SelectedCourse.IsAvailable);
        Assert.False(p.Eta.IsAvailable);
        Assert.NotEqual("0", p.SelectedCourse.ValueText);
    }

    [Fact]
    public void Projector_Eta_RequiresDistanceAndGroundSpeed()
    {
        var withEta = NavigationSystemsProjector.Project(CreateState(
            headingMag: 090,
            headingTrue: 090,
            tas: 120,
            gs: 120,
            windDir: 0,
            windSpd: 0,
            wpIdent: "ABC",
            wpDist: 60,
            radios: null));
        Assert.True(withEta.Eta.IsAvailable);
        Assert.Contains("min", withEta.Eta.ValueText);

        var noGs = NavigationSystemsProjector.Project(CreateState(
            headingMag: 090,
            headingTrue: 090,
            tas: 120,
            gs: null,
            windDir: 0,
            windSpd: 0,
            wpIdent: "ABC",
            wpDist: 60,
            radios: null));
        Assert.False(noGs.Eta.IsAvailable);
        Assert.NotEqual("0", noGs.Eta.ValueText);
    }

    [Fact]
    public void PageActionCatalog_IncludesHsiAndSections()
    {
        var catalog = new MfdPageActionCatalog();
        Assert.NotNull(catalog.ForPage(MfdPageKey.Hsi));

        Assert.True(catalog.TryResolveFunction(MfdNavigationFunctionIds.PageHsi, out var hsi));
        Assert.Equal(MfdNavigationIntentKind.NavigatePage, hsi.Kind);
        Assert.Equal(MfdPageKey.Hsi, hsi.Page);

        Assert.True(catalog.TryResolveFunction(MfdNavigationFunctionIds.NavCdi, out var cdi));
        Assert.Equal(MfdNavigationIntentKind.InvokePageAction, cdi.Kind);
        Assert.Equal(NavigationSystemsActionIds.Cdi, cdi.ActionId);

        Assert.True(catalog.TryResolveFunction(MfdNavigationFunctionIds.NavWind, out var wind));
        Assert.Equal(NavigationSystemsActionIds.Wind, wind.ActionId);

        Assert.True(catalog.TryResolveFunction(MfdNavigationFunctionIds.Home, out var home));
        Assert.Equal(MfdNavigationIntentKind.GoHome, home.Kind);
        Assert.True(catalog.TryResolveFunction(MfdNavigationFunctionIds.Back, out var back));
        Assert.Equal(MfdNavigationIntentKind.GoBack, back.Kind);
    }

    private static AircraftState CreateState(
        double? headingMag,
        double? headingTrue,
        double? tas,
        double? gs,
        double? windDir,
        double? windSpd,
        string? wpIdent,
        double? wpDist,
        AircraftRadios? radios)
    {
        return new AircraftState(
            Metadata: new AircraftStateMetadata(1, T0, T0, T0, 10),
            Meta: new AircraftStateMeta(
                SimulatorConnectionState.Connected,
                AircraftStateAvailability.Partial,
                AircraftDegradationLevel.None),
            Identity: new AircraftIdentity(
                Cell("C172"),
                Cell("C172"),
                Cell("N1"),
                TelemetryValue<bool>.Current(false, T0)),
            Time: new AircraftTime(
                TelemetryValue<DateTimeOffset>.Unsupported(),
                TelemetryValue<DateTimeOffset>.Unsupported()),
            Attitude: new AircraftAttitude(
                D(0),
                D(0),
                Opt(headingTrue),
                Opt(headingMag)),
            Position: new AircraftPosition(D(0), D(0), D(0)),
            Speeds: new AircraftSpeedGroup(Opt(tas), Opt(tas), Opt(gs), D(0)),
            Altitude: new AircraftAltitudeGroup(D(0), D(0), TelemetryValue<double>.NeverReceived()),
            Environment: new AircraftEnvironmentGroup(Opt(windSpd), Opt(windDir), D(15), D(1013)),
            FlightPhase: new AircraftPhase(
                TelemetryValue<AircraftSurfaceState>.Current(AircraftSurfaceState.Airborne, T0)),
            Engines: new AircraftEngines(
                TelemetryValue<int>.Current(1, T0),
                ImmutableArray.Create(D(0.5)),
                EngineGroupLabel: "test"),
            FlightControls: new AircraftFlightControls(D(0), D(0), D(0), D(0)),
            Navigation: new AircraftNavigation(
                wpIdent is null ? TelemetryValue<string>.NeverReceived() : Cell(wpIdent),
                Opt(wpDist),
                TelemetryValue<string>.Unsupported()),
            Systems: radios is null ? null : CreateSystems(radios));
    }

    private static AircraftSystems CreateSystems(AircraftRadios radios) =>
        new(
            Fuel: new AircraftFuel(
                TelemetryValue<double>.NeverReceived(),
                TelemetryValue<double>.NeverReceived(),
                TelemetryValue<double>.NeverReceived(),
                TelemetryValue<double>.NeverReceived(),
                TelemetryValue<double>.NeverReceived(),
                TelemetryValue<double>.NeverReceived(),
                TelemetryValue<double>.NeverReceived(),
                TelemetryValue<double>.NeverReceived(),
                TelemetryValue<double>.NeverReceived(),
                TelemetryValue<double>.NeverReceived(),
                TelemetryValue<double>.NeverReceived(),
                TelemetryValue<double>.NeverReceived(),
                TelemetryValue<int>.NeverReceived(),
                TelemetryValue<bool>.NeverReceived(),
                TelemetryValue<bool>.NeverReceived()),
            Electrical: new AircraftElectrical(
                TelemetryValue<bool>.NeverReceived(),
                TelemetryValue<bool>.NeverReceived(),
                TelemetryValue<bool>.NeverReceived(),
                TelemetryValue<double>.NeverReceived(),
                TelemetryValue<double>.NeverReceived(),
                TelemetryValue<bool>.NeverReceived(),
                TelemetryValue<bool>.NeverReceived(),
                TelemetryValue<double>.NeverReceived()),
            Hydraulics: new AircraftSystemsHydraulics(
                TelemetryValue<double>.NeverReceived(),
                TelemetryValue<double>.NeverReceived(),
                TelemetryValue<double>.NeverReceived(),
                TelemetryValue<double>.NeverReceived(),
                TelemetryValue<double>.NeverReceived()),
            GearBrakes: new AircraftGearBrakes(
                TelemetryValue<bool>.NeverReceived(),
                TelemetryValue<double>.NeverReceived(),
                TelemetryValue<double>.NeverReceived(),
                TelemetryValue<double>.NeverReceived(),
                TelemetryValue<bool>.NeverReceived(),
                TelemetryValue<bool>.NeverReceived(),
                TelemetryValue<double>.NeverReceived(),
                TelemetryValue<double>.NeverReceived()),
            Autopilot: new AircraftAutopilot(
                TelemetryValue<bool>.NeverReceived(),
                TelemetryValue<bool>.NeverReceived(),
                TelemetryValue<bool>.NeverReceived(),
                TelemetryValue<double>.NeverReceived(),
                TelemetryValue<bool>.NeverReceived(),
                TelemetryValue<double>.NeverReceived(),
                TelemetryValue<bool>.NeverReceived(),
                TelemetryValue<bool>.NeverReceived(),
                TelemetryValue<bool>.NeverReceived(),
                TelemetryValue<double>.NeverReceived(),
                TelemetryValue<bool>.NeverReceived(),
                TelemetryValue<double>.NeverReceived(),
                TelemetryValue<bool>.NeverReceived(),
                TelemetryValue<bool>.NeverReceived(),
                TelemetryValue<bool>.NeverReceived()),
            Radios: radios,
            Lighting: new AircraftLighting(
                TelemetryValue<bool>.NeverReceived(),
                TelemetryValue<bool>.NeverReceived(),
                TelemetryValue<bool>.NeverReceived(),
                TelemetryValue<bool>.NeverReceived(),
                TelemetryValue<bool>.NeverReceived(),
                TelemetryValue<bool>.NeverReceived()),
            Weight: new AircraftWeightBalance(
                TelemetryValue<double>.NeverReceived(),
                TelemetryValue<double>.NeverReceived(),
                TelemetryValue<double>.NeverReceived(),
                TelemetryValue<double>.NeverReceived()),
            Simulator: new AircraftSimulatorStatus(
                TelemetryValue<double>.NeverReceived(),
                TelemetryValue<bool>.NeverReceived(),
                TelemetryValue<bool>.NeverReceived(),
                TelemetryValue<int>.NeverReceived()),
            Ground: new AircraftGroundOperations(
                TelemetryValue<bool>.NeverReceived(),
                TelemetryValue<bool>.NeverReceived(),
                TelemetryValue<double>.NeverReceived(),
                TelemetryValue<bool>.NeverReceived()),
            Dynamics: new AircraftDynamicsExtras(
                TelemetryValue<double>.NeverReceived(),
                TelemetryValue<double>.NeverReceived(),
                TelemetryValue<double>.NeverReceived(),
                TelemetryValue<double>.NeverReceived(),
                TelemetryValue<double>.NeverReceived(),
                TelemetryValue<double>.NeverReceived()));

    private static AircraftRadios CreateRadios(
        double? nav1,
        double? nav2,
        double? dme,
        double? obs,
        double? cdi,
        double? gsi,
        double? bearing,
        double? dtk,
        double? gpsDist,
        double? xtk) =>
        new(
            TelemetryValue<double>.NeverReceived(),
            TelemetryValue<double>.NeverReceived(),
            Opt(nav1),
            TelemetryValue<int>.NeverReceived(),
            TelemetryValue<string>.NeverReceived(),
            Opt(gpsDist),
            Opt(xtk),
            TelemetryValue<double>.NeverReceived(),
            TelemetryValue<double>.NeverReceived(),
            TelemetryValue<double>.NeverReceived(),
            Opt(nav2),
            TelemetryValue<double>.NeverReceived(),
            TelemetryValue<int>.NeverReceived(),
            Opt(dme),
            Opt(obs),
            Opt(cdi),
            Opt(gsi),
            Opt(bearing),
            Opt(dtk));

    private static TelemetryValue<double> D(double v) => TelemetryValue<double>.Current(v, T0);

    private static TelemetryValue<double> Opt(double? v) =>
        v is null ? TelemetryValue<double>.NeverReceived() : TelemetryValue<double>.Current(v.Value, T0);

    private static TelemetryValue<string> Cell(string v) => TelemetryValue<string>.Current(v, T0);
}
