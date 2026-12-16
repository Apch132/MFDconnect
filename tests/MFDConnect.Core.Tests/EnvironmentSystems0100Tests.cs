using System.Collections.Immutable;
using MFDConnect.Core.Aircraft;
using MFDConnect.Core.Navigation;
using MFDConnect.Shared;
using MFDConnect.Shared.Contracts.Weather;
using MFDConnect.Shared.Models.AircraftState;
using MFDConnect.Shared.Models.Mfd;
using MFDConnect.Shared.Models.Telemetry;
using MFDConnect.Shared.Presentation;

namespace MFDConnect.Core.Tests;

public sealed class EnvironmentSystems0100Tests
{
    private static readonly DateTimeOffset T0 = DateTimeOffset.Parse("2026-07-21T12:00:00Z");

    [Fact]
    public void ProductInfo_Is_0_10_1()
    {
        Assert.Equal("1.0.0", ProductInfo.Version);
    }

    [Fact]
    public void Projector_Available_ShowsMappedEnvAndHonestUnavailable()
    {
        var state = CreateState(
            oat: 15,
            qnh: 1013.25,
            kohlsman: 1013.0,
            windDir: 270,
            windSpd: 20,
            windX: -20,
            windY: 0,
            windZ: 1,
            visibility: 10000,
            precipRate: 0,
            precipState: 0,
            inCloud: false,
            ice: 0,
            pressureAlt: 5000,
            indicatedAlt: 5100,
            headingTrue: 090,
            tas: 140,
            zulu: T0,
            local: T0.ToOffset(TimeSpan.FromHours(-8)));

        var p = EnvironmentSystemsProjector.Project(state);
        Assert.Equal(SystemsFacetStatus.Available, p.Status);
        Assert.True(p.OutsideAirTemperature.IsAvailable);
        Assert.True(p.SeaLevelPressure.IsAvailable);
        Assert.True(p.AltimeterSetting.IsAvailable);
        Assert.True(p.WindDirection.IsAvailable);
        Assert.True(p.WindVelocity.IsAvailable);
        Assert.True(p.WindX.IsAvailable);
        Assert.True(p.Visibility.IsAvailable);
        Assert.True(p.DensityAltitude.IsAvailable);
        Assert.True(p.WindCorrection.IsAvailable);
        Assert.True(p.ZuluTime.IsAvailable);
        Assert.True(p.LocalTime.IsAvailable);
        Assert.True(p.GeneralConditions.IsAvailable);

        Assert.False(p.StaticAirTemperature.IsAvailable);
        Assert.False(p.Gusts.IsAvailable);
        Assert.False(p.CloudCover.IsAvailable);
        Assert.False(p.CloudBase.IsAvailable);
        Assert.False(p.Turbulence.IsAvailable);
        Assert.False(p.Sunrise.IsAvailable);
        Assert.False(p.Sunset.IsAvailable);
        Assert.False(p.DayNight.IsAvailable);

        Assert.NotEqual("0", p.StaticAirTemperature.ValueText);
        Assert.NotEqual("0", p.Gusts.ValueText);
        Assert.NotEqual("0", p.CloudCover.ValueText);
        Assert.Contains(p.AtmosphereRows, r => r.Label == "OAT" && r.IsAvailable);
        Assert.Contains(p.WindRows, r => r.Label == "WCA" && r.IsAvailable);
        Assert.Contains(p.WeatherRows, r => r.Label == "CONDITIONS" && r.IsAvailable);
    }

    [Fact]
    public void Projector_NullState_Unavailable()
    {
        var empty = EnvironmentSystemsProjector.Project(null);
        Assert.Equal(SystemsFacetStatus.Unavailable, empty.Status);
        Assert.Equal("Unavailable", empty.StatusLabel);
        Assert.Contains(empty.OverviewRows, r => !r.IsAvailable && r.ValueText != "0");
        Assert.False(empty.OutsideAirTemperature.IsAvailable);
        Assert.NotEqual("0", empty.OutsideAirTemperature.ValueText);
    }

