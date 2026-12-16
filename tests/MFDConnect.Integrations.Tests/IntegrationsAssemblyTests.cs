using System.Xml.Linq;
using MFDConnect.Shared;

namespace MFDConnect.Integrations.Tests;

/// <summary>
/// Structural checks for Integrations. Kept for source reference; discovery is disabled
/// (<c>IsTestProject=false</c>) because Smart App Control blocks this assembly on some hosts.
/// Active coverage: <c>MFDConnect.Core.Tests.IntegrationsBoundaryTests</c>.
/// </summary>
public sealed class IntegrationsAssemblyTests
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
