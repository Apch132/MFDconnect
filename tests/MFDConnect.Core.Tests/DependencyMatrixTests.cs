using System.Xml.Linq;

namespace MFDConnect.Core.Tests;

/// <summary>
/// Validates the project dependency matrix via project files.
/// Runtime Assembly.Load is avoided: Smart App Control may block freshly built unsigned adapter DLLs.
/// </summary>
public sealed class DependencyMatrixTests
{
    private static readonly Dictionary<string, string[]> AllowedProjectReferences = new(StringComparer.Ordinal)
    {
        ["MFDConnect.Shared"] = [],
        ["MFDConnect.Core"] = ["MFDConnect.Shared"],
        ["MFDConnect.UI"] = ["MFDConnect.Core", "MFDConnect.Shared"],
        ["MFDConnect.SimConnect"] = ["MFDConnect.Shared"],
        ["MFDConnect.Hardware"] = ["MFDConnect.Shared"],
        ["MFDConnect.Integrations"] = ["MFDConnect.Shared"],
        ["MFDConnect.Persistence"] = ["MFDConnect.Shared"],
        ["MFDConnect.Configuration"] = ["MFDConnect.Shared"],
        ["MFDConnect.Launcher"] =
        [
            "MFDConnect.Shared",
            "MFDConnect.Core",
            "MFDConnect.UI",
            "MFDConnect.Configuration",
            "MFDConnect.SimConnect",
            "MFDConnect.Hardware",
            "MFDConnect.Integrations",
            "MFDConnect.Persistence",
        ],
    };

    [Fact]
    public void ProjectReferences_MatchHandoffMatrix_AndHaveNoCycles()
    {
        var repoRoot = FindRepoRoot();
        var srcRoot = Path.Combine(repoRoot, "src");

        foreach (var (projectName, allowed) in AllowedProjectReferences)
        {
            var csproj = Path.Combine(srcRoot, projectName, $"{projectName}.csproj");
            Assert.True(File.Exists(csproj), $"Missing project file: {csproj}");

            var actual = GetMfdProjectReferences(csproj)
                .OrderBy(n => n, StringComparer.Ordinal)
                .ToArray();

            var expected = allowed.OrderBy(n => n, StringComparer.Ordinal).ToArray();

            Assert.True(
                actual.All(r => allowed.Contains(r, StringComparer.Ordinal)),
                $"{projectName} has unexpected ProjectReference(s): [{string.Join(", ", actual)}]");

            Assert.Equal(expected, actual);
        }

        Assert.False(HasCycle(AllowedProjectReferences), "Dependency matrix contains a cycle.");
    }

    private static IReadOnlyList<string> GetMfdProjectReferences(string csprojPath)
    {
        var document = XDocument.Load(csprojPath);
        var includes = document
            .Descendants()
            .Where(e => e.Name.LocalName == "ProjectReference")
            .Select(e => (string?)e.Attribute("Include"))
            .Where(i => !string.IsNullOrWhiteSpace(i))
            .Select(i => Path.GetFileNameWithoutExtension(i!.Replace('\\', '/')))
            .Where(name => name.StartsWith("MFDConnect.", StringComparison.Ordinal))
            .Distinct(StringComparer.Ordinal)
            .ToArray();

        return includes;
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

    private static bool HasCycle(IReadOnlyDictionary<string, string[]> graph)
    {
        var visiting = new HashSet<string>(StringComparer.Ordinal);
        var visited = new HashSet<string>(StringComparer.Ordinal);

        bool Dfs(string node)
        {
            if (visiting.Contains(node))
            {
                return true;
            }

            if (!visited.Add(node))
            {
                return false;
            }

            visiting.Add(node);
            foreach (var next in graph[node])
            {
                if (Dfs(next))
                {
                    return true;
                }
            }

            visiting.Remove(node);
            return false;
        }

        return graph.Keys.Any(Dfs);
    }
}