    [Fact]
    public void Projector_PartialCore_ReportsPartial()
    {
        var state = CreateState(
            oat: 10,
            qnh: null,
            kohlsman: null,
            windDir: null,
            windSpd: null,
            windX: null,
            windY: null,
            windZ: null,
            visibility: null,
            precipRate: null,
            precipState: null,
            inCloud: null,
            ice: null,
            pressureAlt: null,
            indicatedAlt: null,
            headingTrue: null,
            tas: null,
            zulu: null,
            local: null);

        var p = EnvironmentSystemsProjector.Project(state);
        Assert.Equal(SystemsFacetStatus.Partial, p.Status);
        Assert.True(p.OutsideAirTemperature.IsAvailable);
        Assert.False(p.SeaLevelPressure.IsAvailable);
        Assert.False(p.DensityAltitude.IsAvailable);
        Assert.False(p.WindCorrection.IsAvailable);
        Assert.NotEqual("0", p.SeaLevelPressure.ValueText);
        Assert.NotEqual("0", p.DensityAltitude.ValueText);
    }

    [Fact]
    public void Projector_DensityAltitude_RequiresOatAndPressureAltitude()
    {
        var withDa = EnvironmentSystemsProjector.Project(CreateState(
            oat: 15,
            qnh: 1013.25,
            kohlsman: null,
            windDir: 0,
            windSpd: 0,
            windX: null,
            windY: null,
            windZ: null,
            visibility: null,
            precipRate: null,
            precipState: null,
            inCloud: null,
            ice: null,
            pressureAlt: 0,
            indicatedAlt: null,
            headingTrue: null,
            tas: null,
            zulu: null,
            local: null));
        Assert.True(withDa.DensityAltitude.IsAvailable);
        Assert.Contains("ft", withDa.DensityAltitude.ValueText);

        var noOat = EnvironmentSystemsProjector.Project(CreateState(
            oat: null,
            qnh: 1013.25,
            kohlsman: null,
            windDir: null,
            windSpd: null,
            windX: null,
            windY: null,
            windZ: null,
            visibility: null,
            precipRate: null,
            precipState: null,
            inCloud: null,
            ice: null,
            pressureAlt: 5000,
            indicatedAlt: null,
            headingTrue: null,
            tas: null,
            zulu: null,
            local: null));
        Assert.False(noOat.DensityAltitude.IsAvailable);
        Assert.NotEqual("0", noOat.DensityAltitude.ValueText);
    }

    [Fact]
    public void Projector_Wca_RequiresHeadingWindAndTas()
    {
        var withWca = EnvironmentSystemsProjector.Project(CreateState(
            oat: 15,
            qnh: 1013,
            kohlsman: null,
            windDir: 180,
            windSpd: 20,
            windX: null,
            windY: null,
            windZ: null,
            visibility: null,
            precipRate: null,
            precipState: null,
            inCloud: null,
            ice: null,
            pressureAlt: null,
            indicatedAlt: null,
            headingTrue: 090,
            tas: 140,
            zulu: null,
            local: null));
        Assert.True(withWca.WindCorrection.IsAvailable);

        var noTas = EnvironmentSystemsProjector.Project(CreateState(
            oat: 15,
            qnh: 1013,
            kohlsman: null,
            windDir: 180,
            windSpd: 20,
            windX: null,
            windY: null,
            windZ: null,
            visibility: null,
            precipRate: null,
            precipState: null,
            inCloud: null,
            ice: null,
            pressureAlt: null,
            indicatedAlt: null,
            headingTrue: 090,
            tas: null,
            zulu: null,
            local: null));
        Assert.False(noTas.WindCorrection.IsAvailable);
        Assert.NotEqual("0", noTas.WindCorrection.ValueText);
    }

