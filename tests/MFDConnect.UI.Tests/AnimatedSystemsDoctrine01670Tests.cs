using MFDConnect.Shared;

namespace MFDConnect.UI.Tests;

/// <summary>
/// Current systems documentation and packaged engine art.
/// </summary>
public sealed class AnimatedSystemsDoctrine01670Tests
{
    [Fact]
    public void ProductInfo_Is_0_16_7_1()
    {
        Assert.Equal("2.0.0", ProductInfo.Version);
    }

    [Fact]
    public void Doctrine_Docs_And_Distributed_Engine_Art_Exist()
    {
        var root = FindRepoRoot();
        var doctrine = File.ReadAllText(Path.Combine(root, "docs", "Doctrine", "animated-systems.md"));
        Assert.Contains("EngineCanvas", doctrine, StringComparison.Ordinal);
        Assert.Contains("EngineMechanism", doctrine, StringComparison.Ordinal);
        Assert.Contains("HelicopterEngineLayout", doctrine, StringComparison.Ordinal);
        Assert.Contains("EngineSceneKit", doctrine, StringComparison.Ordinal);
        Assert.Contains("SystemsRenderLoop", doctrine, StringComparison.Ordinal);
        Assert.Contains("Jet", doctrine, StringComparison.Ordinal);
        Assert.Contains("Turboprop", doctrine, StringComparison.Ordinal);
        Assert.Contains("Piston", doctrine, StringComparison.Ordinal);
        var assets = Path.Combine(root, "src", "MFDConnect.UI", "Assets", "Engine");
        foreach (var name in Enumerable.Range(0, 8).SelectMany(i => new[] { $"jet{i}.jpg", $"prop{i}.jpg" }).Concat(new[] { "piston.jpg", "heli.jpg" }))
            Assert.True(File.Exists(Path.Combine(assets, name)), name);
    }

    [Fact]
    public void UiGuidelines_Reference_Current_Systems()
    {
        var path = Path.Combine(FindRepoRoot(), "docs", "Doctrine", "design-guidelines.md");
        var text = File.ReadAllText(path);
        Assert.Contains("animated-systems.md", text, StringComparison.Ordinal);
        Assert.Contains("shared presentation contracts", text, StringComparison.Ordinal);
        Assert.Contains("Do not fabricate", text, StringComparison.Ordinal);
    }

    [Fact]
    public void Documentation_Index_Tracks_Engine_And_Design_Contracts()
    {
        var text = File.ReadAllText(Path.Combine(FindRepoRoot(), "docs", "README.md"));
        Assert.Contains("2.0.0", text, StringComparison.Ordinal);
        Assert.Contains("engine.md", text, StringComparison.Ordinal);
        Assert.Contains("Doctrine/animated-systems.md", text, StringComparison.Ordinal);
        Assert.Contains("shared presentation contracts", text, StringComparison.Ordinal);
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
