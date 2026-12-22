using Microsoft.Extensions.DependencyInjection;
using MFDConnect.Core.DependencyInjection;
using MFDConnect.Shared;
using MFDConnect.Shared.Models;
using MFDConnect.Shared.Models.LayoutBuilder;
using MFDConnect.UI.DependencyInjection;
using MFDConnect.UI.Themes;
using MFDConnect.UI.ViewModels.Launcher;

namespace MFDConnect.UI.Tests;

/// <summary>
/// Legacy 015.0 foundation checks — visually superseded by 015.6 Launcher redesign.
/// Retained for DI / shell style-key smoke coverage.
/// </summary>
public sealed class LauncherUiRedesign0150Tests
{
    [Fact]
    public void ProductInfo_Is_Current_015_Line()
    {
        Assert.Equal("2.0.0", ProductInfo.Version);
    }

    [Fact]
    public void Launcher_Palette_Tokens_Match_Reference()
    {
        var tokensPath = Path.Combine(FindRepoRoot(), "src", "MFDConnect.UI", "Themes", "Tokens", "DarkTacticalTokens.xaml");
        var text = File.ReadAllText(tokensPath);
        Assert.Contains("#FF0B0F0D", text, StringComparison.Ordinal);
        Assert.Contains("#FF121916", text, StringComparison.Ordinal);
        Assert.Contains("#FF1C2621", text, StringComparison.Ordinal);
        Assert.Contains("#FF3EC478", text, StringComparison.Ordinal);
    }

    [Fact]
    public void Launcher_Grid_Tokens_Are_Present()
    {
        Assert.Contains(ThemeTokenKeys.LauncherNavWidth, ThemeTokenKeys.RequiredTokenKeys);
        Assert.Contains(ThemeTokenKeys.LauncherBodyColumnSpacing, ThemeTokenKeys.RequiredTokenKeys);
        Assert.Contains(ThemeTokenKeys.LauncherBodyMargin, ThemeTokenKeys.RequiredTokenKeys);
        Assert.Contains(ThemeTokenKeys.LauncherAccentBar, ThemeTokenKeys.RequiredTokenKeys);

        var tokensPath = Path.Combine(FindRepoRoot(), "src", "MFDConnect.UI", "Themes", "Tokens", "DarkTacticalTokens.xaml");
        var text = File.ReadAllText(tokensPath);
        Assert.Contains("LauncherNavWidth", text, StringComparison.Ordinal);
        Assert.Contains(">88<", text, StringComparison.Ordinal);
        Assert.Contains("Segoe UI Variable", text, StringComparison.Ordinal);
    }

    [Fact]
    public void Theme_Defines_Launcher_Shell_Styles()
    {
        var themePath = Path.Combine(FindRepoRoot(), "src", "MFDConnect.UI", "Themes", "DarkTacticalTheme.xaml");
        var text = File.ReadAllText(themePath);

        Assert.Contains("LauncherShellRootStyle", text, StringComparison.Ordinal);
        Assert.Contains("LauncherHeaderStyle", text, StringComparison.Ordinal);
        Assert.Contains("LauncherNavPanelStyle", text, StringComparison.Ordinal);
        Assert.Contains("LauncherWorkspaceStyle", text, StringComparison.Ordinal);
        Assert.Contains("LauncherFooterStyle", text, StringComparison.Ordinal);
        Assert.Contains("LauncherMfdStageStyle", text, StringComparison.Ordinal);
        Assert.Contains("LauncherProductTitleStyle", text, StringComparison.Ordinal);
    }

    [Fact]
    public void Shell_Has_One_Frame_And_Two_Navigation_Layouts()
    {
        var path = Path.Combine(FindRepoRoot(), "src", "MFDConnect.UI", "Views", "Launcher", "LauncherView.xaml");
        var text = File.ReadAllText(path) + File.ReadAllText(path + ".cs");
        Assert.Contains("WorkspaceFrame", text, StringComparison.Ordinal);
        Assert.Contains("Keys", text, StringComparison.Ordinal);
        Assert.Contains("Glass", text, StringComparison.Ordinal);
        Assert.Contains("Case", text, StringComparison.Ordinal);
        Assert.Contains("LeftBank", text, StringComparison.Ordinal);
        Assert.Contains("RightBank", text, StringComparison.Ordinal);
        Assert.Contains("Tabs", text, StringComparison.Ordinal);
        Assert.Contains("Equipment.Mount", text, StringComparison.Ordinal);
    }

    [Fact]
    public void MfdLayoutPage_Emphasizes_Mfd_Stage()
    {
        var path = Path.Combine(
            FindRepoRoot(),
            "src", "MFDConnect.UI", "Views", "Launcher", "Pages", "MfdLayoutPage.xaml");
        var text = File.ReadAllText(path);

        Assert.Contains("LauncherMfdStageStyle", text, StringComparison.Ordinal);
        Assert.DoesNotContain("MinWidth=\"480\"", text, StringComparison.Ordinal);
    }

    [Fact]
    public void Behaviour_Unchanged_Nav_Count_And_Layout_Defaults()
    {
        using var provider = BuildProvider();
        var launcher = provider.GetRequiredService<LauncherViewModel>();
        var layout = provider.GetRequiredService<MfdLayoutViewModel>();

        Assert.Equal(7, launcher.NavItems.Count);
        Assert.Contains(launcher.NavItems, n => n.Key == LauncherPageKey.MfdLayout);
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
