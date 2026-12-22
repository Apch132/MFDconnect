using Microsoft.Extensions.DependencyInjection;
using MFDConnect.Core.DependencyInjection;
using MFDConnect.Shared;
using MFDConnect.Shared.Models.Display;
using MFDConnect.UI.DependencyInjection;
using MFDConnect.UI.ViewModels.Launcher;

namespace MFDConnect.UI.Tests;

/// <summary>
/// 015.8 — navigation clarity and information hierarchy (UX only).
/// </summary>
public sealed class LauncherUxRefinement0158Tests
{
    private static readonly string[] ProductPages =
    [
        "HomePage.xaml",
        "DisplaysPage.xaml",
        "HardwarePage.xaml",
        "DiagnosticsPage.xaml",
        "MfdLayoutPage.xaml",
    ];

    [Fact]
    public void ProductInfo_Is_0_15_9()
    {
        Assert.Equal("2.0.0", ProductInfo.Version);
    }

    [Fact]
    public void Nav_Selected_State_Uses_Selection_Bar_And_Distinct_Hover()
    {
        var themePath = Path.Combine(FindRepoRoot(), "src", "MFDConnect.UI", "Themes", "DarkTacticalTheme.xaml");
        var tokensPath = Path.Combine(FindRepoRoot(), "src", "MFDConnect.UI", "Themes", "Tokens", "DarkTacticalTokens.xaml");
        var theme = File.ReadAllText(themePath);
        var tokens = File.ReadAllText(tokensPath);

        Assert.Contains("HoverChrome", theme, StringComparison.Ordinal);
        Assert.Contains("LauncherSelectionPipeWidth\">3<", tokens, StringComparison.Ordinal);
        Assert.Contains("Segoe Fluent Icons", theme, StringComparison.Ordinal);

        var navItem = ExtractStyle(theme, "LauncherNavItemStyle");
        Assert.Contains("HoverChrome", navItem, StringComparison.Ordinal);
        Assert.Contains("Selected", navItem, StringComparison.Ordinal);
        Assert.Contains("Unselected", navItem, StringComparison.Ordinal);

        var shellPath = Path.Combine(FindRepoRoot(), "src", "MFDConnect.UI", "Views", "Launcher", "LauncherView.xaml");
        var shell = File.ReadAllText(shellPath);
        Assert.Contains("WorkspaceFrame", shell, StringComparison.Ordinal);
        var code = File.ReadAllText(shellPath + ".cs");
        Assert.Contains("Highlight()", code, StringComparison.Ordinal);
        // All three presentations delegate active-state and hover rendering to shared controls.
        Assert.Contains("Equipment.Select(key, active, Tablet || Classic, Classic)", code, StringComparison.Ordinal);
        var equipment = File.ReadAllText(Path.Combine(Path.GetDirectoryName(shellPath)!, "Equipment.cs"));
        Assert.Contains("face.BorderThickness = !active", equipment, StringComparison.Ordinal);
        Assert.Contains("face.BorderBrush = accent", equipment, StringComparison.Ordinal);
        Assert.Contains("button.PointerEntered", equipment, StringComparison.Ordinal);
        Assert.Contains("face.Opacity = .80", equipment, StringComparison.Ordinal);
        Assert.Contains("face.Opacity = 1", equipment, StringComparison.Ordinal);
    }

    [Fact]
    public void Nav_Glyphs_Are_Fluent_Icons_Not_Letter_Placeholders()
    {
        using var services = new ServiceCollection()
            .AddMfdCore()
            .AddMfdUi()
            .BuildServiceProvider();

        var vm = services.GetRequiredService<LauncherViewModel>();
        Assert.Equal(7, vm.NavItems.Count);
        Assert.DoesNotContain(vm.NavItems, i => i.Glyph is "H" or "D" or "W" or "M" or "U" or "P" or "G" or "A");
        Assert.Contains(vm.NavItems, i => i.Glyph == "\uE80F");
        Assert.Contains(vm.NavItems, i => i.Glyph == "\uE7F4");
        Assert.Contains(vm.NavItems, i => i.Glyph == "\uE772");
        Assert.Contains(vm.NavItems, i => i.Glyph == "\uE8A9");
        Assert.Contains(vm.NavItems, i => i.Glyph == "\uE9D9");
        Assert.Contains(vm.NavItems, i => i.Glyph == "\uE946");
    }

