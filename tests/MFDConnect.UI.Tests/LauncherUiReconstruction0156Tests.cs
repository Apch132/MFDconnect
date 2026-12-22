using Microsoft.Extensions.DependencyInjection;
using MFDConnect.Core.DependencyInjection;
using MFDConnect.Shared;
using MFDConnect.Shared.Models;
using MFDConnect.UI.DependencyInjection;
using MFDConnect.UI.Themes;
using MFDConnect.UI.ViewModels.Launcher;

namespace MFDConnect.UI.Tests;

/// <summary>
/// 015.6 — Launcher presentation of the Launcher presentation layer.
/// 015.0–015.5 visual direction rejected; ViewModels / bindings preserved.
/// </summary>
public sealed class LauncherUiReconstruction0156Tests
{
    private static readonly string[] ContentPages =
    [
        "HomePage.xaml",
        "DisplaysPage.xaml",
        "HardwarePage.xaml",
        "DiagnosticsPage.xaml",
        "AboutPage.xaml",
        "MfdLayoutPage.xaml",
    ];

    [Fact]
    public void ProductInfo_Is_0_15_9()
    {
        Assert.Equal("2.0.0", ProductInfo.Version);
    }

    [Fact]
    public void Launcher_Palette_Tokens_Are_Present()
    {
        var tokensPath = Path.Combine(FindRepoRoot(), "src", "MFDConnect.UI", "Themes", "Tokens", "DarkTacticalTokens.xaml");
        var text = File.ReadAllText(tokensPath);

        Assert.Contains("015.6", text, StringComparison.Ordinal);
        Assert.Contains("#FF0B0F0D", text, StringComparison.Ordinal);
        Assert.Contains("#FF121916", text, StringComparison.Ordinal);
        Assert.Contains("#FF3EC478", text, StringComparison.Ordinal);
        Assert.Contains("#FFD7E6DC", text, StringComparison.Ordinal);
        Assert.Contains("#FF8AA394", text, StringComparison.Ordinal);
        Assert.Contains("#FFC9A227", text, StringComparison.Ordinal);
        Assert.Contains("#FFD45B5B", text, StringComparison.Ordinal);
        Assert.Contains("LauncherNavWidth\">88<", text, StringComparison.Ordinal);
        Assert.Contains("LauncherHeaderMinHeight\">42<", text, StringComparison.Ordinal);
        Assert.Contains("MfdAccentDimBrush", text, StringComparison.Ordinal);
        Assert.Contains("LauncherWorkspacePadding", text, StringComparison.Ordinal);
        Assert.DoesNotContain("#FF33CCFF", text, StringComparison.Ordinal);
        Assert.DoesNotContain("#FF33FF99", text, StringComparison.Ordinal);

        Assert.Contains(ThemeTokenKeys.CyanColor, ThemeTokenKeys.RequiredTokenKeys);
        Assert.Contains("MfdAccentDimBrush", ThemeTokenKeys.RequiredTokenKeys);
    }

    [Fact]
    public void Shell_Projects_Runtime_And_Protects_Session()
    {
        var path = Path.Combine(FindRepoRoot(), "src", "MFDConnect.UI", "Views", "Launcher", "LauncherView.xaml");
        var text = File.ReadAllText(path) + File.ReadAllText(path + ".cs");
        Assert.Contains("StartCommand", text, StringComparison.Ordinal);
        Assert.Contains("StopCommand", text, StringComparison.Ordinal);
        Assert.Contains("HardwareStatusLabel", text, StringComparison.Ordinal);
        Assert.Contains("ConnectionStatusLabel", text, StringComparison.Ordinal);
        Assert.Contains("SimulatorConnectionState.Connected", text, StringComparison.Ordinal);
        Assert.Contains("ViewModel.CanStop", text, StringComparison.Ordinal);
        Assert.Contains("SessionState.Running", text, StringComparison.Ordinal);
        Assert.Contains("item.Glyph", File.ReadAllText(Path.Combine(Path.GetDirectoryName(path)!, "Equipment.cs")), StringComparison.Ordinal);
        Assert.DoesNotContain("ActiveProfileLabel", text, StringComparison.Ordinal);
        Assert.DoesNotContain("Configurator", text, StringComparison.Ordinal);
    }

