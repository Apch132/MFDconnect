using Microsoft.Extensions.DependencyInjection;
using MFDConnect.Core.DependencyInjection;
using MFDConnect.Shared;
using MFDConnect.Shared.Models.LayoutBuilder;
using MFDConnect.UI.DependencyInjection;
using MFDConnect.UI.Themes;
using MFDConnect.UI.ViewModels.Launcher;

namespace MFDConnect.UI.Tests;

/// <summary>
/// Legacy 015.2 nav checks — visually superseded by 015.6 Launcher redesign.
/// </summary>
public sealed class LauncherUiNavigation0152Tests
{
    [Fact]
    public void ProductInfo_Is_Current_015_Line()
    {
        Assert.Equal("2.0.0", ProductInfo.Version);
    }

    [Fact]
    public void Navigation_And_Workspace_Tokens_Are_Required()
    {
        Assert.Contains(ThemeTokenKeys.LauncherNavWidth, ThemeTokenKeys.RequiredTokenKeys);
        Assert.Contains(ThemeTokenKeys.LauncherWorkspaceAccent, ThemeTokenKeys.RequiredTokenKeys);
        Assert.Contains(ThemeTokenKeys.LauncherNavItemMargin, ThemeTokenKeys.RequiredTokenKeys);
        Assert.Contains(ThemeTokenKeys.LauncherBodyColumnSpacing, ThemeTokenKeys.RequiredTokenKeys);
        Assert.Contains(ThemeTokenKeys.LauncherBodyMargin, ThemeTokenKeys.RequiredTokenKeys);

        var tokensPath = Path.Combine(FindRepoRoot(), "src", "MFDConnect.UI", "Themes", "Tokens", "DarkTacticalTokens.xaml");
        var text = File.ReadAllText(tokensPath);
        Assert.Contains(">88<", text, StringComparison.Ordinal);
        Assert.Contains("LauncherWorkspaceAccent", text, StringComparison.Ordinal);
        Assert.Contains("LauncherNavItemMargin", text, StringComparison.Ordinal);
    }

    [Fact]
    public void Theme_Defines_Nav_And_Workspace_Presentation()
    {
        var themePath = Path.Combine(FindRepoRoot(), "src", "MFDConnect.UI", "Themes", "DarkTacticalTheme.xaml");
        var text = File.ReadAllText(themePath);

        Assert.Contains("LauncherNavItemStyle", text, StringComparison.Ordinal);
        Assert.Contains("HoverChrome", text, StringComparison.Ordinal);
        Assert.Contains("MfdInkMutedBrush", text, StringComparison.Ordinal);
        Assert.True(
            text.Contains("015.6", StringComparison.Ordinal)
            || text.Contains("015.7", StringComparison.Ordinal)
            || text.Contains("015.8", StringComparison.Ordinal));
    }

    [Fact]
    public void Navigation_Preserves_Workspace()
    {
        var path = Path.Combine(FindRepoRoot(), "src", "MFDConnect.UI", "Views", "Launcher", "LauncherView.xaml");
        var text = File.ReadAllText(path) + File.ReadAllText(path + ".cs");
        Assert.Contains("AttachWorkspace(WorkspaceFrame)", text, StringComparison.Ordinal);
        Assert.Contains("ViewModel.SelectedNavItem", text, StringComparison.Ordinal);
        Assert.Contains("ViewModel.NavItems", text, StringComparison.Ordinal);
        Assert.Contains("Highlight()", text, StringComparison.Ordinal);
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
