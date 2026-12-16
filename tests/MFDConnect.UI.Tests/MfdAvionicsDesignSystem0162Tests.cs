using System.Xml.Linq;
using MFDConnect.Shared;
using MFDConnect.UI.Controls.Avionics;
using MFDConnect.UI.Themes;

namespace MFDConnect.UI.Tests;

/// <summary>
/// 016.2 — Official MFD avionics design system: tokens, grid, typography, components, states, animations.
/// </summary>
public sealed class MfdAvionicsDesignSystem0162Tests
{
    [Fact]
    public void ProductInfo_Is_0_16_2()
    {
        Assert.Equal("1.0.0", ProductInfo.Version);
    }

    [Fact]
    public void AvionicsTokenKeys_RequiredKeys_ArePresentInTokensXaml()
    {
        var tokensPath = Path.Combine(FindRepoRoot(), "src", "MFDConnect.UI", "Themes", "Tokens", "MfdAvionicsTokens.xaml");
        Assert.True(File.Exists(tokensPath), $"Missing {tokensPath}");

        var document = XDocument.Load(tokensPath);
        var keys = document
            .Descendants()
            .Select(e => (string?)e.Attribute(XName.Get("Key", "http://schemas.microsoft.com/winfx/2006/xaml")))
            .Where(k => !string.IsNullOrWhiteSpace(k))
            .Select(k => k!)
            .ToHashSet(StringComparer.Ordinal);

        Assert.All(AvionicsTokenKeys.RequiredTokenKeys, key => Assert.Contains(key, keys));
    }

    [Fact]
    public void DarkTacticalTheme_MergesAvionicsTheme()
    {
        var themePath = Path.Combine(FindRepoRoot(), "src", "MFDConnect.UI", "Themes", "DarkTacticalTheme.xaml");
        var text = File.ReadAllText(themePath);
        Assert.Contains("MfdAvionicsTheme.xaml", text, StringComparison.Ordinal);
    }

    [Fact]
    public void MfdAvionicsTheme_DefinesTypographyAndChromeStyles()
    {
        var themePath = Path.Combine(FindRepoRoot(), "src", "MFDConnect.UI", "Themes", "MfdAvionicsTheme.xaml");
        var text = File.ReadAllText(themePath);
        Assert.Contains("MfdAvionicsTokens.xaml", text, StringComparison.Ordinal);
        Assert.Contains("AvionicsPrimaryValueStyle", text, StringComparison.Ordinal);
        Assert.Contains("AvionicsUnitStyle", text, StringComparison.Ordinal);
        Assert.Contains("AvionicsTitleStyle", text, StringComparison.Ordinal);
        Assert.Contains("AvionicsSubtitleStyle", text, StringComparison.Ordinal);
        Assert.Contains("AvionicsLabelStyle", text, StringComparison.Ordinal);
        Assert.Contains("AvionicsOsbStyle", text, StringComparison.Ordinal);
        Assert.Contains("AvionicsAlertStyle", text, StringComparison.Ordinal);
        Assert.Contains("AvionicsAnnotationStyle", text, StringComparison.Ordinal);
        Assert.Contains("AvionicsSecondaryValueStyle", text, StringComparison.Ordinal);
        Assert.Contains("AvionicsPanelStyle", text, StringComparison.Ordinal);
        Assert.Contains("AvionicsFrameStyle", text, StringComparison.Ordinal);
        Assert.Contains("AvionicsCautionStyle", text, StringComparison.Ordinal);
        Assert.Contains("AvionicsWarningStyle", text, StringComparison.Ordinal);
    }

    [Fact]
    public void MfdShellGrid_Matches_0161_Shell_Geometry()
    {
        Assert.Equal(768, MfdShellGrid.VisibleSize);
        Assert.Equal(28, MfdShellGrid.OsbStripTopBottom);
        Assert.Equal(56, MfdShellGrid.OsbStripLeftRight);
        Assert.Equal(9, MfdShellGrid.OsbSlotsPerEdge);
        Assert.Equal(656, MfdShellGrid.ContentWidth);
        Assert.Equal(712, MfdShellGrid.ContentHeight);
        Assert.Equal(8, MfdShellGrid.SafeInset);
        Assert.Equal(640, MfdShellGrid.ContentSafeWidth);
        Assert.Equal(8, MfdShellGrid.ColumnCount);
        Assert.Equal(73, MfdShellGrid.ColumnWidth);
        Assert.Equal(D1Geometry.VisibleWidth, MfdShellGrid.VisibleSize);
        Assert.Equal(154, MfdShellGrid.ColumnSpanWidth(2));
    }

    [Fact]
    public void AvionicsComponentsCatalog_Has_19_Components_And_XamlOnDisk()
    {
        Assert.Equal(19, AvionicsComponentsCatalog.ComponentCount);
        Assert.Equal(19, AvionicsComponentsCatalog.ControlTypeNames.Length);

        var uiRoot = Path.Combine(FindRepoRoot(), "src", "MFDConnect.UI");
        Assert.All(
            AvionicsComponentsCatalog.RelativeXamlPaths,
            relative => Assert.True(File.Exists(Path.Combine(uiRoot, relative)), $"Missing {relative}"));

        var asm = typeof(AvionicsPanelView).Assembly;
        Assert.All(
            AvionicsComponentsCatalog.ControlTypeNames,
            name => Assert.NotNull(asm.GetType(name)));
    }

