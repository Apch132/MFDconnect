using Microsoft.Extensions.DependencyInjection;
using MFDConnect.Core.DependencyInjection;
using MFDConnect.Shared;
using MFDConnect.Shared.Models.LayoutBuilder;
using MFDConnect.UI.DependencyInjection;
using MFDConnect.UI.Themes;
using MFDConnect.UI.ViewModels.Launcher;

namespace MFDConnect.UI.Tests;

/// <summary>
/// 015.1 — Unify launcher chrome and shared components (presentation only).
/// Behaviour must remain identical to 0.15.0. Version current: 0.15.5.
/// </summary>
public sealed class LauncherUiChrome0151Tests
{
    private static readonly string[] LauncherPageFiles =
    [
        "HomePage.xaml",
        "DisplaysPage.xaml",
        "HardwarePage.xaml",
        "DiagnosticsPage.xaml",
        "AboutPage.xaml",
        "MfdLayoutPage.xaml",
    ];

    [Fact]
    public void ProductInfo_Is_Current_015_Line()
    {
        Assert.Equal("1.0.0", ProductInfo.Version);
    }

    [Fact]
    public void Theme_Defines_0151_Chrome_Styles()
    {
        var themePath = Path.Combine(FindRepoRoot(), "src", "MFDConnect.UI", "Themes", "DarkTacticalTheme.xaml");
        var text = File.ReadAllText(themePath);

        Assert.Contains("MfdButtonStyle", text, StringComparison.Ordinal);
        Assert.Contains("MfdAccentButtonStyle", text, StringComparison.Ordinal);
        Assert.Contains("MfdComboBoxStyle", text, StringComparison.Ordinal);
        Assert.Contains("LauncherNavListStyle", text, StringComparison.Ordinal);
        Assert.Contains("LauncherNavItemStyle", text, StringComparison.Ordinal);
        Assert.Contains("LauncherPageTitleStyle", text, StringComparison.Ordinal);
        Assert.Contains("LauncherPageSubtitleStyle", text, StringComparison.Ordinal);
        Assert.Contains("LauncherSeparatorStyle", text, StringComparison.Ordinal);
        Assert.Contains("MfdScrollViewerStyle", text, StringComparison.Ordinal);
        Assert.Contains("LauncherChromePadding", text, StringComparison.Ordinal);
    }

    [Fact]
    public void Chrome_Padding_Tokens_Are_Required()
    {
        Assert.Contains(ThemeTokenKeys.LauncherChromePadding, ThemeTokenKeys.RequiredTokenKeys);
        Assert.Contains(ThemeTokenKeys.LauncherNavLabelMargin, ThemeTokenKeys.RequiredTokenKeys);
        Assert.Contains(ThemeTokenKeys.MfdButtonPadding, ThemeTokenKeys.RequiredTokenKeys);
        Assert.Contains(ThemeTokenKeys.MarginLg, ThemeTokenKeys.RequiredTokenKeys);
    }

    [Fact]
    public void Launcher_Pages_Share_Chrome_Language()
    {
        var pagesDir = Path.Combine(FindRepoRoot(), "src", "MFDConnect.UI", "Views", "Launcher", "Pages");

        foreach (var file in LauncherPageFiles)
        {
            var text = File.ReadAllText(Path.Combine(pagesDir, file));
            Assert.DoesNotContain("FontFamily=\"Consolas\"", text, StringComparison.Ordinal);
            Assert.DoesNotContain("Padding=\"20\"", text, StringComparison.Ordinal);
            Assert.Contains("LauncherPageTitleStyle", text, StringComparison.Ordinal);

            if (file is "MfdLayoutPage.xaml")
            {
                Assert.Contains("LauncherMfdStageStyle", text, StringComparison.Ordinal);
                Assert.Contains("MfdButtonStyle", text, StringComparison.Ordinal);
            }
            else
            {
                Assert.Contains("MfdScrollViewerStyle", text, StringComparison.Ordinal);
            }
        }
    }

    [Fact]
    public void Power_Has_A_Separate_Cover_And_A_Lever()
    {
        var path = Path.Combine(FindRepoRoot(), "src", "MFDConnect.UI", "Views", "Launcher", "LauncherView.xaml");
        var text = File.ReadAllText(path) + File.ReadAllText(path + ".cs");
        Assert.Contains("Power_Click", text, StringComparison.Ordinal);
        Assert.Contains("Guard_Click", text, StringComparison.Ordinal);
        Assert.Contains("Hinge", text, StringComparison.Ordinal);
        Assert.Contains("Lever", text, StringComparison.Ordinal);
    }

    [Fact]
    public void Behaviour_Unchanged_Nav_And_Layout()
    {
        using var provider = BuildProvider();
        var launcher = provider.GetRequiredService<LauncherViewModel>();
        var layout = provider.GetRequiredService<MfdLayoutViewModel>();

        Assert.Equal(7, launcher.NavItems.Count);
        Assert.Equal(MfdLayoutBuilderWorkMode.Pages, layout.WorkMode);
        Assert.Equal(CarrierAceHidLayout.PeripheralSlotCount, layout.DropSlots.Count);
        Assert.Equal(ProductInfo.Version, launcher.ProductVersion);
    }

    private static ServiceProvider BuildProvider()
    {
        var services = new ServiceCollection();
        services.AddMfdCore();
        services.AddMfdUi();
        return services.BuildServiceProvider();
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
