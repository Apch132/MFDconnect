using MFDConnect.Shared;

namespace MFDConnect.UI.Tests;

/// <summary>
/// Current MFD display geometry and navigation documentation.
/// </summary>
public sealed class MfdUiDoctrine0160Tests
{
    [Fact]
    public void ProductInfo_Is_0_16_0()
    {
        Assert.Equal("1.0.0", ProductInfo.Version);
    }

    [Fact]
    public void Doctrine_Docs_Exist()
    {
        var root = FindRepoRoot();
        Assert.True(File.Exists(Path.Combine(root, "docs", "Doctrine", "mfd-design.md")));

        var vision = File.ReadAllText(Path.Combine(root, "docs", "Doctrine", "mfd-design.md"));
        Assert.Contains("768 × 768", vision, StringComparison.Ordinal);
        Assert.Contains("ENGINE", vision, StringComparison.Ordinal);
        Assert.Contains("FUEL", vision, StringComparison.Ordinal);
        Assert.Contains("ELECTRICAL", vision, StringComparison.Ordinal);
        Assert.Contains("HYDRAULICS", vision, StringComparison.Ordinal);
        Assert.Contains("768 × 1024", vision, StringComparison.Ordinal);
        Assert.Contains("y = 256", vision, StringComparison.Ordinal);
    }

    [Fact]
    public void UiGuidelines_Reference_Mfd_Geometry()
    {
        var path = Path.Combine(FindRepoRoot(), "docs", "Doctrine", "design-guidelines.md");
        var text = File.ReadAllText(path);
        Assert.Contains("mfd-design.md", text, StringComparison.Ordinal);
        Assert.Contains("contextual OSB bindings", text, StringComparison.Ordinal);
        Assert.Contains("magenta", text, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Documentation_Index_Tracks_Mfd_Design()
    {
        var text = File.ReadAllText(Path.Combine(FindRepoRoot(), "docs", "README.md"));
        Assert.Contains("1.0.0", text, StringComparison.Ordinal);
        Assert.Contains("768 × 768", text, StringComparison.Ordinal);
        Assert.Contains("Doctrine/mfd-design.md", text, StringComparison.Ordinal);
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
