using System.Xml.Linq;
using MFDConnect.Shared;
using MFDConnect.Shared.Models.Mfd;
using MFDConnect.UI.Navigation;

namespace MFDConnect.UI.Tests;

/// <summary>016.3A — black background, chrome-free HUD, no parasitic OSB labels.</summary>
public sealed class HudCorrection0163AUiTests
{
    [Fact]
    public void ProductInfo_Is_0_16_3_2()
    {
        Assert.Equal("2.0.0", ProductInfo.Version);
    }

    [Fact]
    public void AvionicsBackground_IsPureBlack()
    {
        var tokensPath = Path.Combine(FindRepoRoot(), "src", "MFDConnect.UI", "Themes", "Tokens", "MfdAvionicsTokens.xaml");
        var doc = XDocument.Load(tokensPath);
        var color = doc.Descendants()
            .First(e => (string?)e.Attribute(XName.Get("Key", "http://schemas.microsoft.com/winfx/2006/xaml")) == "AvionicsBackgroundColor")
            .Value;
        Assert.Contains("000000", color, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void MfdViewport_IsPureBlack()
    {
        var tokensPath = Path.Combine(FindRepoRoot(), "src", "MFDConnect.UI", "Themes", "Tokens", "DarkTacticalTokens.xaml");
        var text = File.ReadAllText(tokensPath);
        Assert.Contains("MfdViewportColor\">#FF000000", text, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("MfdHiddenAreaColor\">#FF000000", text, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void HudPage_And_Symbology_UseBlackBackground()
    {
        var root = FindRepoRoot();
        var hudPage = File.ReadAllText(Path.Combine(root, "src", "MFDConnect.UI", "Views", "Mfd", "Pages", "HudPage.xaml"));
        Assert.Contains("Background=\"Black\"", hudPage, StringComparison.Ordinal);
        Assert.DoesNotContain("HOME", hudPage, StringComparison.Ordinal);
        Assert.DoesNotContain("BACK", hudPage, StringComparison.Ordinal);
        Assert.DoesNotContain("REFRESH", hudPage, StringComparison.Ordinal);

        var view = File.ReadAllText(Path.Combine(root, "src", "MFDConnect.UI", "Controls", "Hud", "HudSymbologyView.xaml"));
        Assert.Contains("Background=\"Black\"", view, StringComparison.Ordinal);
    }

    [Fact]
    public void Workspace_SuppressesOsbLabels_OnHud()
    {
        var cs = File.ReadAllText(Path.Combine(FindRepoRoot(), "src", "MFDConnect.UI", "Views", "Mfd", "MfdWorkspaceView.xaml.cs"));
        Assert.Contains("SetFullBleedContent(true)", cs, StringComparison.Ordinal);
        Assert.Contains("MfdPageKey.Hud", cs, StringComparison.Ordinal);
        Assert.Contains("ClearOsbSurface", cs, StringComparison.Ordinal);
    }

    [Fact]
    public void BorderlessPresenter_RemovesTitleBar()
    {
        var cs = File.ReadAllText(Path.Combine(
            FindRepoRoot(), "src", "MFDConnect.Launcher", "Runtime", "WinUiMfdRuntimeInstanceFactory.cs"));
        Assert.Contains("ConfigureBorderlessPresenter", cs, StringComparison.Ordinal);
        Assert.Contains("SetBorderAndTitleBar(hasBorder: false, hasTitleBar: false)", cs, StringComparison.Ordinal);
        Assert.Contains("ExtendsContentIntoTitleBar = true", cs, StringComparison.Ordinal);
    }

    [Fact]
    public void Shell_FullBleedApi_Exists()
    {
        Assert.NotNull(typeof(MFDConnect.UI.Views.Mfd.Shell.MfdShellFrameView).GetMethod("SetFullBleedContent"));
    }

    [Fact]
    public void AttitudeConventions_UsedByHudView()
    {
        var cs = File.ReadAllText(Path.Combine(
            FindRepoRoot(), "src", "MFDConnect.UI", "Controls", "Hud", "HudSymbologyView.xaml.cs"));
        Assert.Contains("HudAttitudeConventions", cs, StringComparison.Ordinal);
        Assert.Contains("HorizonOffsetY", cs, StringComparison.Ordinal);
        Assert.Contains("AttitudeRotateDegrees", cs, StringComparison.Ordinal);
    }

    [Fact]
    public void GlobalHome_IsHome()
    {
        Assert.Equal(MfdPageKey.Home, MfdContextualNavigationRules.GlobalHomePage);
        Assert.Contains(MfdPageCatalog.Phase1, d => d.Key == MfdPageKey.Home);
    }

    [Fact]
    public void Doctrine_Documents_0163A()
    {
        var path = Path.Combine(FindRepoRoot(), "docs", "Doctrine", "hud.md");
        var text = File.ReadAllText(path);
        Assert.Contains("full-bleed", text, StringComparison.Ordinal);
        Assert.Contains("000000", text, StringComparison.Ordinal);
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
