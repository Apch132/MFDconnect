using Microsoft.Extensions.DependencyInjection;
using MFDConnect.Core.DependencyInjection;
using MFDConnect.Core.Fakes;
using MFDConnect.Shared.Contracts;
using MFDConnect.Shared.Models.Configuration;
using MFDConnect.Shared.Models.Session;
using MFDConnect.UI.DependencyInjection;
using MFDConnect.UI.ViewModels.Launcher;

namespace MFDConnect.UI.Tests;

/// <summary>008.6F — Footer / Home / Diagnostics share one runtime snapshot.</summary>
public sealed class RuntimeStateUi0086FTests
{
    [Fact]
    public async Task Footer_Home_Diagnostics_ShareSnapshot()
    {
        using var provider = BuildProvider();
        var authority = provider.GetRequiredService<IRuntimeStateAuthority>();
        var telemetry = provider.GetRequiredService<FakeTelemetryProvider>();
        var launcher = provider.GetRequiredService<LauncherViewModel>();
        var home = provider.GetRequiredService<HomePageViewModel>();
        var diagnostics = provider.GetRequiredService<DiagnosticsPageViewModel>();

        await telemetry.StartAsync(CancellationToken.None);
        // Force refresh path used by authority subscribers.
        _ = provider.GetRequiredService<MFDConnect.Core.Session.RuntimeStateAuthority>().Refresh();

        var snap = authority.Current;
        Assert.Equal(
            ProductChromeLabels.FormatSimulatorStatus(snap.ConnectionState, snap.ConnectionStatusLabel),
            launcher.ConnectionStatusLabel);
        Assert.Equal(
            ProductChromeLabels.FormatSimulatorStatus(snap.ConnectionState, snap.ConnectionStatusLabel),
            home.ConnectionStatus);
        Assert.Equal(
            ProductChromeLabels.FormatSimulatorStatus(snap.ConnectionState, snap.ConnectionStatusLabel),
            diagnostics.ConnectionStatus);
        Assert.Equal(
            ProductChromeLabels.FormatSessionStatus(snap.SessionState, snap.SessionStatusLabel),
            launcher.SessionStatusLabel);
        Assert.Equal(
            ProductChromeLabels.FormatSessionStatus(snap.SessionState, snap.SessionStatusLabel),
            home.SessionStatus);
        Assert.Equal(
            ProductChromeLabels.FormatSessionStatus(snap.SessionState, snap.SessionStatusLabel),
            diagnostics.SessionStateLabel);
    }

    [Fact]
    public void DisplaysPage_CanSetDisplayMode()
    {
        using var provider = BuildProvider();
        var displays = provider.GetRequiredService<DisplaysPageViewModel>();
        var config = provider.GetRequiredService<ILauncherConfigurationService>();

        displays.SelectedDisplayMode = nameof(MfdDisplayMode.DesktopFallback);
        displays.ApplyDisplayModeCommand.Execute(null);

        Assert.Equal(MfdDisplayMode.DesktopFallback, config.Current.Instances.Single().DisplayMode);
        Assert.Contains("DesktopFallback", displays.StatusMessage, StringComparison.Ordinal);
    }

    private static ServiceProvider BuildProvider()
    {
        var services = new ServiceCollection();
        services.AddMfdCore();
        services.AddMfdUi();
        return services.BuildServiceProvider();
    }
}
