using MFDConnect.Core.Aircraft;
using MFDConnect.Core.Navigation;
using MFDConnect.Shared;
using MFDConnect.Shared.Models.AircraftState;
using MFDConnect.Shared.Models.Mfd;
using MFDConnect.Shared.Models.Telemetry;
using MFDConnect.Shared.Presentation;

namespace MFDConnect.Core.Tests;

public sealed class SystemsPages0098Tests
{
    private static readonly DateTimeOffset T0 = DateTimeOffset.Parse("2026-07-21T12:00:00Z");

    [Fact]
    public void ProductInfo_Is_0_9_8()
    {
        Assert.Equal("2.0.0", ProductInfo.Version);
    }

    [Fact]
    public void RadiosProjector_Available_AndPartial()
    {
        var full = CreateSystems(radios: new AircraftRadios(
            TelemetryValue<double>.Current(118.7, T0),
            TelemetryValue<double>.Current(121.5, T0),
            TelemetryValue<double>.Current(110.5, T0),
            TelemetryValue<int>.Current(1200, T0),
            TelemetryValue<string>.Current("ABC", T0),
            TelemetryValue<double>.Current(12.0, T0),
            TelemetryValue<double>.Current(0.1, T0),
            TelemetryValue<double>.Current(124.0, T0),
            TelemetryValue<double>.Current(118.0, T0),
            TelemetryValue<double>.Current(109.0, T0),
            TelemetryValue<double>.Current(111.0, T0),
            TelemetryValue<double>.Current(350.0, T0),
            TelemetryValue<int>.Current(1, T0),
            TelemetryValue<double>.Current(5.5, T0),
            TelemetryValue<double>.Current(270, T0),
            TelemetryValue<double>.Current(10, T0),
            TelemetryValue<double>.Current(0, T0),
            TelemetryValue<double>.Current(280, T0),
            TelemetryValue<double>.Current(275, T0)));

        var available = RadiosSystemsProjector.Project(full);
        Assert.Equal(SystemsFacetStatus.Available, available.Status);
        Assert.Equal("Available", available.StatusLabel);
        Assert.Contains(available.ComRadios, r => r.Id == "com1");
        Assert.Contains(available.ComRadios, r => r.Id == "com2");
        Assert.Contains(available.NavRadios, r => r.Id == "nav1");
        Assert.True(available.TransponderIdent.IsAvailable == false);
        Assert.NotEqual("0", available.TransponderIdent.ValueText);

        var partial = CreateSystems(radios: new AircraftRadios(
            TelemetryValue<double>.Current(118.7, T0),
            TelemetryValue<double>.NeverReceived(),
            TelemetryValue<double>.NeverReceived(),
            TelemetryValue<int>.NeverReceived(),
            TelemetryValue<string>.NeverReceived(),
            TelemetryValue<double>.NeverReceived(),
            TelemetryValue<double>.NeverReceived(),
            TelemetryValue<double>.NeverReceived(),
            TelemetryValue<double>.NeverReceived(),
            TelemetryValue<double>.NeverReceived(),
            TelemetryValue<double>.NeverReceived(),
            TelemetryValue<double>.NeverReceived(),
            TelemetryValue<int>.NeverReceived(),
            TelemetryValue<double>.NeverReceived(),
            TelemetryValue<double>.NeverReceived(),
            TelemetryValue<double>.NeverReceived(),
            TelemetryValue<double>.NeverReceived(),
            TelemetryValue<double>.NeverReceived(),
            TelemetryValue<double>.NeverReceived()));

        var p = RadiosSystemsProjector.Project(partial);
        Assert.Equal(SystemsFacetStatus.Partial, p.Status);
        Assert.False(p.Com2Active.IsAvailable);
        Assert.NotEqual("0", p.Com2Active.ValueText);
    }

