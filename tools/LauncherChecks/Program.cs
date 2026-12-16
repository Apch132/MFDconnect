using System.Xml.Linq;
using MFDConnect.UI.ViewModels.Launcher;
using MFDConnect.UI.Views.Launcher;

// Run from the repository root. Never read or change the user's saved settings.
var temp = Directory.CreateTempSubdirectory("launcher-checks-");
try
{
    string path = Path.Combine(temp.FullName, "view.json");
    var prefs = new LauncherPreferences(path);
    Check(!prefs.Kneeboard && prefs.At(2).X == 744, "Default layout");
    prefs.Arrange([new(5, 88), new(60, 40), new(3, 3)]);
    prefs.Select(true);
    var restored = new LauncherPreferences(path);
    Check(restored.Kneeboard && restored.At(1).Y == 40, "Reload preferences");
    restored.Arrange([]);
    Check(restored.At(2).X == 744 && restored.Kneeboard, "Reset only positions");
    restored.ArrangeById(new Dictionary<string, LauncherPreferences.Position> { ["mfd-a"] = new(20, 40), ["mfd-b"] = new(120, 80) });
    restored.ArrangeById(new Dictionary<string, LauncherPreferences.Position> { ["mfd-b"] = new(240, 160) });
    var keyed = new LauncherPreferences(path);
    Check(keyed.PositionFor("mfd-a", 5)?.X == 20 && keyed.PositionFor("mfd-b", 0)?.X == 240,
        "Positions follow stable MFD identity, including removed/restored instances");
    Check(keyed.PositionFor("new-mfd", 0) == null, "New MFD has no inherited position");
    keyed.SelectClassic();
    var classic = new LauncherPreferences(path);
    Check(classic.Classic && !classic.Kneeboard && classic.PositionFor("mfd-a", 5)?.X == 20,
        "Classic persists without changing display positions");
    classic.Select(true);
    Check(new LauncherPreferences(path).Kneeboard && !new LauncherPreferences(path).Classic, "Switch back from Classic");
    File.WriteAllText(path, "{");
    var invalid = new LauncherPreferences(path);
    Check(invalid.Warning.Length > 0 && !invalid.Kneeboard, "Malformed JSON");

    File.Copy("src/MFDConnect.UI/Assets/Map/aircraft-library.js", Path.Combine(temp.FullName, "aircraft-library.js"));
    var catalog = SymbolCatalog.Load(temp.FullName);
    Check(catalog.Resolve("F-16", "airplane") == "generic-fighter", "Fighter");
    Check(catalog.Resolve("C 130", "airplane") == "generic-propeller", "Transport");
    Check(catalog.Resolve("UH-60", "helicopter") == "helicopter", "Rotorcraft");
    Check(catalog.Resolve(null, "airplane") == "generic-airplane", "Unknown");
    foreach (var svg in catalog.Images.Values)
        if (svg != null) XDocument.Load(new MemoryStream(svg));

    SwitchChecks.Run();
    var root = "src/MFDConnect.UI/Views/Launcher";
    var shell = XDocument.Load(Path.Combine(root, "LauncherView.xaml"));
    Check(shell.Descendants().Where(e => e.Name.LocalName == "Button").Select(e => (string?)e.Attribute("Click"))
        .Order().SequenceEqual(new[] { "ClassicStart_Click", "ClassicStop_Click", "Guard_Click", "Power_Click" }), "Classic and guarded session controls");
    var art = "src/MFDConnect.UI/Assets/Launcher";
    foreach (var file in new[] { "bezel.jpg", "mount.jpg", "unit.png", "guard.png", "socket.png", "toggle.png", "osb.png" })
    {
        byte[] bytes = File.ReadAllBytes(Path.Combine(art, file));
        bool png = file.EndsWith(".png", StringComparison.Ordinal);
        Check(png ? bytes.AsSpan().StartsWith(new byte[]{137,80,78,71,13,10,26,10}) :
            bytes.AsSpan().StartsWith(new byte[]{255,216,255}), file);
    }
    var settings = XDocument.Load(Path.Combine(root, "Pages", "LauncherSettingsPage.xaml"));
    Check(settings.Descendants().Count(e => e.Name.LocalName == "Viewbox" &&
        (string?)e.Attribute("IsHitTestVisible") == "False") == 3, "Three read-only presentation previews");
    var pages = Directory.GetFiles(Path.Combine(root, "Pages"), "*.xaml");
    foreach (var page in pages.Append(Path.Combine(root, "LauncherView.xaml")))
    {
        var doc = XDocument.Load(page);
        Check(!doc.Descendants().Any(e => e.Name.LocalName.Contains("WebView")), page);
    }
    Check(pages.Length >= 7, "Seven pages");
    Console.WriteLine("Launcher preferences, local symbols and XAML structure passed.");
}
finally { temp.Delete(true); }

static void Check(bool success, string scenario)
{
    if (!success) throw new InvalidOperationException(scenario);
}