    [Fact]
    public void Theme_Uses_Green_Accent_Not_Cyan_Chrome()
    {
        var themePath = Path.Combine(FindRepoRoot(), "src", "MFDConnect.UI", "Themes", "DarkTacticalTheme.xaml");
        var text = File.ReadAllText(themePath);

        Assert.Contains("015.6", text, StringComparison.Ordinal);
        Assert.Contains("LauncherStatusChipStyle", text, StringComparison.Ordinal);
        Assert.Contains("LauncherStatusPillStyle", text, StringComparison.Ordinal);
        Assert.Contains("MfdAccentDimBrush", text, StringComparison.Ordinal);
        Assert.Contains("LauncherNavGlyphStyle", text, StringComparison.Ordinal);
        Assert.DoesNotContain("MfdCyanBrush", text, StringComparison.Ordinal);
        Assert.DoesNotContain("x:Name=\"SelectionPipe\"", text, StringComparison.Ordinal);
        Assert.DoesNotContain("CornerRadius\" Value=\"999\"", text, StringComparison.Ordinal);
    }

    [Fact]
    public void All_Pages_Are_Reconstructed()
    {
        var pagesDir = Path.Combine(FindRepoRoot(), "src", "MFDConnect.UI", "Views", "Launcher", "Pages");

        foreach (var file in ContentPages)
        {
            var text = File.ReadAllText(Path.Combine(pagesDir, file));
            Assert.Contains("x:Class=\"MFDConnect.UI.Views.Launcher.Pages.", text, StringComparison.Ordinal);
            Assert.DoesNotContain("015.5 —", text, StringComparison.Ordinal);
        }
    }

    [Fact]
    public void Home_Is_Session_Dashboard()
    {
        var path = Path.Combine(FindRepoRoot(), "src", "MFDConnect.UI", "Views", "Launcher", "Pages", "HomePage.xaml");
        var text = File.ReadAllText(path);

        Assert.Contains("ReadinessLabel", text, StringComparison.Ordinal);
        Assert.Contains("BlockReasonLabel", text, StringComparison.Ordinal);
        Assert.DoesNotContain("ActiveUxProfileName", text, StringComparison.Ordinal);
        Assert.Contains("MISSION STATUS", text, StringComparison.Ordinal);
        Assert.Contains("SessionStatus", text, StringComparison.Ordinal);
    }

    [Fact]
    public void Layout_Builder_Uses_One_Interactive_Stage()
    {
        var path = Path.Combine(FindRepoRoot(), "src", "MFDConnect.UI", "Views", "Launcher", "Pages", "MfdLayoutPage.xaml");
        var text = File.ReadAllText(path);

        Assert.Contains("VirtualMfdView", text, StringComparison.Ordinal);
        Assert.Contains("Click=\"Save\"", text, StringComparison.Ordinal);
        Assert.DoesNotContain("SetWorkModeCommand", text, StringComparison.Ordinal);
    }

    [Fact]
    public void Shell_Vm_Exposes_Chrome_Projections_And_Seven_Nav_Items()
    {
        using var services = new ServiceCollection()
            .AddMfdCore()
            .AddMfdUi()
            .BuildServiceProvider();

        var vm = services.GetRequiredService<LauncherViewModel>();
        Assert.Equal(7, vm.NavItems.Count);
        Assert.All(vm.NavItems, item => Assert.False(string.IsNullOrWhiteSpace(item.Glyph)));
        Assert.Equal("MFDConnect", vm.ThemeLabel);
        Assert.False(string.IsNullOrWhiteSpace(vm.ActiveProfileLabel));
        Assert.False(string.IsNullOrWhiteSpace(vm.HardwareStatusLabel));
        Assert.False(string.IsNullOrWhiteSpace(vm.SaveStatusLabel));
        Assert.Contains(vm.NavItems, i => i.Key == LauncherPageKey.Home);
        Assert.Contains(vm.NavItems, i => i.Key == LauncherPageKey.MfdLayout);
        Assert.Contains(vm.NavItems, i => i.Key == LauncherPageKey.Diagnostics);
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
