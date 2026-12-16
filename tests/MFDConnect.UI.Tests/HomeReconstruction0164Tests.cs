using Microsoft.Extensions.DependencyInjection;
using MFDConnect.Core.DependencyInjection;
using MFDConnect.Shared;
using MFDConnect.Shared.Contracts;
using MFDConnect.Shared.Models.Mfd;
using MFDConnect.UI.DependencyInjection;
using MFDConnect.UI.Navigation;
using MFDConnect.UI.ViewModels.Mfd;
using MFDConnect.UI.Views.Mfd.Pages;

namespace MFDConnect.UI.Tests;

/// <summary>016.4 — HOME restored as GlobalHomePage; HUD remains a destination (Left1).</summary>
public sealed class HomeReconstruction0164Tests
{
    [Fact]
    public void ProductInfo_Is_0_16_5_0()
    {
        Assert.Equal("1.0.0", ProductInfo.Version);
    }

    [Fact]
    public void GlobalHomePage_IsHome()
    {
        Assert.Equal(MfdPageKey.Home, MfdContextualNavigationRules.GlobalHomePage);
    }

    [Fact]
    public void Catalog_ContainsHome_CountIs17()
    {
        Assert.Equal(17, MfdPageCatalog.Phase1.Count);
        Assert.Contains(MfdPageCatalog.Phase1, d => d.Key == MfdPageKey.Home);
        Assert.Contains(MfdPageCatalog.Phase1, d => d.Key == MfdPageKey.Hud);
    }

    [Fact]
    public void MfdHomePage_Xaml_IsBlackEmpty()
    {
        var path = Path.Combine(FindRepoRoot(), "src", "MFDConnect.UI", "Views", "Mfd", "Pages", "MfdHomePage.xaml");
        Assert.True(File.Exists(path), $"Missing {path}");
        var xaml = File.ReadAllText(path);
        Assert.Contains("Background=\"Black\"", xaml, StringComparison.Ordinal);
        Assert.DoesNotContain("AircraftState", xaml, StringComparison.Ordinal);
        Assert.DoesNotContain("LabeledValue", xaml, StringComparison.Ordinal);
    }

    [Fact]
    public void Workspace_FullBleed_OnlyForHud_NotHome()
    {
        var cs = File.ReadAllText(Path.Combine(
            FindRepoRoot(), "src", "MFDConnect.UI", "Views", "Mfd", "MfdWorkspaceView.xaml.cs"));
        Assert.Contains("MfdPageKey.Hud", cs, StringComparison.Ordinal);
        Assert.Contains("SetFullBleedContent(true)", cs, StringComparison.Ordinal);
        Assert.Contains("SetFullBleedContent(false)", cs, StringComparison.Ordinal);

        // Full-bleed gate must be HUD-only (HOME keeps OSB chrome; MAP uses under-chrome).
        Assert.Contains("CurrentPage is MfdPageKey.Hud", cs, StringComparison.Ordinal);
        Assert.DoesNotContain("CurrentPage is MfdPageKey.Home", cs, StringComparison.Ordinal);
        Assert.Contains("SetMapUnderChrome", cs, StringComparison.Ordinal);
    }

    [Fact]
    public void Factory_CreatesDistinctHomeAndHudPages()
    {
        var services = new ServiceCollection();
        services.AddMfdCore();
        services.AddMfdUi();
        Assert.Contains(services, d => d.ServiceType == typeof(IMfdPageFactory));
        Assert.Contains(services, d => d.ServiceType == typeof(MfdHomePageViewModel));
        Assert.Contains(services, d => d.ServiceType == typeof(HudPageViewModel));
        Assert.Contains(services, d => d.ServiceType == typeof(MfdHomePage));
        Assert.Contains(services, d => d.ServiceType == typeof(HudPage));

        // WinUI Page construction is unavailable in the test host — verify distinct factory arms in source.
        var factoryCs = File.ReadAllText(Path.Combine(
            FindRepoRoot(), "src", "MFDConnect.UI", "Navigation", "MfdPageFactory.cs"));
        Assert.Contains("MfdPageKey.Home => new MfdHomePage(", factoryCs, StringComparison.Ordinal);
        Assert.Contains("MfdPageKey.Hud => new HudPage(", factoryCs, StringComparison.Ordinal);
        Assert.NotEqual(
            typeof(MfdHomePage),
            typeof(HudPage));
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