    [Fact]
    public void RadiosProjector_NullSystems_Unavailable()
    {
        var empty = RadiosSystemsProjector.Project(null);
        Assert.Equal(SystemsFacetStatus.Unavailable, empty.Status);
        Assert.Equal("Unavailable", empty.StatusLabel);
        Assert.Empty(empty.ComRadios);
        Assert.Contains(empty.OverviewRows, r => !r.IsAvailable && r.ValueText != "0");
    }

    [Fact]
    public void AutopilotProjector_Available_ModesAndTargets()
    {
        var systems = CreateSystems(autopilot: new AircraftAutopilot(
            TelemetryValue<bool>.Current(true, T0),
            TelemetryValue<bool>.Current(true, T0),
            TelemetryValue<bool>.Current(true, T0),
            TelemetryValue<double>.Current(270, T0),
            TelemetryValue<bool>.Current(true, T0),
            TelemetryValue<double>.Current(5000, T0),
            TelemetryValue<bool>.Current(false, T0),
            TelemetryValue<bool>.Current(true, T0),
            TelemetryValue<bool>.Current(true, T0),
            TelemetryValue<double>.Current(-500, T0),
            TelemetryValue<bool>.Current(false, T0),
            TelemetryValue<double>.Current(180, T0),
            TelemetryValue<bool>.Current(false, T0),
            TelemetryValue<bool>.Current(true, T0),
            TelemetryValue<bool>.Current(false, T0)));

        var presentation = AutopilotSystemsProjector.Project(systems);
        Assert.Equal(SystemsFacetStatus.Available, presentation.Status);
        Assert.True(presentation.Master.IsAvailable);
        Assert.False(presentation.Backcourse.IsAvailable);
        Assert.False(presentation.YawDamper.IsAvailable);
        Assert.False(presentation.SelectedMach.IsAvailable);
        Assert.NotEqual("0", presentation.Backcourse.ValueText);
        Assert.NotEmpty(presentation.Modes);
        Assert.Contains(presentation.TargetRows, r => r.Label == "ALT TARGET" && r.IsAvailable);
        Assert.Contains(presentation.TargetRows, r => r.Label == "VS TARGET" && r.IsAvailable);
    }

    [Fact]
    public void AutopilotProjector_StaleCore_ReportsStale()
    {
        var systems = CreateSystems(autopilot: new AircraftAutopilot(
            TelemetryValue<bool>.Stale(true, T0),
            TelemetryValue<bool>.NeverReceived(),
            TelemetryValue<bool>.Stale(true, T0),
            TelemetryValue<double>.Stale(090, T0),
            TelemetryValue<bool>.NeverReceived(),
            TelemetryValue<double>.Stale(3000, T0),
            TelemetryValue<bool>.NeverReceived(),
            TelemetryValue<bool>.NeverReceived(),
            TelemetryValue<bool>.NeverReceived(),
            TelemetryValue<double>.NeverReceived(),
            TelemetryValue<bool>.NeverReceived(),
            TelemetryValue<double>.NeverReceived(),
            TelemetryValue<bool>.NeverReceived(),
            TelemetryValue<bool>.NeverReceived(),
            TelemetryValue<bool>.NeverReceived()));

        var presentation = AutopilotSystemsProjector.Project(systems);
        Assert.Equal(SystemsFacetStatus.Stale, presentation.Status);
    }

