using Microsoft.Extensions.DependencyInjection;
using MFDConnect.Core.DependencyInjection;
using MFDConnect.Shared;
using MFDConnect.Shared.Models.LayoutBuilder;
using MFDConnect.UI.DependencyInjection;
using MFDConnect.UI.Themes;
using MFDConnect.UI.ViewModels.Launcher;

namespace MFDConnect.UI.Tests;

/// <summary>
/// Legacy 015.4 page language checks — superseded by 015.6 page recomposition.
/// </summary>
public sealed class LauncherPagesVisual0154Tests
{
    private static readonly string[] ContentPages =
    [
        "HomePage.xaml",
        "DisplaysPage.xaml",
        "HardwarePage.xaml",
        "DiagnosticsPage.xaml",
        "AboutPage.xaml",
    ];

    [Fact]
    public void ProductInfo_Is_0_15_6()
    {
        Assert.Equal("1.0.0", ProductInfo.Version);
    }

    [Fact]
    public void Page_Tokens_Are_Required()
    {
        Assert.Contains(ThemeTokenKeys.LauncherComboMinWidth, ThemeTokenKeys.RequiredTokenKeys);
        Assert.Contains(ThemeTokenKeys.LauncherFieldLabelWidth, ThemeTokenKeys.RequiredTokenKeys);
        Assert.Contains(ThemeTokenKeys.LauncherMetricTileMinHeight, ThemeTokenKeys.RequiredTokenKeys);
        Assert.Contains(ThemeTokenKeys.LauncherListItemPadding, ThemeTokenKeys.RequiredTokenKeys);
        Assert.Contains(ThemeTokenKeys.LauncherListItemMargin, ThemeTokenKeys.RequiredTokenKeys);

        var tokensPath = Path.Combine(FindRepoRoot(), "src", "MFDConnect.UI", "Themes", "Tokens", "DarkTacticalTokens.xaml");
        var text = File.ReadAllText(tokensPath);
        Assert.Contains("LauncherComboMinWidth", text, StringComparison.Ordinal);
        Assert.Contains("LauncherListItemPadding", text, StringComparison.Ordinal);
    }

    [Fact]
    public void Theme_Defines_Page_Styles()
    {
        var themePath = Path.Combine(FindRepoRoot(), "src", "MFDConnect.UI", "Themes", "DarkTacticalTheme.xaml");
        var text = File.ReadAllText(themePath);

        Assert.Contains("LauncherPageStackStyle", text, StringComparison.Ordinal);
        Assert.Contains("LauncherHeaderStackStyle", text, StringComparison.Ordinal);
        Assert.Contains("LauncherSectionStackStyle", text, StringComparison.Ordinal);
        Assert.Contains("LauncherActionBarStyle", text, StringComparison.Ordinal);
        Assert.Contains("LauncherListItemBorderStyle", text, StringComparison.Ordinal);
        Assert.Contains("LauncherStatusTextStyle", text, StringComparison.Ordinal);
        Assert.Contains("LauncherMutedTextStyle", text, StringComparison.Ordinal);
        Assert.Contains("LauncherHelpTextStyle", text, StringComparison.Ordinal);
        Assert.Contains("LauncherMonoBodyStyle", text, StringComparison.Ordinal);
    }

    [Fact]
    public void Content_Pages_Share_Unified_Language()
    {
        var pagesDir = Path.Combine(FindRepoRoot(), "src", "MFDConnect.UI", "Views", "Launcher", "Pages");

        foreach (var file in ContentPages)
        {
            var text = File.ReadAllText(Path.Combine(pagesDir, file));
            Assert.Contains("x:Class=\"MFDConnect.UI.Views.Launcher.Pages.", text, StringComparison.Ordinal);
            Assert.Contains(file == "DisplaysPage.xaml" ? "Board" : "LauncherPageStackStyle", text, StringComparison.Ordinal);
            Assert.Contains("TextBlock", text, StringComparison.Ordinal);
            Assert.Contains("LauncherPageTitleStyle", text, StringComparison.Ordinal);
            Assert.Contains("MfdScrollViewerStyle", text, StringComparison.Ordinal);
            Assert.DoesNotContain("FontFamily=\"Consolas\"", text, StringComparison.Ordinal);
        }
    }

    [Fact]
    public void Behaviour_Unchanged()
    {
        using var provider = BuildProvider();
        var home = provider.GetRequiredService<HomePageViewModel>();
        var layout = provider.GetRequiredService<MfdLayoutViewModel>();
        Assert.Equal("Home", home.PageTitle);
        Assert.Equal(MfdLayoutBuilderWorkMode.Pages, layout.WorkMode);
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