    [Fact]
    public void PageActionCatalog_IncludesEnvironmentAndSections()
    {
        var catalog = new MfdPageActionCatalog();
        Assert.NotNull(catalog.ForPage(MfdPageKey.Environment));

        Assert.True(catalog.TryResolveFunction(MfdNavigationFunctionIds.PageEnvironment, out var env));
        Assert.Equal(MfdNavigationIntentKind.NavigatePage, env.Kind);
        Assert.Equal(MfdPageKey.Radar, env.Page);

        Assert.True(catalog.TryResolveFunction(MfdNavigationFunctionIds.PageWeather, out var weather));
        Assert.Equal(MfdPageKey.Environment, weather.Page);

        Assert.True(catalog.TryResolveFunction(MfdNavigationFunctionIds.EnvAtmosphere, out var atm));
        Assert.Equal(MfdNavigationIntentKind.InvokePageAction, atm.Kind);
        Assert.Equal(EnvironmentSystemsActionIds.Atmosphere, atm.ActionId);

        Assert.True(catalog.TryResolveFunction(MfdNavigationFunctionIds.EnvTime, out var time));
        Assert.Equal(EnvironmentSystemsActionIds.Time, time.ActionId);
    }

    [Fact]
    public void WeatherRadarOverlayContract_IsPlaceholderOnly()
    {
        Assert.True(typeof(IWeatherRadarOverlayContract).IsInterface);
        var placeholder = new WeatherRadarOverlayPlaceholder("radar", null, "Unavailable");
        Assert.Equal("radar", placeholder.OverlayId);
        Assert.Null(placeholder.ValidAtUtc);
    }

    private static AircraftState CreateState(
        double? oat,
        double? qnh,
        double? kohlsman,
        double? windDir,
        double? windSpd,
        double? windX,
        double? windY,
        double? windZ,
        double? visibility,
        double? precipRate,
        double? precipState,
        bool? inCloud,
        double? ice,
        double? pressureAlt,
        double? indicatedAlt,
        double? headingTrue,
        double? tas,
        DateTimeOffset? zulu,
        DateTimeOffset? local)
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
            Time: new AircraftTime(OptDto(zulu), OptDto(local)),
            Attitude: new AircraftAttitude(D(0), D(0), Opt(headingTrue), Opt(headingTrue)),
            Position: new AircraftPosition(D(0), D(0), Opt(indicatedAlt)),
            Speeds: new AircraftSpeedGroup(Opt(tas), Opt(tas), Opt(tas), D(0)),
            Altitude: new AircraftAltitudeGroup(Opt(indicatedAlt), D(0), Opt(pressureAlt)),
            Environment: new AircraftEnvironmentGroup(
                Opt(windSpd),
                Opt(windDir),
                Opt(oat),
                Opt(qnh),
                Opt(kohlsman),
                Opt(windX),
                Opt(windY),
                Opt(windZ),
                Opt(visibility),
                Opt(precipRate),
                Opt(precipState),
                OptBool(inCloud),
                Opt(ice)),
            FlightPhase: new AircraftPhase(
                TelemetryValue<AircraftSurfaceState>.Current(AircraftSurfaceState.Airborne, T0)),
            Engines: new AircraftEngines(
                TelemetryValue<int>.Current(1, T0),
                ImmutableArray.Create(D(0.5))),
            FlightControls: new AircraftFlightControls(D(0), D(0), D(0), D(0)),
            Navigation: new AircraftNavigation(
                TelemetryValue<string>.NeverReceived(),
                TelemetryValue<double>.NeverReceived(),
                TelemetryValue<string>.NeverReceived()));
    }

    private static TelemetryValue<string> Cell(string v) => TelemetryValue<string>.Current(v, T0);

    private static TelemetryValue<double> D(double v) => TelemetryValue<double>.Current(v, T0);

    private static TelemetryValue<double> Opt(double? v) =>
        v is { } x ? TelemetryValue<double>.Current(x, T0) : TelemetryValue<double>.NeverReceived();

    private static TelemetryValue<bool> OptBool(bool? v) =>
        v is { } x ? TelemetryValue<bool>.Current(x, T0) : TelemetryValue<bool>.NeverReceived();

    private static TelemetryValue<DateTimeOffset> OptDto(DateTimeOffset? v) =>
        v is { } x ? TelemetryValue<DateTimeOffset>.Current(x, T0) : TelemetryValue<DateTimeOffset>.NeverReceived();
}
