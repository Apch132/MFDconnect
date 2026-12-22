using Microsoft.Extensions.DependencyInjection;
using MFDConnect.Core.DependencyInjection;
using MFDConnect.Shared;
using MFDConnect.Shared.Models.LayoutBuilder;
using MFDConnect.UI.DependencyInjection;
using MFDConnect.UI.Themes;
using MFDConnect.UI.ViewModels.Launcher;

namespace MFDConnect.UI.Tests;

/// <summary>
/// Legacy 015.5 polish checks — visually superseded by 015.6 Launcher redesign.
/// </summary>
public sealed class LauncherUiPolish0155Tests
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
        Assert.Equal("2.0.0", ProductInfo.Version);
    }

    [Fact]
    public void Polish_Tokens_Are_Required()
    {
        Assert.Contains(ThemeTokenKeys.MfdButtonCompactMinWidth, ThemeTokenKeys.RequiredTokenKeys);
        Assert.Contains(ThemeTokenKeys.LauncherSeparatorMargin, ThemeTokenKeys.RequiredTokenKeys);
        Assert.Contains(ThemeTokenKeys.LauncherPagePadding, ThemeTokenKeys.RequiredTokenKeys);
        Assert.Contains(ThemeTokenKeys.MfdDialogPadding, ThemeTokenKeys.RequiredTokenKeys);
        Assert.Contains(ThemeTokenKeys.ModalDimBrush, ThemeTokenKeys.RequiredTokenKeys);
        Assert.Contains(ThemeTokenKeys.VioletBrush, ThemeTokenKeys.RequiredTokenKeys);

        var tokensPath = Path.Combine(FindRepoRoot(), "src", "MFDConnect.UI", "Themes", "Tokens", "DarkTacticalTokens.xaml");
        var text = File.ReadAllText(tokensPath);
        Assert.True(text.Contains("015.6", StringComparison.Ordinal) || text.Contains("015.7", StringComparison.Ordinal));
        Assert.Contains("LauncherPagePadding", text, StringComparison.Ordinal);
        Assert.Contains("MfdButtonCompactMinWidth", text, StringComparison.Ordinal);
        Assert.Contains("#FF8AA394", text, StringComparison.Ordinal);
    }

    [Fact]
    public void Theme_Defines_Polish_Styles()
    {
        var themePath = Path.Combine(FindRepoRoot(), "src", "MFDConnect.UI", "Themes", "DarkTacticalTheme.xaml");
        var text = File.ReadAllText(themePath);

        Assert.Contains("MfdTextBoxStyle", text, StringComparison.Ordinal);
        Assert.Contains("MfdButtonCompactStyle", text, StringComparison.Ordinal);
        Assert.Contains("MfdScrollViewerCompactStyle", text, StringComparison.Ordinal);
        Assert.Contains("LauncherPendingTextStyle", text, StringComparison.Ordinal);
        Assert.Contains("LauncherErrorTextStyle", text, StringComparison.Ordinal);
        Assert.Contains("LauncherChromeMetaStyle", text, StringComparison.Ordinal);
        Assert.Contains("LayoutBuilderListStyle", text, StringComparison.Ordinal);
    }

    [Fact]
    public void Content_Pages_Are_Reconstructed()
    {
        var pagesDir = Path.Combine(FindRepoRoot(), "src", "MFDConnect.UI", "Views", "Launcher", "Pages");

        foreach (var file in ContentPages)
        {
            var text = File.ReadAllText(Path.Combine(pagesDir, file));
            Assert.Contains("x:Class=\"MFDConnect.UI.Views.Launcher.Pages.", text, StringComparison.Ordinal);
            Assert.Contains(file == "DisplaysPage.xaml" ? "Board" : "LauncherPageStackStyle", text, StringComparison.Ordinal);
            Assert.DoesNotContain("LauncherPlaceholderBorderStyle", text, StringComparison.Ordinal);
            Assert.DoesNotContain("FontFamily=\"Consolas\"", text, StringComparison.Ordinal);
        }
    }

    [Fact]
    public void Status_And_Pending_Are_Separated()
    {
        var pagesDir = Path.Combine(FindRepoRoot(), "src", "MFDConnect.UI", "Views", "Launcher", "Pages");
        var displays = File.ReadAllText(Path.Combine(pagesDir, "DisplaysPage.xaml"));
        var hardware = File.ReadAllText(Path.Combine(pagesDir, "HardwarePage.xaml"));
        var home = File.ReadAllText(Path.Combine(pagesDir, "HomePage.xaml"));

        Assert.Contains("LauncherStatusTextStyle", displays, StringComparison.Ordinal);
        Assert.Contains("LauncherPendingTextStyle", displays, StringComparison.Ordinal);
        Assert.Contains("LauncherPendingTextStyle", hardware, StringComparison.Ordinal);
        Assert.Contains("ReadinessLabel", home, StringComparison.Ordinal);
    }

    [Fact]
    public void Layout_Builder_Uses_Compact_Profile_Commands()
    {
        var pagesDir = Path.Combine(FindRepoRoot(), "src", "MFDConnect.UI", "Views", "Launcher", "Pages");
        var layout = File.ReadAllText(Path.Combine(pagesDir, "MfdLayoutPage.xaml"));
        Assert.Contains("CommandBar", layout, StringComparison.Ordinal);
        Assert.Contains("DiagnosticsSummary", layout, StringComparison.Ordinal);
        Assert.Contains("ActiveProfileLabel", layout, StringComparison.Ordinal);
    }

    [Fact]
    public void Version_Is_Only_On_About()
    {
        var path = Path.Combine(FindRepoRoot(), "src", "MFDConnect.UI", "Views", "Launcher", "LauncherView.xaml");
        var text = File.ReadAllText(path) + File.ReadAllText(path + ".cs");
        Assert.DoesNotContain("ProductVersion", text, StringComparison.Ordinal);
        Assert.Contains("Edition", text, StringComparison.Ordinal);
        Assert.Contains("SessionStatusLabel", text, StringComparison.Ordinal);
        var about = Path.Combine(Path.GetDirectoryName(path)!, "Pages", "AboutPage.xaml");
        Assert.Equal(1, CountOccurrences(File.ReadAllText(about), "ProductVersion"));
    }

    [Fact]
    public void Behaviour_Unchanged()
    {
        using var provider = BuildProvider();
        var launcher = provider.GetRequiredService<LauncherViewModel>();
        var layout = provider.GetRequiredService<MfdLayoutViewModel>();
        var home = provider.GetRequiredService<HomePageViewModel>();

        Assert.Equal(7, launcher.NavItems.Count);
        Assert.Equal(ProductInfo.Version, launcher.ProductVersion);
        Assert.Equal(MfdLayoutBuilderWorkMode.Pages, layout.WorkMode);
        Assert.Equal(CarrierAceHidLayout.PeripheralSlotCount, layout.DropSlots.Count);
        Assert.Equal("Home", home.PageTitle);
    }

    private static int CountOccurrences(string haystack, string needle)
    {
        var count = 0;
        var index = 0;
        while ((index = haystack.IndexOf(needle, index, StringComparison.Ordinal)) >= 0)
        {
            count++;
            index += needle.Length;
        }

        return count;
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
