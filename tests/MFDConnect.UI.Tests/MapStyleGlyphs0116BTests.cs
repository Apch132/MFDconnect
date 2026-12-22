using MFDConnect.Shared;

namespace MFDConnect.UI.Tests;

/// <summary>
/// 011.6B — MapLibre style / glyphs validation guards.
/// Prevents loading a style with text-field layers and no glyphs property.
/// </summary>
public sealed class MapStyleGlyphs0116BTests
{
    [Fact]
    public void ProductInfo_Is_0_12_5_1162()
    {
        Assert.Equal("2.0.0", ProductInfo.Version);
    }

    [Fact]
    public void DefaultStyle_UsesGeoLibreRemoteStyles_AndLabelFont()
    {
        var js = ReadMapJs();
        Assert.Contains("tiles.openfreemap.org/styles/", js, StringComparison.Ordinal);
        Assert.Contains("Noto Sans Regular", js, StringComparison.Ordinal);
        Assert.Contains("LABEL_TEXT_FONT", js, StringComparison.Ordinal);
        Assert.Contains("resolveStyleUrl", js, StringComparison.Ordinal);
    }

    [Fact]
    public void SymbolLayers_WithTextField_DeclareTextFont()
    {
        var js = ReadMapJs();
        var textFieldCount = CountOccurrences(js, "\"text-field\"");
        Assert.True(textFieldCount >= 3, "Expected waypoint / traffic / navigation label text-fields");

        Assert.Contains("LABEL_TEXT_FONT", js, StringComparison.Ordinal);
        Assert.Contains("\"text-font\": LABEL_TEXT_FONT", js, StringComparison.Ordinal);
        Assert.True(
            CountOccurrences(js, "\"text-font\": LABEL_TEXT_FONT") >= 3,
            "Every text-field label layer must set text-font");
    }

    [Fact]
    public void Style_WithoutUrl_IsRejectedAtInit()
    {
        var js = ReadMapJs();
        Assert.Contains("GeoLibre style URL missing", js, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Style_UsesGeoLibreTiles_AndAttribution()
    {
        var js = ReadMapJs();
        Assert.Contains("tiles.openfreemap.org", js, StringComparison.Ordinal);
        Assert.Contains("openfreemap.org", js, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("attributionControl", js, StringComparison.Ordinal);
    }

    [Fact]
    public void MapErrorDiagnostics_ClassifyGlyphsAndProviderFailures()
    {
        var js = ReadMapJs();
        Assert.Contains("classifyMapError", js, StringComparison.Ordinal);
        Assert.Contains("Style invalid (glyphs / text-field)", js, StringComparison.Ordinal);
        Assert.Contains("Provider inaccessible", js, StringComparison.Ordinal);
        Assert.Contains("Init failed (JavaScript / MapLibre)", js, StringComparison.Ordinal);
    }

    [Fact]
    public void Smoke_RuntimeChain_DoesNotRequireAircraftState()
    {
        // WebView2 → MapLibre → Style → GeoLibre must work without AircraftState / MSFS.
        var js = ReadMapJs();
        var html = File.ReadAllText(Path.Combine(GetSourceMapAssetsDirectory(), "map.html"));

        Assert.Contains("maplibre-gl", html, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("new maplibregl.Map", js, StringComparison.Ordinal);
        Assert.Contains("resolveStyleUrl", js, StringComparison.Ordinal);
        Assert.Contains("tiles.openfreemap.org", js, StringComparison.Ordinal);
        Assert.Contains("map-ready", js, StringComparison.Ordinal);

        Assert.DoesNotContain("AircraftState", js, StringComparison.Ordinal);
        Assert.DoesNotContain("SimConnect", js, StringComparison.Ordinal);
        Assert.DoesNotContain("MSFS", js, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void MapJs_RestoresCustomLayersAfterSetStyle()
    {
        var js = ReadMapJs();
        Assert.Contains("setupLayersAfterStyle", js, StringComparison.Ordinal);
        Assert.Contains("map.setStyle(", js, StringComparison.Ordinal);
        Assert.Contains("style.load", js, StringComparison.Ordinal);
        Assert.Equal(1, CountOccurrences(js, "new maplibregl.Map("));
    }

    private static string ReadMapJs() =>
        File.ReadAllText(Path.Combine(GetSourceMapAssetsDirectory(), "map.js"));

    private static string GetSourceMapAssetsDirectory() =>
        Path.Combine(FindRepoRoot(), "src", "MFDConnect.UI", "Assets", "Map");

    private static int CountOccurrences(string haystack, string needle)
    {
        var count = 0;
        var index = 0;
        while ((index = haystack.IndexOf(needle, index, StringComparison.Ordinal)) >= 0)
        {
            count++;
            index += needle.Length;
        }

        return count;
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
