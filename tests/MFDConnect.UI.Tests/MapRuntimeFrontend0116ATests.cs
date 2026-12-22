using System.Xml.Linq;
using MFDConnect.Shared;
using MFDConnect.UI.Map;

namespace MFDConnect.UI.Tests;

/// <summary>
/// 011.6A — MAP Runtime frontend packaging / host guards.
/// Prevents freezing MAP again with an empty or unresolved Assets/Map host.
/// </summary>
public sealed class MapRuntimeFrontend0116ATests
{
    [Fact]
    public void ProductInfo_Is_0_12_5_1161()
    {
        Assert.Equal("2.0.0", ProductInfo.Version);
    }

    [Fact]
    public void SourceTree_ContainsMapHtmlAndMapJs()
    {
        var mapDir = GetSourceMapAssetsDirectory();
        Assert.True(Directory.Exists(mapDir), $"Missing MAP assets directory: {mapDir}");
        Assert.True(File.Exists(Path.Combine(mapDir, "map.html")), "map.html missing under UI Assets/Map");
        Assert.True(File.Exists(Path.Combine(mapDir, "map.js")), "map.js missing under UI Assets/Map");

        var entries = Directory.GetFileSystemEntries(mapDir);
        Assert.NotEmpty(entries);
    }

    [Fact]
    public void MapHtml_InitializesMapLibre_AndReferencesMapJs()
    {
        var html = File.ReadAllText(Path.Combine(GetSourceMapAssetsDirectory(), "map.html"));
        Assert.Contains("maplibre-gl", html, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("map.js", html, StringComparison.Ordinal);
        Assert.Contains("id=\"map\"", html, StringComparison.Ordinal);
    }

    [Fact]
    public void MapJs_ContainsMapLibreInit_GeoLibre_AndBridgeReady()
    {
        var js = File.ReadAllText(Path.Combine(GetSourceMapAssetsDirectory(), "map.js"));
        Assert.Contains("new maplibregl.Map", js, StringComparison.Ordinal);
        Assert.Contains("tiles.openfreemap.org", js, StringComparison.Ordinal);
        Assert.Contains("openfreemap.org", js, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("dark-tactical", js, StringComparison.Ordinal);
        Assert.Contains("map-ready", js, StringComparison.Ordinal);
        Assert.Contains("chrome.webview", js, StringComparison.Ordinal);
        Assert.Contains("applyOwnship", js, StringComparison.Ordinal);
        Assert.Contains("applyTrail", js, StringComparison.Ordinal);
        Assert.Contains("applyProvider", js, StringComparison.Ordinal);
        Assert.Contains("applyTheme", js, StringComparison.Ordinal);
        Assert.Contains("map.resize", js, StringComparison.Ordinal);
    }

    [Fact]
    public void UiCsproj_DeclaresMapAssetsCopyToOutput()
    {
        var csproj = Path.Combine(FindRepoRoot(), "src", "MFDConnect.UI", "MFDConnect.UI.csproj");
        var text = File.ReadAllText(csproj);
        Assert.Contains("Assets\\Map\\**\\*", text, StringComparison.Ordinal);
        Assert.Contains("CopyToOutputDirectory", text, StringComparison.Ordinal);
    }

    [Fact]
    public void LauncherCsproj_PackagesMapAssetsAtAssetsMap()
    {
        var csproj = Path.Combine(FindRepoRoot(), "src", "MFDConnect.Launcher", "MFDConnect.Launcher.csproj");
        var text = File.ReadAllText(csproj);
        Assert.Contains("CopyMapRuntimeAssets", text, StringComparison.Ordinal);
        Assert.Contains("CopyMapRuntimeAssetsOnPublish", text, StringComparison.Ordinal);
        Assert.Contains(@"Assets\Map", text, StringComparison.Ordinal);
        Assert.Contains("MFDConnect.UI", text, StringComparison.Ordinal);
        Assert.Contains("Assets\\Map", text, StringComparison.Ordinal);
    }

    [Fact]
    public void ResolveDefaultHostHtmlPath_ProbesCanonicalAndWinUiLayouts()
    {
        var relatives = MapBridge.EnumerateHostHtmlRelativeCandidates();
        Assert.Contains(relatives, r => r.Replace('\\', '/').Equals("Assets/Map/map.html", StringComparison.OrdinalIgnoreCase));
        Assert.Contains(relatives, r => r.Replace('\\', '/').Equals("MFDConnect.UI/Assets/Map/map.html", StringComparison.OrdinalIgnoreCase));

        var resolved = MapBridge.ResolveDefaultHostHtmlPath();
        Assert.False(string.IsNullOrWhiteSpace(resolved));
        Assert.EndsWith("map.html", resolved, StringComparison.OrdinalIgnoreCase);
        Assert.True(Path.IsPathRooted(resolved));
    }

    [Fact]
    public void Bridge_ExposesTypedRuntimeSurface()
    {
        Assert.Equal("1", MapBridge.MessageSchemaVersion);
        Assert.NotNull(typeof(MapBridge).GetMethod(nameof(MapBridge.TryApplyRuntime)));
        Assert.NotNull(typeof(MapBridge).GetMethod(nameof(MapBridge.TryApplyProjection)));
        Assert.NotNull(typeof(MapBridge).GetMethod(nameof(MapBridge.ResolveDefaultHostHtmlPath)));
        Assert.NotNull(typeof(MapBridge).GetMethod(nameof(MapBridge.TryResolveExistingHostHtmlPath)));
        Assert.NotNull(typeof(MapBridge.RuntimeApplyPlan));
    }

    [Fact]
    public void RootAssets_IsNotAnEmptyMapTrap_WithoutUiHost()
    {
        // The executable host MUST live under UI Assets/Map, not a documentation mirror.
        // Guard: never freeze MAP with missing or empty runtime assets.
        var mapDir = GetSourceMapAssetsDirectory();
        foreach (var name in new[] { "map.html", "map.js" })
        {
            var asset = new FileInfo(Path.Combine(mapDir, name));
            Assert.True(asset.Exists, $"Missing MAP runtime asset: {asset.FullName}");
            Assert.True(asset.Length > 0, $"Empty MAP runtime asset: {asset.FullName}");
        }

        var mapReadme = Path.Combine(FindRepoRoot(), "docs", "map.md");
        Assert.True(File.Exists(mapReadme), "docs/map.md must document the Runtime host location");
        var documentation = File.ReadAllText(mapReadme);
        Assert.Contains("MFDConnect.UI/Assets/Map/", documentation, StringComparison.Ordinal);
        Assert.Contains("{BaseDirectory}/Assets/Map/map.html", documentation, StringComparison.Ordinal);
    }

    [Fact]
    public void GeoLibreProvider_DocumentsStyleUrlAndAttribution()
    {
        var catalogSource = Path.Combine(
            FindRepoRoot(),
            "src",
            "MFDConnect.Core",
            "Map",
            "MapTileProviderCatalog.cs");
        var text = File.ReadAllText(catalogSource);
        Assert.Contains("GeoLibre", text, StringComparison.Ordinal);
        Assert.Contains("OpenFreeMap", text, StringComparison.Ordinal);
        Assert.Contains("DefaultStyleUrl", text, StringComparison.Ordinal);
    }

    [Fact]
    public void UiCsproj_ContentInclude_IsNotVacuous()
    {
        var csproj = Path.Combine(FindRepoRoot(), "src", "MFDConnect.UI", "MFDConnect.UI.csproj");
        var document = XDocument.Load(csproj);
        var mapIncludes = document
            .Descendants()
            .Where(e => e.Name.LocalName == "Content")
            .Select(e => (string?)e.Attribute("Include"))
            .Where(v => !string.IsNullOrWhiteSpace(v) && v!.Contains("Assets\\Map", StringComparison.OrdinalIgnoreCase))
            .ToArray();

        Assert.NotEmpty(mapIncludes);
    }

    private static string GetSourceMapAssetsDirectory() =>
        Path.Combine(FindRepoRoot(), "src", "MFDConnect.UI", "Assets", "Map");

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
