using Microsoft.Extensions.DependencyInjection;
using MFDConnect.Core.Aircraft;
using MFDConnect.Core.DependencyInjection;
using MFDConnect.Core.Fakes;
using MFDConnect.Core.Telemetry;
using MFDConnect.Shared;
using MFDConnect.Shared.Models.Mfd;
using MFDConnect.Shared.Models.Telemetry;
using MFDConnect.UI.DependencyInjection;
using MFDConnect.UI.ViewModels.Mfd;

namespace MFDConnect.UI.Tests;

/// <summary>016.3C — display decoupled from telemetry cadence + new SimConnect-driven readouts.</summary>
public sealed class HudDataFluidity0163CUiTests
{
    [Fact]
    public void ProductInfo_Is_0_16_3_3()
    {
        Assert.Equal("2.0.0", ProductInfo.Version);
    }

    [Fact]
    public async Task LiveDisplay_DoesNotSnap_InterpolatorDrivesDisplay()
    {
        var (provider, telemetry, hud) = await BuildAsync();
        using (provider)
        using (hud)
        {
            hud.BeginLiveDisplay();
            var frozen = hud.Symbology;

            // While live, telemetry samples only set the target — they must NOT reassign (snap) the
            // displayed model. The reference stays frozen until the render loop advances it.
            telemetry.PublishNextSnapshot();
            telemetry.PublishNextSnapshot();
            Assert.Same(frozen, hud.Symbology);

            // The 60 Hz loop is what drives the display.
            for (var i = 0; i < 200; i++)
            {
                hud.AdvanceDisplay(0.05);
            }

            Assert.True(hud.Symbology.HasIas);
        }
    }

    [Fact]
    public async Task Headless_PublishesImmediately()
    {
        var (provider, telemetry, hud) = await BuildAsync();
        using (provider)
        using (hud)
        {
            telemetry.PublishNextSnapshot();

            // No live display driving frames → immediate snap so headless / tests still see data.
            Assert.True(hud.Symbology.HasIas);
        }
    }

    [Fact]
    public async Task Projects_Times_And_Position_FromSimConnect()
    {
        var (provider, telemetry, hud) = await BuildAsync();
        using (provider)
        using (hud)
        {
            hud.BeginLiveDisplay();
            telemetry.PublishNextSnapshot();
            for (var i = 0; i < 60; i++)
            {
                hud.AdvanceDisplay(0.05);
            }

            var s = hud.Symbology;
            Assert.True(s.HasZuluTime);
            Assert.True(s.HasLocalTime);
            Assert.True(s.HasPosition);
        }
    }

    [Fact]
    public async Task DisplayedInvertedRollRemainsContinuousWithFlirOffWhotAndBhot()
    {
        var (provider, telemetry, hud) = await BuildAsync(new FakeTelemetryOptions { AutoPublishSnapshots = false });
        using (provider)
        using (hud)
        {
            Assert.NotNull(telemetry.PublishNextSnapshot());
            var store = provider.GetRequiredService<AircraftStateService>().Store;
            var seed = store.Current;
            Assert.NotNull(seed);
            long sequence = seed.Metadata.Sequence;
            void Publish(double bank) => Assert.True(store.Publish(seed with
            {
                Metadata = seed.Metadata with { Sequence = ++sequence },
                Attitude = seed.Attitude with { BankDegrees = TelemetryValue<double>.Current(bank, DateTimeOffset.UtcNow) }
            }));

            Publish(179.7);
            hud.BeginLiveDisplay();
            foreach (var mode in new[] { HudFlirMode.Off, HudFlirMode.WhiteHot, HudFlirMode.BlackHot, HudFlirMode.Off })
            {
                if (hud.Flir != mode) Assert.True(hud.TryInvoke(HudActionIds.Flir));
                Assert.Equal(mode, hud.Flir);
                foreach (double bank in new[] { -179.7, 179.7, -179.8, 179.8 })
                {
                    Publish(bank);
                    for (int frame = 0; frame < 12; frame++)
                    {
                        hud.AdvanceDisplay(1d / 60);
                        Assert.True(hud.Symbology.HasAttitude);
                        Assert.InRange(Math.Abs(Math.IEEERemainder(hud.Symbology.BankDegrees - 180, 360)), 0, .31);
                    }
                }
            }
        }
    }

    [Fact]
    public void ViewModel_SuppressesSnap_WhenLive()
    {
        var vm = File.ReadAllText(Path.Combine(
            FindRepoRoot(), "src", "MFDConnect.UI", "ViewModels", "Mfd", "HudPageViewModel.cs"));
        Assert.Contains("BeginLiveDisplay", vm, StringComparison.Ordinal);
        Assert.Contains("_liveDisplay", vm, StringComparison.Ordinal);
        Assert.Contains("!_liveDisplay", vm, StringComparison.Ordinal);
    }

    [Fact]
    public void View_RendersNewReadouts()
    {
        var cs = File.ReadAllText(Path.Combine(
            FindRepoRoot(), "src", "MFDConnect.UI", "Controls", "Hud", "HudSymbologyView.xaml.cs"));
        Assert.Contains("SYS ", cs, StringComparison.Ordinal);
        Assert.Contains("LAT ", cs, StringComparison.Ordinal);
        Assert.Contains("LON ", cs, StringComparison.Ordinal);
        Assert.Contains("°F", cs, StringComparison.Ordinal);
        Assert.Contains("_windArrow", cs, StringComparison.Ordinal);
    }

    private static async Task<(ServiceProvider Provider, FakeTelemetryProvider Telemetry, HudPageViewModel Hud)> BuildAsync(
        FakeTelemetryOptions? options = null)
    {
        var services = new ServiceCollection();
        services.AddMfdCore();
        services.AddMfdUi();
        if (options is not null) services.AddSingleton(options);
        var provider = services.BuildServiceProvider();

        var telemetry = provider.GetRequiredService<FakeTelemetryProvider>();
        var coordinator = provider.GetRequiredService<AircraftStateCoordinator>();
        await coordinator.StartAsync();

        var hud = provider.GetRequiredService<HudPageViewModel>();
        return (provider, telemetry, hud);
    }

    private static string FindRepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null)
        {
            if (File.Exists(Path.Combine(dir.FullName, "src", "MFDConnect.sln")))
            {
                return dir.FullName;
            }

            dir = dir.Parent;
        }

        throw new InvalidOperationException("Repo root not found.");
    }
}
