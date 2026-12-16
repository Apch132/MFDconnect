using MFDConnect.Shared;
using MFDConnect.Shared.Contracts;
using MFDConnect.Shared.Models.Builder;
using MFDConnect.UI.Views.Mfd;
using MFDConnect.UI.Views.Mfd.Shell;
using MFDConnect.UI.Views.Runtime;

namespace MFDConnect.UI.Tests;

/// <summary>
/// 016.1 — Final MFD shell 768×768: permanent structure, OSB slots, no developer chrome.
/// </summary>
public sealed class MfdShell0161Tests
{
    [Fact]
    public void ProductInfo_Is_0_16_1()
    {
        Assert.Equal("1.0.0", ProductInfo.Version);
    }

    [Fact]
    public void Shell_Types_Exist()
    {
        Assert.Equal("MfdShellFrameView", typeof(MfdShellFrameView).Name);
        Assert.Equal("MfdOsbLabelStripView", typeof(MfdOsbLabelStripView).Name);
        Assert.Equal(9, MfdOsbLabelStripView.SlotCount);
        Assert.Equal(typeof(BuilderOsbEdge), typeof(MfdOsbLabelStripView).GetProperty("Edge")!.PropertyType);
    }

    [Fact]
    public void Workspace_Exposes_Shell_And_Keeps_Builder_Ctor()
    {
        var ctor = typeof(MfdWorkspaceView).GetConstructors().Single();
        var paramTypes = ctor.GetParameters().Select(p => p.ParameterType).ToArray();
        Assert.Contains(typeof(IBuilderRuntimeCatalog), paramTypes);
        Assert.Contains(typeof(IBuilderNavigationService), paramTypes);
        Assert.NotNull(typeof(MfdWorkspaceView).GetProperty("Shell"));
        Assert.Equal(typeof(MfdShellFrameView), typeof(MfdWorkspaceView).GetProperty("Shell")!.PropertyType);
    }

    [Fact]
    public void RuntimeHost_Source_Has_No_Developer_Chrome()
    {
        var xaml = File.ReadAllText(LocateUiSource(
            Path.Combine("Views", "Runtime", "MfdRuntimeHostView.xaml")));
        Assert.DoesNotContain("RuntimeStatus", xaml, StringComparison.Ordinal);
        Assert.DoesNotContain("DevelopmentBody", xaml, StringComparison.Ordinal);
        Assert.DoesNotContain("GeometryReadout", xaml, StringComparison.Ordinal);
        Assert.DoesNotContain("Waiting for functional workspace", xaml, StringComparison.Ordinal);
        Assert.DoesNotContain("InstanceTitle", xaml, StringComparison.Ordinal);
    }

    [Fact]
    public void Workspace_Source_Has_No_Developer_Header()
    {
        var xaml = File.ReadAllText(LocateUiSource(
            Path.Combine("Views", "Mfd", "MfdWorkspaceView.xaml")));
        Assert.Contains("MfdShellFrameView", xaml, StringComparison.Ordinal);
        Assert.DoesNotContain("PageTitleText", xaml, StringComparison.Ordinal);
        Assert.DoesNotContain("OsbHintText", xaml, StringComparison.Ordinal);
        Assert.DoesNotContain("InstanceIdText", xaml, StringComparison.Ordinal);
        Assert.DoesNotContain("FamilyText", xaml, StringComparison.Ordinal);
        Assert.DoesNotContain("FormatChromeHint", xaml, StringComparison.Ordinal);

        var cs = File.ReadAllText(LocateUiSource(
            Path.Combine("Views", "Mfd", "MfdWorkspaceView.xaml.cs")));
        Assert.Contains("ApplyOsbSurface", cs, StringComparison.Ordinal);
        Assert.DoesNotContain("FormatChromeHint", cs, StringComparison.Ordinal);
        Assert.DoesNotContain("InstanceIdText", cs, StringComparison.Ordinal);
    }

    [Fact]
    public void ShellFrame_Source_Has_Permanent_Structure()
    {
        var xaml = File.ReadAllText(LocateUiSource(
            Path.Combine("Views", "Mfd", "Shell", "MfdShellFrameView.xaml")));
        Assert.Contains("TopOsbStrip", xaml, StringComparison.Ordinal);
        Assert.Contains("LeftOsbStrip", xaml, StringComparison.Ordinal);
        Assert.Contains("RightOsbStrip", xaml, StringComparison.Ordinal);
        Assert.Contains("BottomOsbStrip", xaml, StringComparison.Ordinal);
        Assert.Contains("AlertHost", xaml, StringComparison.Ordinal);
        Assert.Contains("OverlayHost", xaml, StringComparison.Ordinal);
        Assert.Contains("PageHost", xaml, StringComparison.Ordinal);
        Assert.DoesNotContain("TODO", xaml, StringComparison.Ordinal);
        Assert.DoesNotContain("Fake", xaml, StringComparison.Ordinal);
    }

    [Fact]
    public void RuntimeHost_Unsubscribed_From_RuntimeStatus_Display()
    {
        var cs = File.ReadAllText(LocateUiSource(
            Path.Combine("Views", "Runtime", "MfdRuntimeHostView.xaml.cs")));
        Assert.DoesNotContain("MfdRuntimeStateHub.Changed", cs, StringComparison.Ordinal);
        Assert.DoesNotContain("ApplyRuntimeStatus", cs, StringComparison.Ordinal);
        Assert.Contains("not rendered on the MFD", cs, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Documentation_Tracks_Shell_Geometry()
    {
        var root = FindRepoRoot();
        var doc = File.ReadAllText(Path.Combine(root, "docs", "README.md"));
        Assert.Contains("1.0.0", doc, StringComparison.Ordinal);
        Assert.Contains("768 × 768", doc, StringComparison.Ordinal);
        Assert.Contains("768 × 1024", doc, StringComparison.Ordinal);
        Assert.Contains("1.0.0", File.ReadAllText(Path.Combine(root, "README.md")), StringComparison.Ordinal);
    }

    [Fact]
    public void Host_DPs_Retained_But_Not_Shown()
    {
        Assert.NotNull(typeof(MfdRuntimeHostView).GetProperty("InstanceTitle"));
        Assert.NotNull(typeof(MfdRuntimeHostView).GetProperty("GeometryReadout"));
        Assert.NotNull(typeof(MfdRuntimeHostView).GetProperty("RuntimeStatus"));
    }

    private static string LocateUiSource(string relativeUnderUi)
    {
        var path = Path.Combine(FindRepoRoot(), "src", "MFDConnect.UI", relativeUnderUi);
        Assert.True(File.Exists(path), $"Missing source: {path}");
        return path;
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
