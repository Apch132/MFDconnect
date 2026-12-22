namespace MFDConnect.UI.Tests;

/// <summary>007.1 — HUD MIL: FLIR OSB label remains visible while the mode is OFF.</summary>
public sealed class HudFlirOffOsbLabel0071Tests
{
    [Fact]
    public void Hud_Off_ShowsConfiguredFlirOsbLabel_WithoutChangingWhotBhotTag()
    {
        var root = FindRepoRoot();
        var workspace = File.ReadAllText(Path.Combine(root, "src", "MFDConnect.UI", "Views", "Mfd", "MfdWorkspaceView.xaml.cs"));
        Assert.Contains("hud.ViewModel.Flir == HudFlirMode.Off", workspace, StringComparison.Ordinal);
        Assert.Contains("Title = \"FLIR\"", workspace, StringComparison.Ordinal);
        Assert.Contains("ActionLabel = \"FLIR\"", workspace, StringComparison.Ordinal);
        Assert.Contains("MfdNavigationFunctionIds.HudFlir", workspace, StringComparison.Ordinal);
        Assert.Contains("ApplyOsbSurface(_surface)", workspace, StringComparison.Ordinal);

        var flir = File.ReadAllText(Path.Combine(root, "src", "MFDConnect.UI", "Views", "Mfd", "Hud", "HudSymbologyView.Flir.cs"));
        Assert.Contains("if (vm.Flir == HudFlirMode.Off) { StopFlir(); return; }", flir, StringComparison.Ordinal);
        Assert.Contains("ModeText.Text = \"FLIR\\n\" + vm.FlirLabel;", flir, StringComparison.Ordinal);

        var hud = File.ReadAllText(Path.Combine(root, "src", "MFDConnect.UI", "ViewModels", "Mfd", "HudPageViewModel.cs"));
        Assert.Contains("HudFlirMode.WhiteHot => \"WHOT\"", hud, StringComparison.Ordinal);
        Assert.Contains("HudFlirMode.BlackHot => \"BHOT\"", hud, StringComparison.Ordinal);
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

        throw new InvalidOperationException("Repo root not found.");
    }
}