    [Fact]
    public void AvionicsVisualStates_Map_To_Official_Tokens()
    {
        Assert.Equal("NORMAL", AvionicsStateSemantics.ToDisplayLabel(AvionicsVisualState.Normal));
        Assert.Equal("ACTIVE", AvionicsStateSemantics.ToDisplayLabel(AvionicsVisualState.Active));
        Assert.Equal("SELECTED", AvionicsStateSemantics.ToDisplayLabel(AvionicsVisualState.Selected));
        Assert.Equal("FOCUS", AvionicsStateSemantics.ToDisplayLabel(AvionicsVisualState.Focus));
        Assert.Equal("DISABLED", AvionicsStateSemantics.ToDisplayLabel(AvionicsVisualState.Disabled));
        Assert.Equal("UNAVAILABLE", AvionicsStateSemantics.ToDisplayLabel(AvionicsVisualState.Unavailable));
        Assert.Equal("CAUTION", AvionicsStateSemantics.ToDisplayLabel(AvionicsVisualState.Caution));
        Assert.Equal("WARNING", AvionicsStateSemantics.ToDisplayLabel(AvionicsVisualState.Warning));
        Assert.Equal("FAULT", AvionicsStateSemantics.ToDisplayLabel(AvionicsVisualState.Fault));
        Assert.Equal("OFFLINE", AvionicsStateSemantics.ToDisplayLabel(AvionicsVisualState.Offline));

        Assert.Equal(AvionicsTokenKeys.NormalBrush, AvionicsStateSemantics.ToAccentBrushKey(AvionicsVisualState.Active));
        Assert.Equal(AvionicsTokenKeys.SelectedBrush, AvionicsStateSemantics.ToAccentBrushKey(AvionicsVisualState.Selected));
        Assert.Equal(AvionicsTokenKeys.FocusBrush, AvionicsStateSemantics.ToAccentBrushKey(AvionicsVisualState.Focus));
        Assert.Equal(AvionicsTokenKeys.CautionBrush, AvionicsStateSemantics.ToAccentBrushKey(AvionicsVisualState.Caution));
        Assert.Equal(AvionicsTokenKeys.WarningBrush, AvionicsStateSemantics.ToAccentBrushKey(AvionicsVisualState.Warning));
        Assert.Equal(AvionicsTokenKeys.FaultBrush, AvionicsStateSemantics.ToAccentBrushKey(AvionicsVisualState.Fault));
        Assert.Equal(AvionicsTokenKeys.OfflineBrush, AvionicsStateSemantics.ToAccentBrushKey(AvionicsVisualState.Offline));
        Assert.Equal(AvionicsTokenKeys.SelectedBrush, AvionicsStateSemantics.ToAccentBrushKey(AvionicsVisualState.Selected));
        Assert.True(AvionicsStateSemantics.IsDegraded(AvionicsVisualState.Caution));
        Assert.False(AvionicsStateSemantics.IsDegraded(AvionicsVisualState.Normal));
    }

    [Fact]
    public void AvionicsAnimationDurations_Are_Useful_Only()
    {
        Assert.Equal(120, AvionicsAnimationDurations.ToMilliseconds(AvionicsAnimationDurations.ColorTransition));
        Assert.Equal(180, AvionicsAnimationDurations.ToMilliseconds(AvionicsAnimationDurations.GaugeVariation));
        Assert.Equal(200, AvionicsAnimationDurations.ToMilliseconds(AvionicsAnimationDurations.NeedleMotion));
        Assert.Equal(100, AvionicsAnimationDurations.ToMilliseconds(AvionicsAnimationDurations.AppearDisappear));
        Assert.Equal(150, AvionicsAnimationDurations.ToMilliseconds(AvionicsAnimationDurations.StateChange));
        Assert.Equal(120, AvionicsAnimationDurations.ToMilliseconds(AvionicsAnimationDurations.Fade));
    }

    [Fact]
    public void FunctionalPalette_Includes_Real_Cyan_And_Magenta()
    {
        var tokens = File.ReadAllText(Path.Combine(
            FindRepoRoot(), "src", "MFDConnect.UI", "Themes", "Tokens", "MfdAvionicsTokens.xaml"));
        Assert.Contains("AvionicsNavColor", tokens, StringComparison.Ordinal);
        Assert.Contains("#FF3DB8C9", tokens, StringComparison.Ordinal);
        Assert.Contains("AvionicsMagentaColor", tokens, StringComparison.Ordinal);
        Assert.Contains("#FFD45BA8", tokens, StringComparison.Ordinal);
        Assert.DoesNotContain("no cyan", tokens, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Controls_Avionics_DoNotReference_ForbiddenNamespaces()
    {
        var root = Path.Combine(FindRepoRoot(), "src", "MFDConnect.UI", "Controls", "Avionics");
        foreach (var file in Directory.EnumerateFiles(root, "*.cs", SearchOption.AllDirectories))
        {
            var text = File.ReadAllText(file);
            Assert.DoesNotContain("MFDConnect.Core", text, StringComparison.Ordinal);
            Assert.DoesNotContain("MFDConnect.Hardware", text, StringComparison.Ordinal);
            Assert.DoesNotContain("MFDConnect.Integrations", text, StringComparison.Ordinal);
            Assert.DoesNotContain("Microsoft.FlightSimulator", text, StringComparison.Ordinal);
        }
    }

    [Fact]
    public void Documentation_Tracks_Avionics_Design_System()
    {
        var root = FindRepoRoot();
        Assert.True(File.Exists(Path.Combine(root, "docs", "Doctrine", "avionics-design-system.md")));
        var doc = File.ReadAllText(Path.Combine(root, "docs", "README.md"));
        Assert.Contains("1.0.0", doc, StringComparison.Ordinal);
        Assert.Contains("Doctrine/avionics-design-system.md", doc, StringComparison.Ordinal);
        Assert.Contains("separate avionics and launcher tokens", doc, StringComparison.Ordinal);
        Assert.Contains("1.0.0", File.ReadAllText(Path.Combine(root, "README.md")), StringComparison.Ordinal);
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

        throw new InvalidOperationException("Repository root not found.");
    }
}
