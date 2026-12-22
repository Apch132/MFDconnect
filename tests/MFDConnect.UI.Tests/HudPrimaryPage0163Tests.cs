using MFDConnect.Shared;
using MFDConnect.Shared.Models.Mfd;
using MFDConnect.UI.Navigation;

namespace MFDConnect.UI.Tests;

/// <summary>HUD page with HOME navigation root and SimConnect-driven symbology.</summary>
public sealed class HudPrimaryPage0163Tests
{
    [Fact]
    public void ProductInfo_Is_0_16_3()
    {
        Assert.Equal("2.0.0", ProductInfo.Version);
    }

    [Fact]
    public void Catalog_IncludesHome_RootIsHome()
    {
        Assert.Contains(MfdPageCatalog.Phase1, d => d.Key == MfdPageKey.Home);
        Assert.Contains(MfdPageCatalog.Phase1, d => d.Key == MfdPageKey.Hud);
        Assert.Equal(MfdPageKey.Home, MfdContextualNavigationRules.GlobalHomePage);
        Assert.Equal(17, MfdPageCatalog.Phase1.Count);
    }

    [Fact]
    public void DoctrineHudDocument_Exists()
    {
        var path = Path.Combine(FindRepoRoot(), "docs", "Doctrine", "hud.md");
        Assert.True(File.Exists(path), $"Missing {path}");
        var text = File.ReadAllText(path);
        Assert.Contains("SimConnect", text, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("aircraft-agnostic", text, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("HOME remains the navigation root", text, StringComparison.Ordinal);
    }

    [Fact]
    public void HudSymbologyView_SourceExists()
    {
        var path = Path.Combine(FindRepoRoot(), "src", "MFDConnect.UI", "Controls", "Hud", "HudSymbologyView.xaml.cs");
        Assert.True(File.Exists(path));
        var text = File.ReadAllText(path);
        Assert.Contains("HudSymbologyModel", text, StringComparison.Ordinal);
        Assert.Contains("HasFlightPathMarker", text, StringComparison.Ordinal);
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
