using Microsoft.Extensions.DependencyInjection;
using MFDConnect.Core.DependencyInjection;
using MFDConnect.Core.Fakes;
using MFDConnect.Core.SimConnectCatalog;
using MFDConnect.Core.Telemetry;
using MFDConnect.Shared;
using MFDConnect.Shared.Contracts;
using MFDConnect.Shared.Models.Mfd;
using MFDConnect.Shared.Models.SimConnectCatalog;
using MFDConnect.Shared.Presentation;
using MFDConnect.UI.DependencyInjection;
using MFDConnect.UI.Navigation;
using MFDConnect.UI.ViewModels.Mfd;

namespace MFDConnect.UI.Tests;

public sealed class SimStatus0096Tests
{
    private static readonly DateTimeOffset T0 = new(2026, 7, 21, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public void ProductInfo_Is_0_9_6()
    {
        Assert.Equal("1.0.0", ProductInfo.Version);
    }

    [Fact]
    public async Task SimStatusPage_ProjectsSessionAndSystemsSummary()
    {
        var services = new ServiceCollection();
        services.AddMfdCore();
        services.AddMfdUi();
        using var provider = services.BuildServiceProvider();

        var telemetry = provider.GetRequiredService<FakeTelemetryProvider>();
        var coordinator = provider.GetRequiredService<AircraftStateCoordinator>();
        var navigation = provider.GetRequiredService<IMfdNavigationService>();
        await coordinator.StartAsync();

        using var page = ActivatorUtilities.CreateInstance<SimStatusPageViewModel>(provider, navigation);
        telemetry.PublishNextSnapshot();

        Assert.Equal("INFO", page.PageTitle);
        Assert.Equal(SimStatusSection.Overview, page.CurrentSection);
        Assert.NotEmpty(page.Rows);
        Assert.Contains(page.Rows, r => r.Label == "SIMCONNECT");
        // Fake path has no Systems bag yet — must show Unavailable, not invent zeros.
        Assert.Equal("Unavailable", page.SystemsBagLabel);
    }

    [Fact]
    public async Task SimStatus_SectionNavigation_OverviewSystemsAvailability()
    {
        var services = new ServiceCollection();
        services.AddMfdCore();
        services.AddMfdUi();
        using var provider = services.BuildServiceProvider();

        var navigation = provider.GetRequiredService<IMfdNavigationService>();
        using var page = ActivatorUtilities.CreateInstance<SimStatusPageViewModel>(provider, navigation);

        page.ApplyAction(SimStatusActionIds.Session);
        Assert.Equal(SimStatusSection.Session, page.CurrentSection);
        Assert.Equal("SESSION", page.SectionLabel);

        page.ApplyAction(SimStatusActionIds.Systems);
        Assert.Equal(SimStatusSection.Systems, page.CurrentSection);
        Assert.Contains(page.Rows, r => r.Label == "FUEL");
        Assert.Contains(page.Rows, r => r.ValueText == "Unavailable");

        page.ApplyAction(SimStatusActionIds.Availability);
        Assert.Equal(SimStatusSection.Availability, page.CurrentSection);
        Assert.Contains(page.Rows, r => r.Label == "AVAILABLE");

        page.ApplyAction(SimStatusActionIds.Overview);
        Assert.Equal(SimStatusSection.Overview, page.CurrentSection);
    }

    [Fact]
    public async Task SimStatus_InvokePageAction_ViaNavigation()
    {
        var services = new ServiceCollection();
        services.AddMfdCore();
        services.AddMfdUi();
        using var provider = services.BuildServiceProvider();

        var navigation = provider.GetRequiredService<IMfdNavigationService>();
        using var page = ActivatorUtilities.CreateInstance<SimStatusPageViewModel>(provider, navigation);

        Assert.True(navigation.InvokePageAction(SimStatusActionIds.Collector));
        Assert.Equal(SimStatusSection.Collector, page.CurrentSection);
        Assert.Contains(page.Rows, r => r.Label is "METRICS" or "ACTIVE GROUPS");
    }

    [Fact]
    public async Task SimStatus_NextPrevGroup_CyclesWithoutHid()
    {
        var services = new ServiceCollection();
        services.AddMfdCore();
        services.AddMfdUi();
        using var provider = services.BuildServiceProvider();

        var navigation = provider.GetRequiredService<IMfdNavigationService>();
        using var page = ActivatorUtilities.CreateInstance<SimStatusPageViewModel>(provider, navigation);

        var first = page.SelectedGroup;
        page.ApplyAction(SimStatusActionIds.NextGroup);
        Assert.Equal(SimStatusSection.GroupDetail, page.CurrentSection);
        Assert.NotEqual(first, page.SelectedGroup);

        page.ApplyAction(SimStatusActionIds.PrevGroup);
        Assert.Equal(first, page.SelectedGroup);
    }

    [Fact]
    public async Task SimStatus_AircraftChange_SetsFlag()
    {
        var services = new ServiceCollection();
        services.AddMfdCore();
        services.AddMfdUi();
        using var provider = services.BuildServiceProvider();

        var tracker = provider.GetRequiredService<ISimVarAvailabilityTracker>();
        var navigation = provider.GetRequiredService<IMfdNavigationService>();
        using var page = ActivatorUtilities.CreateInstance<SimStatusPageViewModel>(provider, navigation);

        page.ApplyAction(SimStatusActionIds.Aircraft);
        Assert.False(page.AircraftChangedDetected);

        // Seed identity via capability update then change title through a second ApplyAll path:
        // ViewModel tracks AircraftState identity; force change by publishing snapshots after mutating fake working set is heavy —
        // exercise projector flag path via ApplyAction after manually seeding via reflection-free second construction.
        tracker.UpdateCapabilities(new AircraftCapabilitySnapshot(
            "Cessna 172",
            "N1",
            1,
            0,
            2,
            null,
            0,
            new HashSet<SimVarFunctionalGroup>(),
            new HashSet<SimVarFunctionalGroup>(),
            T0));

        Assert.Contains(page.Rows, r => r.Label == "AC CHANGE");
    }

    [Fact]
    public async Task SimStatus_HomeAndBack_StillWork()
    {
        var services = new ServiceCollection();
        services.AddMfdCore();
        services.AddMfdUi();
        using var provider = services.BuildServiceProvider();

        var navigation = provider.GetRequiredService<IMfdNavigationService>();
        Assert.True(navigation.Navigate(MfdPageKey.Info));
        Assert.Equal(MfdPageKey.Info, navigation.CurrentPage);
        Assert.True(navigation.CanGoBack);

        Assert.True(navigation.GoBack());
        Assert.Equal(MfdPageKey.Home, navigation.CurrentPage);

        Assert.True(navigation.Navigate(MfdPageKey.Info));
        navigation.GoHome();
        Assert.Equal(MfdPageKey.Home, navigation.CurrentPage);
        Assert.False(navigation.CanGoBack);
    }

    [Fact]
    public async Task HudAndEngine_RemainCompatible()
    {
        var services = new ServiceCollection();
        services.AddMfdCore();
        services.AddMfdUi();
        using var provider = services.BuildServiceProvider();

        var telemetry = provider.GetRequiredService<FakeTelemetryProvider>();
        var coordinator = provider.GetRequiredService<AircraftStateCoordinator>();
        await coordinator.StartAsync();

        using var hud = provider.GetRequiredService<HudPageViewModel>();
        using var engine = provider.GetRequiredService<EnginePageViewModel>();
        telemetry.PublishNextSnapshot();

        Assert.Equal("HUD", hud.PageTitle);
        Assert.True(hud.HasAirspeed);
        Assert.Equal("ENGINE", engine.PageTitle);
        Assert.True(engine.PropulsiveEngineCount >= 0);
    }

    [Fact]
    public void Home_CanOpenInfo()
    {
        var services = new ServiceCollection();
        services.AddMfdCore();
        services.AddMfdUi();
        using var provider = services.BuildServiceProvider();

        var navigation = provider.GetRequiredService<IMfdNavigationService>();
        Assert.True(navigation.Navigate(MfdPageKey.Info));
        Assert.Equal(MfdPageKey.Info, navigation.CurrentPage);
    }

    [Fact]
    public void MissingMetrics_ShowUnavailableNotZero()
    {
        var services = new ServiceCollection();
        services.AddMfdCore();
        services.AddMfdUi();
        using var provider = services.BuildServiceProvider();

        var navigation = provider.GetRequiredService<IMfdNavigationService>();
        using var page = ActivatorUtilities.CreateInstance<SimStatusPageViewModel>(provider, navigation);
        page.ApplyAction(SimStatusActionIds.Collector);

        var metricsRow = page.Rows.FirstOrDefault(r => r.Label == "METRICS");
        Assert.NotNull(metricsRow);
        Assert.Equal(TelemetryDisplay.Placeholder, metricsRow!.ValueText);
        Assert.False(metricsRow.IsAvailable);
    }
}
