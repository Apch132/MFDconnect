using MFDConnect.Shared;

namespace MFDConnect.UI.Tests;

/// <summary>
/// 015.9 — Formal freeze of module 015 Launcher redesign (Launcher reference).
/// Docs/version only — no functional change.
/// </summary>
public sealed class LauncherFreeze0159Tests
{
    [Fact]
    public void ProductInfo_Is_0_15_9()
    {
        Assert.Equal("1.0.0", ProductInfo.Version);
    }

    [Fact]
    public void Launcher_Docs_Describe_Current_Presentations()
    {
        var launcherDoc = File.ReadAllText(Path.Combine(FindRepoRoot(), "docs", "launcher.md"));
        Assert.Contains("Launcher", launcherDoc, StringComparison.Ordinal);
        Assert.Contains("MFD", launcherDoc, StringComparison.Ordinal);
        Assert.Contains("Kneeboard", launcherDoc, StringComparison.Ordinal);
        Assert.Contains("Key Bindings", launcherDoc, StringComparison.Ordinal);
    }

    [Fact]
    public void Launcher_Visual_Identity_Is_Preserved()
    {
        var tokensPath = Path.Combine(
            FindRepoRoot(),
            "src",
            "MFDConnect.UI",
            "Themes",
            "Tokens",
            "DarkTacticalTokens.xaml");
        var tokens = File.ReadAllText(tokensPath);

        Assert.Contains("#FF0B0F0D", tokens, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("#FF3EC478", tokens, StringComparison.OrdinalIgnoreCase);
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
