using Microsoft.Extensions.DependencyInjection;
using MFDConnect.Core.DependencyInjection;
using MFDConnect.Shared;
using MFDConnect.Shared.Models.LayoutBuilder;
using MFDConnect.UI.DependencyInjection;
using MFDConnect.UI.Themes;
using MFDConnect.UI.ViewModels.Launcher;

namespace MFDConnect.UI.Tests;

/// <summary>
/// Legacy 015.3 Layout Builder visual checks — superseded by 015.6 rail widths / chrome.
/// </summary>
public sealed class LayoutBuilderVisual0153Tests
{
    [Fact]
    public void ProductInfo_Is_Current_015_Line()
    {
        Assert.Equal("2.0.0", ProductInfo.Version);
    }

    [Fact]
    public void LayoutBuilder_Tokens_Are_Required()
    {
        Assert.Contains(ThemeTokenKeys.LayoutBuilderRailWidth, ThemeTokenKeys.RequiredTokenKeys);
        Assert.Contains(ThemeTokenKeys.LayoutBuilderPaletteWidth, ThemeTokenKeys.RequiredTokenKeys);
        Assert.Contains(ThemeTokenKeys.LayoutBuilderStageMinWidth, ThemeTokenKeys.RequiredTokenKeys);
        Assert.Contains(ThemeTokenKeys.LayoutBuilderColumnSpacing, ThemeTokenKeys.RequiredTokenKeys);
        Assert.Contains(ThemeTokenKeys.LayoutBuilderStageAccent, ThemeTokenKeys.RequiredTokenKeys);
        Assert.Contains(ThemeTokenKeys.LayoutBuilderDropFillCyan, ThemeTokenKeys.RequiredTokenKeys);
        Assert.Contains(ThemeTokenKeys.LayoutBuilderDropFillPhosphor, ThemeTokenKeys.RequiredTokenKeys);

        var tokensPath = Path.Combine(FindRepoRoot(), "src", "MFDConnect.UI", "Themes", "Tokens", "DarkTacticalTokens.xaml");
        var text = File.ReadAllText(tokensPath);
        Assert.Contains("LayoutBuilderRailWidth", text, StringComparison.Ordinal);
        Assert.Contains(">168<", text, StringComparison.Ordinal);
        Assert.Contains(">200<", text, StringComparison.Ordinal);
        Assert.Contains("LayoutBuilderStageAccent", text, StringComparison.Ordinal);
        Assert.Contains("LayoutBuilderDropFillCyan", text, StringComparison.Ordinal);
    }

    [Fact]
    public void Theme_Defines_Builder_Presentation()
    {
        var themePath = Path.Combine(FindRepoRoot(), "src", "MFDConnect.UI", "Themes", "DarkTacticalTheme.xaml");
        var text = File.ReadAllText(themePath);

        Assert.Contains("LauncherMfdStageStyle", text, StringComparison.Ordinal);
        Assert.Contains("LayoutBuilderRailStyle", text, StringComparison.Ordinal);
        Assert.Contains("LayoutBuilderPaletteStyle", text, StringComparison.Ordinal);
        Assert.Contains("LayoutBuilderChromeStyle", text, StringComparison.Ordinal);
        Assert.Contains("LayoutBuilderPageChipStyle", text, StringComparison.Ordinal);
        Assert.Contains("LayoutBuilderFunctionChipStyle", text, StringComparison.Ordinal);
    }

    [Fact]
    public void MfdLayoutPage_Uses_Refined_Hierarchy()
    {
        var path = Path.Combine(FindRepoRoot(), "src", "MFDConnect.UI", "Views", "Launcher", "Pages", "MfdLayoutPage.xaml");
        var text = File.ReadAllText(path);

        Assert.True(
            text.Contains("015.6", StringComparison.Ordinal)
            || text.Contains("015.7", StringComparison.Ordinal)
            || text.Contains("015.8", StringComparison.Ordinal));
        Assert.Contains("Crumbs", text, StringComparison.Ordinal);
        Assert.Contains("LauncherMfdStageStyle", text, StringComparison.Ordinal);
        Assert.DoesNotContain("LayoutBuilderRailStyle", text, StringComparison.Ordinal);
        Assert.DoesNotContain("PaletteView", text, StringComparison.Ordinal);
        Assert.Contains("LayoutBuilderChromeStyle", text, StringComparison.Ordinal);
    }

    [Fact]
    public void Physical_buttons_anchor_bounded_flyouts()
    {
        var path = Path.Combine(FindRepoRoot(), "src", "MFDConnect.UI", "Views", "Launcher", "LayoutBuilder", "VirtualMfdView.xaml");
        var code = File.ReadAllText(path + ".cs");
        Assert.Contains("Place(target, b.Cap)", code, StringComparison.Ordinal);
        Assert.Contains("flyout.ShowAt(anchor)", code, StringComparison.Ordinal);
        Assert.Contains("Placement = FlyoutPlacementMode.Right", code, StringComparison.Ordinal);
        Assert.DoesNotContain("Placement = FlyoutPlacementMode.Auto", code, StringComparison.Ordinal);
        Assert.Contains("MfdOsbLabelPresentation.Create(b.Edge)", code, StringComparison.Ordinal);
        var runtime = Path.Combine(FindRepoRoot(), "src", "MFDConnect.UI", "Views", "Mfd", "Shell", "MfdOsbLabelStripView.xaml.cs");
        Assert.Contains("MfdOsbLabelPresentation.Create(_edge)", File.ReadAllText(runtime), StringComparison.Ordinal);
        Assert.Contains("size.Height", code, StringComparison.Ordinal);
        Assert.DoesNotContain("ActiveProfileLabel", File.ReadAllText(path), StringComparison.Ordinal);
        // 015.3 forbade drag. V2 Layout / Key Bindings moves an assignment by drag,
        // still bounded to the current editor location and non-reserved keys.
        Assert.Contains("target.CanDrag = target.AllowDrop = true;", code, StringComparison.Ordinal);
        Assert.Contains("ReferenceEquals(editor.Location, drag.Location)", code, StringComparison.Ordinal);
        Assert.Contains("to.Reserved", code, StringComparison.Ordinal);
        Assert.Contains("await _model!.Editor.AssignAsync(b.Hid, drag.Function);", code, StringComparison.Ordinal);
    }

    [Fact]
    public void Behaviour_Unchanged_Layout_Defaults()
    {
        using var provider = BuildProvider();
        var layout = provider.GetRequiredService<MfdLayoutViewModel>();
        Assert.Equal(MfdLayoutBuilderWorkMode.Pages, layout.WorkMode);
        Assert.Equal(CarrierAceHidLayout.PeripheralSlotCount, layout.DropSlots.Count);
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
