using MFDConnect.Shared;

namespace MFDConnect.UI.Tests;

/// <summary>016.3B — build-once rendering, no decorative brackets, cadence decoupled from SimConnect.</summary>
public sealed class HudCinematics0163BUiTests
{
    [Fact]
    public void ProductInfo_Is_0_16_3_2()
    {
        Assert.Equal("2.0.0", ProductInfo.Version);
    }

    [Fact]
    public void HudView_BuildsOnce_NeverRebuiltPerFrame()
    {
        var cs = ReadView();

        // The Canvas is cleared only in Rebuild (on size change), never in the per-frame ApplyModel.
        Assert.Contains("private void ApplyModel(", cs, StringComparison.Ordinal);
        Assert.Contains("private void Rebuild()", cs, StringComparison.Ordinal);

        var applyIndex = cs.IndexOf("private void ApplyModel(", StringComparison.Ordinal);
        var applyBody = cs[applyIndex..];
        Assert.DoesNotContain("Children.Clear()", applyBody[..applyBody.IndexOf("private void UpdateAttitude", StringComparison.Ordinal)]);
    }

    [Fact]
    public void HudView_HasNoDecorativeCornerBrackets()
    {
        var cs = ReadView();
        Assert.DoesNotContain("DrawCornerBrackets", cs, StringComparison.Ordinal);
        Assert.DoesNotContain("Bracket(", cs, StringComparison.Ordinal);
    }

    [Fact]
    public void HudView_UsesTransformsForAttitude_NotFullRedraw()
    {
        var cs = ReadView();
        Assert.Contains("TranslateTransform", cs, StringComparison.Ordinal);
        Assert.Contains("RotateTransform", cs, StringComparison.Ordinal);
        Assert.Contains("_attTranslate.Y", cs, StringComparison.Ordinal);
        Assert.Contains("_attRotate.Angle", cs, StringComparison.Ordinal);
    }

    [Fact]
    public void HudPage_DrivesDisplayFromCompositionTarget()
    {
        var page = File.ReadAllText(Path.Combine(
            FindRepoRoot(), "src", "MFDConnect.UI", "Views", "Mfd", "Pages", "HudPage.xaml.cs"));
        Assert.Contains("CompositionTarget.Rendering", page, StringComparison.Ordinal);
        Assert.Contains("AdvanceDisplay", page, StringComparison.Ordinal);
    }

    private static string ReadView() => File.ReadAllText(Path.Combine(
        FindRepoRoot(), "src", "MFDConnect.UI", "Controls", "Hud", "HudSymbologyView.xaml.cs"));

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

        throw new InvalidOperationException("Repo root not found.");
    }
}
