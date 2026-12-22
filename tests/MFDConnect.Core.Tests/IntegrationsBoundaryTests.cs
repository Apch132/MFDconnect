using System.Xml.Linq;
using MFDConnect.Shared;

namespace MFDConnect.Core.Tests;

/// <summary>
/// Integrations boundary checks hosted in Core.Tests because Smart App Control
/// (0x800711C7) blocks loading MFDConnect.Integrations.Tests.dll on some hosts.
/// </summary>
public sealed class IntegrationsBoundaryTests
{
    [Fact]
    public void Integrations_ProjectReferencesSharedOnly_AmongMfdProjects()
    {
        var repoRoot = FindRepoRoot();
        var csproj = Path.Combine(repoRoot, "src", "MFDConnect.Integrations", "MFDConnect.Integrations.csproj");
        Assert.True(File.Exists(csproj), $"Missing project file: {csproj}");

        var document = XDocument.Load(csproj);
        var mfdRefs = document
            .Descendants()
            .Where(e => e.Name.LocalName == "ProjectReference")
            .Select(e => (string?)e.Attribute("Include"))
            .Where(i => !string.IsNullOrWhiteSpace(i))
            .Select(i => Path.GetFileNameWithoutExtension(i!.Replace('\\', '/')))
            .Where(name => name.StartsWith("MFDConnect.", StringComparison.Ordinal))
            .ToArray();

        Assert.Equal(["MFDConnect.Shared"], mfdRefs);
    }

    [Fact]
    public void Shared_ProductInfo_IsAvailable()
    {
        Assert.Equal("MFDConnect", ProductInfo.Name);
        Assert.Equal("2.0.0", ProductInfo.Version);
    }

    private static string FindRepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null)
        {
            if (File.Exists(Path.Combine(dir.FullName, "src", "MFDConnect.sln"))
                && Directory.Exists(Path.Combine(dir.FullName, "src")))
            {
                return dir.FullName;
            }

            dir = dir.Parent;
        }

        throw new InvalidOperationException("Repository root not found from test base directory.");
    }
}