    [Fact]
    public void PageActionCatalog_IncludesRadioAndAutopilot()
    {
        var catalog = new MfdPageActionCatalog();
        Assert.NotNull(catalog.ForPage(MfdPageKey.Radios));
        Assert.NotNull(catalog.ForPage(MfdPageKey.Autopilot));

        Assert.True(catalog.TryResolveFunction(MfdNavigationFunctionIds.PageRadios, out var radios));
        Assert.Equal(MfdNavigationIntentKind.NavigatePage, radios.Kind);
        Assert.Equal(MfdPageKey.Radios, radios.Page);

        Assert.True(catalog.TryResolveFunction(MfdNavigationFunctionIds.PageAutopilot, out var ap));
        Assert.Equal(MfdPageKey.Autopilot, ap.Page);

        Assert.True(catalog.TryResolveFunction(MfdNavigationFunctionIds.RadioCom, out var com));
        Assert.Equal(MfdNavigationIntentKind.InvokePageAction, com.Kind);
        Assert.Equal(RadiosSystemsActionIds.Com, com.ActionId);

        Assert.True(catalog.TryResolveFunction(MfdNavigationFunctionIds.ApModes, out var modes));
        Assert.Equal(AutopilotSystemsActionIds.Modes, modes.ActionId);

        Assert.True(catalog.TryResolveFunction(MfdNavigationFunctionIds.Home, out var home));
        Assert.Equal(MfdNavigationIntentKind.GoHome, home.Kind);
        Assert.True(catalog.TryResolveFunction(MfdNavigationFunctionIds.Back, out var back));
        Assert.Equal(MfdNavigationIntentKind.GoBack, back.Kind);
    }

    private static AircraftSystems CreateSystems(
        AircraftAutopilot? autopilot = null,
        AircraftRadios? radios = null) =>
        new(
            Fuel: EmptyFuel(),
            Electrical: EmptyElectrical(),
            Hydraulics: EmptyHydraulics(),
            GearBrakes: EmptyGear(),
            Autopilot: autopilot ?? EmptyAutopilot(),
            Radios: radios ?? EmptyRadios(),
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

    private static AircraftAutopilot EmptyAutopilot() =>
        new(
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
            TelemetryValue<bool>.NeverReceived());

    private static AircraftRadios EmptyRadios() =>
        new(
            TelemetryValue<double>.NeverReceived(),
            TelemetryValue<double>.NeverReceived(),
            TelemetryValue<double>.NeverReceived(),
            TelemetryValue<int>.NeverReceived(),
            TelemetryValue<string>.NeverReceived(),
            TelemetryValue<double>.NeverReceived(),
            TelemetryValue<double>.NeverReceived(),
            TelemetryValue<double>.NeverReceived(),
            TelemetryValue<double>.NeverReceived(),
            TelemetryValue<double>.NeverReceived(),
            TelemetryValue<double>.NeverReceived(),
            TelemetryValue<double>.NeverReceived(),
            TelemetryValue<int>.NeverReceived(),
            TelemetryValue<double>.NeverReceived(),
            TelemetryValue<double>.NeverReceived(),
            TelemetryValue<double>.NeverReceived(),
            TelemetryValue<double>.NeverReceived(),
            TelemetryValue<double>.NeverReceived(),
            TelemetryValue<double>.NeverReceived());

    private static AircraftFuel EmptyFuel() =>
        new(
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
            TelemetryValue<bool>.NeverReceived());

    private static AircraftElectrical EmptyElectrical() =>
        new(
            TelemetryValue<bool>.NeverReceived(),
            TelemetryValue<bool>.NeverReceived(),
            TelemetryValue<bool>.NeverReceived(),
            TelemetryValue<double>.NeverReceived(),
            TelemetryValue<double>.NeverReceived(),
            TelemetryValue<bool>.NeverReceived(),
            TelemetryValue<bool>.NeverReceived(),
            TelemetryValue<double>.NeverReceived());

    private static AircraftSystemsHydraulics EmptyHydraulics() =>
        new(
            TelemetryValue<double>.NeverReceived(),
            TelemetryValue<double>.NeverReceived(),
            TelemetryValue<double>.NeverReceived(),
            TelemetryValue<double>.NeverReceived(),
            TelemetryValue<double>.NeverReceived());

    private static AircraftGearBrakes EmptyGear() =>
        new(
            TelemetryValue<bool>.NeverReceived(),
            TelemetryValue<double>.NeverReceived(),
            TelemetryValue<double>.NeverReceived(),
            TelemetryValue<double>.NeverReceived(),
            TelemetryValue<bool>.NeverReceived(),
            TelemetryValue<bool>.NeverReceived(),
            TelemetryValue<double>.NeverReceived(),
            TelemetryValue<double>.NeverReceived());
}
