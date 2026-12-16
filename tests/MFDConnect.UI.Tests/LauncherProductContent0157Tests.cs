using Microsoft.Extensions.DependencyInjection;
using MFDConnect.Core.DependencyInjection;
using MFDConnect.Shared;
using MFDConnect.Shared.Models.Session;
using MFDConnect.Shared.Models.Telemetry;
using MFDConnect.UI.DependencyInjection;
using MFDConnect.UI.ViewModels.Launcher;

namespace MFDConnect.UI.Tests;

/// <summary>
/// 015.7 — product content &amp; rectangular chrome on the 015.6 Launcher shell.
/// </summary>
public sealed class LauncherProductContent0157Tests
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
        Assert.Equal("1.0.0", ProductInfo.Version);
    }

    [Fact]
    public void Status_Chips_Are_Rectangular_Not_Oval()
    {
        var themePath = Path.Combine(FindRepoRoot(), "src", "MFDConnect.UI", "Themes", "DarkTacticalTheme.xaml");
        var shellPath = Path.Combine(FindRepoRoot(), "src", "MFDConnect.UI", "Views", "Launcher", "LauncherView.xaml");
        var theme = File.ReadAllText(themePath);
        var shell = File.ReadAllText(shellPath);

        Assert.Contains("LauncherStatusChipStyle", theme, StringComparison.Ordinal);
        Assert.Contains("MfdCornerRadiusSm", theme, StringComparison.Ordinal);
        Assert.DoesNotContain("CornerRadius\" Value=\"999\"", theme, StringComparison.Ordinal);
        Assert.Contains("Sim\"", shell, StringComparison.Ordinal);
        Assert.Contains("Hid\"", shell, StringComparison.Ordinal);
        Assert.DoesNotContain("LauncherChromeMonoStyle", shell, StringComparison.Ordinal);
    }

    [Fact]
    public void Product_Values_Use_Ui_Font_Not_Mono()
    {
        var themePath = Path.Combine(FindRepoRoot(), "src", "MFDConnect.UI", "Themes", "DarkTacticalTheme.xaml");
        var text = File.ReadAllText(themePath);

        var valueStyle = ExtractStyle(text, "LauncherValueStyle");
        Assert.Contains("MfdFontFamily", valueStyle, StringComparison.Ordinal);
        Assert.DoesNotContain("MfdMonoFontFamily", valueStyle, StringComparison.Ordinal);

        var cautionStyle = ExtractStyle(text, "LauncherCautionValueStyle");
        Assert.Contains("MfdFontFamily", cautionStyle, StringComparison.Ordinal);
    }

    [Fact]
    public void Home_Uses_Product_Copy_Without_Architecture_Dump()
    {
        using var services = new ServiceCollection()
            .AddMfdCore()
            .AddMfdUi()
            .BuildServiceProvider();

        var home = services.GetRequiredService<HomePageViewModel>();
        Assert.Equal("Home", home.PageTitle);
        Assert.Contains("before starting", home.PageSubtitle, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("SessionPlan", home.PageSubtitle, StringComparison.Ordinal);
        Assert.DoesNotContain("user intent", home.ConfigurationSummary, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("WinUI", home.ConfigurationSummary, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("Fake", home.ConfigurationSummary, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Chrome_Labels_Are_Product_Oriented()
    {
        Assert.Equal("Simulator inactive", ProductChromeLabels.FormatSimulatorStatus(SimulatorConnectionState.Stopped));
        Assert.Equal("Simulator connected", ProductChromeLabels.FormatSimulatorStatus(SimulatorConnectionState.Connected));
        Assert.Equal("Session stopped", ProductChromeLabels.FormatSessionStatus(SessionState.Idle));
        Assert.Equal("Ready", ProductChromeLabels.FormatGeneralStatus(SessionState.Idle, isLaunchable: true));
        Assert.Equal("Hardware ready", ProductChromeLabels.FormatHardwareStatus(SessionState.Idle, true, 0, 0));
        Assert.Equal("Saved", ProductChromeLabels.FormatProjectionStatus("Succeeded"));
        Assert.Equal("Saved layout", ProductChromeLabels.FormatLayoutSource("UserStore"));
    }

    [Fact]
    public void Product_Pages_Are_Native_And_Have_No_Dev_Dump_Phrases()
    {
        var pagesDir = Path.Combine(FindRepoRoot(), "src", "MFDConnect.UI", "Views", "Launcher", "Pages");
        foreach (var file in ProductPages)
        {
            var text = File.ReadAllText(Path.Combine(pagesDir, file));
            Assert.Contains("x:Class=\"MFDConnect.UI.Views.Launcher.Pages.", text, StringComparison.Ordinal);
            Assert.DoesNotContain("Configuration = user intent", text, StringComparison.Ordinal);
            Assert.DoesNotContain("SessionPlan = executable plan", text, StringComparison.Ordinal);
            Assert.DoesNotContain("runtimeSeq", text, StringComparison.Ordinal);
        }
    }

    [Fact]
    public void Diagnostics_Organizes_Internal_Services_Separately()
    {
        var path = Path.Combine(FindRepoRoot(), "src", "MFDConnect.UI", "Views", "Launcher", "Pages", "DiagnosticsPage.xaml");
        var text = File.ReadAllText(path);

        Assert.Contains("Overview", text, StringComparison.Ordinal);
        Assert.Contains("Internal services", text, StringComparison.Ordinal);
        Assert.Contains("Advanced details", text, StringComparison.Ordinal);
        Assert.DoesNotContain(">Providers<", text, StringComparison.Ordinal);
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