    [Fact]
    public void Home_Is_Mission_Preparation_Not_Admin_Cards()
    {
        var path = Path.Combine(FindRepoRoot(), "src", "MFDConnect.UI", "Views", "Launcher", "Pages", "HomePage.xaml");
        var text = File.ReadAllText(path);

        Assert.Contains("x:Class=\"MFDConnect.UI.Views.Launcher.Pages.", text, StringComparison.Ordinal);
        Assert.Contains("MISSION STATUS", text, StringComparison.Ordinal);
        Assert.Contains("SessionStatus", text, StringComparison.Ordinal);
        Assert.Contains("BlockReasonLabel", text, StringComparison.Ordinal);
        Assert.Contains("HardwareAssociationLabel", text, StringComparison.Ordinal);
        Assert.DoesNotContain("Profile summary", text, StringComparison.Ordinal);
        Assert.Contains("DisplayAssociationLabel", text, StringComparison.Ordinal);

        using var services = new ServiceCollection()
            .AddMfdCore()
            .AddMfdUi()
            .BuildServiceProvider();

        var home = services.GetRequiredService<HomePageViewModel>();
        Assert.Contains("before starting", home.PageSubtitle, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Displays_Emphasize_Primary_D1()
    {
        var path = Path.Combine(FindRepoRoot(), "src", "MFDConnect.UI", "Views", "Launcher", "Pages", "DisplaysPage.xaml");
        var text = File.ReadAllText(path);

        Assert.Contains("x:Class=\"MFDConnect.UI.Views.Launcher.Pages.", text, StringComparison.Ordinal);
        Assert.DoesNotContain("Which screen?", text, StringComparison.Ordinal);
        var code = File.ReadAllText(path + ".cs");
        Assert.Contains("IsPrimaryD1Candidate", code, StringComparison.Ordinal);
        Assert.Contains("MFDConnect.Ddi.png", code, StringComparison.Ordinal);
        Assert.Contains("AssociateManualCommand", code, StringComparison.Ordinal);
        Assert.True(new DisplayInfo(
            "id", "name", "\\\\.\\DISPLAY1", null, 1,
            0, 0, 768, 1024, 0, 0, 768, 1024, 1, 1, false, true, "Landscape",
            D1Classification.Probable, "test", true, "D1 probable").IsPrimaryD1Candidate);
        Assert.False(new DisplayInfo(
            "id2", "name2", "\\\\.\\DISPLAY2", null, 2,
            0, 0, 1920, 1080, 0, 0, 1920, 1080, 1, 1, true, true, "Landscape",
            D1Classification.Generic, "test", false, "Generic").IsPrimaryD1Candidate);
    }

    [Fact]
    public void Hardware_Uses_Product_Cards()
    {
        var path = Path.Combine(FindRepoRoot(), "src", "MFDConnect.UI", "Views", "Launcher", "Pages", "HardwarePage.xaml");
        var text = File.ReadAllText(path);

        Assert.Contains("x:Class=\"MFDConnect.UI.Views.Launcher.Pages.", text, StringComparison.Ordinal);
        Assert.Contains("LauncherProductCardStyle", text, StringComparison.Ordinal);
        Assert.Contains("Ready hardware", text, StringComparison.Ordinal);
        Assert.Contains("HID DETAILS", text, StringComparison.Ordinal);
        Assert.Contains("ASSOCIATION", text, StringComparison.Ordinal);
    }

    [Fact]
    public void Diagnostics_Separates_Overview_Advanced_Internal()
    {
        var path = Path.Combine(FindRepoRoot(), "src", "MFDConnect.UI", "Views", "Launcher", "Pages", "DiagnosticsPage.xaml");
        var text = File.ReadAllText(path);

        Assert.Contains("x:Class=\"MFDConnect.UI.Views.Launcher.Pages.", text, StringComparison.Ordinal);
        Assert.Contains("Overview", text, StringComparison.Ordinal);
        Assert.Contains("Advanced details", text, StringComparison.Ordinal);
        Assert.Contains("Internal services", text, StringComparison.Ordinal);
        Assert.Contains("LauncherHeroSectionStyle", text, StringComparison.Ordinal);
    }

    [Fact]
    public void Layout_Exposes_Diagnostics_On_Demand()
    {
        var path = Path.Combine(FindRepoRoot(), "src", "MFDConnect.UI", "Views", "Launcher", "Pages", "MfdLayoutPage.xaml");
        var text = File.ReadAllText(path);

        Assert.Contains("x:Class=\"MFDConnect.UI.Views.Launcher.Pages.", text, StringComparison.Ordinal);
        Assert.Contains("DiagnosticsSummary", text, StringComparison.Ordinal);
        Assert.DoesNotContain("WORKFLOW", text, StringComparison.Ordinal);
        Assert.DoesNotContain("Glisser une page", text, StringComparison.Ordinal);
    }

    [Fact]
    public void Product_Pages_Are_Native()
    {
        var pagesDir = Path.Combine(FindRepoRoot(), "src", "MFDConnect.UI", "Views", "Launcher", "Pages");
        foreach (var file in ProductPages)
        {
            var text = File.ReadAllText(Path.Combine(pagesDir, file));
            Assert.Contains("x:Class=\"MFDConnect.UI.Views.Launcher.Pages.", text, StringComparison.Ordinal);
        }
    }

    private static string ExtractStyle(string themeXaml, string styleKey)
    {
        var marker = $"x:Key=\"{styleKey}\"";
        var start = themeXaml.IndexOf(marker, StringComparison.Ordinal);
        Assert.True(start >= 0, $"Style {styleKey} not found");
        var end = themeXaml.IndexOf("</Style>", start, StringComparison.Ordinal);
        Assert.True(end > start);
        return themeXaml[start..end];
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
