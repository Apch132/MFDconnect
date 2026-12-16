using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace MFDConnect.UI.Views.Launcher;

// Decode local data only. No script execution or network requests in the Launcher.
internal sealed class SymbolCatalog
{
    public Dictionary<string, byte[]?> Images { get; } = new() { ["helicopter"] = null };

    public static SymbolCatalog Load(string folder)
    {
        var result = new SymbolCatalog();
        result.Read(File.ReadAllText(Path.Combine(folder, "aircraft-library.js")), "var generic", "generic-");
        var pack = Path.Combine(folder, "aircraft-pack", "pack.js");
        if (File.Exists(pack)) result.Read(File.ReadAllText(pack), "MfdAircraftPack", "pack-");
        return result;
    }

    private void Read(string data, string marker, string prefix)
    {
        int start = data.IndexOf(marker, StringComparison.Ordinal);
        int brace = start < 0 ? -1 : data.IndexOf('{', start);
        if (brace < 0) throw new InvalidDataException("Symbol data missing.");
        var reader = new Utf8JsonReader(Encoding.UTF8.GetBytes(data[brace..]));
        using var json = JsonDocument.ParseValue(ref reader);
        foreach (var entry in json.RootElement.EnumerateObject())
        {
            if (!Regex.IsMatch(entry.Name, @"^[a-zA-Z0-9_ .()+-]{1,96}$") ||
                entry.Value.ValueKind != JsonValueKind.String || entry.Value.GetString() is not string uri ||
                !uri.StartsWith("data:image/svg+xml", StringComparison.Ordinal)) continue;
            var parts = uri.Split(',', 2);
            if (parts.Length != 2) continue;
            Images[prefix + entry.Name] = parts[0].EndsWith(";base64", StringComparison.OrdinalIgnoreCase)
                ? Convert.FromBase64String(parts[1]) : Encoding.UTF8.GetBytes(Uri.UnescapeDataString(parts[1]));
        }
    }

    private static string Normalize(string s) => Regex.Replace(s.ToUpperInvariant(), "[^A-Z0-9]+", " ").Trim();

    public string Resolve(string? title, string kind)
    {
        string text = Normalize(title ?? "");
        var codes = Images.Keys.Where(k => k.StartsWith("pack-", StringComparison.Ordinal)).Select(k => k[5..])
            .Concat(Aliases.Keys).Concat(Categories.Keys).Distinct().Where(k => k != "Unidentified" && k != "CVN-65")
            .OrderByDescending(k => k.Length).ToArray();
        string? match = codes.FirstOrDefault(k => Normalize(k) == text) ??
            codes.SelectMany(k => (Aliases.GetValueOrDefault(k) ?? Array.Empty<string>()).Prepend(k)
                .Select(alias => (Code: k, Label: Normalize(alias))))
            .Where(x => x.Label.Length >= 3).OrderByDescending(x => x.Label.Length)
            .FirstOrDefault(x => (" " + text + " ").Contains(" " + x.Label + " ", StringComparison.Ordinal)).Code;
        if (match != null && Images.ContainsKey("pack-" + match)) return "pack-" + match;
        string category = Categories.GetValueOrDefault(match ?? "") ?? Category(text.Replace(" ", ""), kind);
        if (Representatives.TryGetValue(category, out var code) && Images.ContainsKey("pack-" + code)) return "pack-" + code;
        if (category is "helicopter" or "militaryhelicopter") return "helicopter";
        return "generic-" + Fallback.GetValueOrDefault(category, "airplane");
    }

    // Snapshot of the bundled MAP resolver. Keep the two inventories in sync.
    private static readonly Dictionary<string, string[]> Aliases = new()
    {
        ["RFAL"] = ["RAFALE"],
        ["F16"] = ["F 16", "FIGHTING FALCON", "VIPER"],
        ["F15"] = ["F 15", "STRIKE EAGLE"],
        ["F18H"] = ["F A 18E", "F A 18F", "F 18E", "F 18F", "SUPER HORNET"],
        ["F18S"] = ["F A 18C", "F A 18D", "F 18C", "F 18D", "HORNET"],
        ["F22"] = ["F 22", "RAPTOR"],
        ["F35"] = ["F 35", "LIGHTNING II"],
        ["A10"] = ["A 10", "THUNDERBOLT II"],
        ["EUFI"] = ["EUROFIGHTER", "TYPHOON"],
        ["MIRA"] = ["MIRAGE 2000"],
        ["MRF1"] = ["MIRAGE F1"],
        ["SB39"] = ["GRIPEN", "JAS 39"],
        ["A400"] = ["A400M", "A400 M", "ATLAS"],
        ["C130"] = ["C 130", "HERCULES"],
        ["C17"] = ["C 17", "GLOBEMASTER III"],
        ["C5M"] = ["C 5M", "C 5", "GALAXY"],
        ["C160"] = ["C 160", "TRANSALL"],
        ["C295"] = ["C 295"],
        ["CN35"] = ["CN 235"],
        ["H60"] = ["UH 60", "HH 60", "MH 60", "BLACK HAWK", "BLACKHAWK", "SEAHAWK"],
        ["H47"] = ["CH 47", "MH 47", "CHINOOK"],
        ["H64"] = ["AH 64", "APACHE"],
        ["NH90"] = ["NH 90"],
        ["TIGR"] = ["TIGER", "TIGRE", "EC 665"],
        ["GAZL"] = ["GAZELLE", "SA 342"],
        ["UH1"] = ["UH 1", "HUEY"],
        ["MI24"] = ["MI 24", "HIND"],
        ["LYNX"] = ["LYNX"],
        ["EC35"] = ["H135", "H 135", "EC 135"],
        ["EC45"] = ["H145", "H 145", "EC 145"],
        ["R44"] = ["ROBINSON R44", "R 44"],
        ["V22 slow"] = ["V22", "V 22", "OSPREY"],
        ["TOR slow"] = ["TORNADO", "PANAVIA TORNADO"],
        ["B1 slow"] = ["B1", "B 1", "LANCER"],
        ["B52"] = ["B 52", "STRATOFORTRESS"],
        ["A20N"] = ["A320NEO", "A320 NEO"],
        ["A21N"] = ["A321NEO", "A321 NEO"],
        ["A320"] = ["A 320"],
        ["A321"] = ["A 321"],
        ["A388"] = ["A380", "A 380"],
        ["A359"] = ["A350 900"],
        ["A35K"] = ["A350 1000"],
        ["B738"] = ["737 800", "B737 800"],
        ["B38M"] = ["737 MAX 8", "B737 MAX 8"],
        ["B77W"] = ["777 300ER", "B777 300ER"],
        ["B789"] = ["787 9", "B787 9"],
        ["C172"] = ["CESSNA 172", "C 172", "SKYHAWK"],
        ["C208"] = ["CESSNA 208", "CARAVAN"],
        ["SR22"] = ["SR 22", "CIRRUS SR22"],
        ["P28A"] = ["PA 28", "CHEROKEE"],
        ["PC12"] = ["PC 12"],
        ["B350"] = ["KING AIR 350", "BE350"],
        ["DA42"] = ["DA 42", "DIAMOND DA42"],
    };

    private static readonly Dictionary<string, string> Categories = new()
    {
        ["F16"] = "fighter",
        ["C130"] = "militarytransport",
        ["H60"] = "militaryhelicopter",
        ["EC35"] = "helicopter",
        ["A320"] = "airliner",
        ["C750"] = "businessjet",
        ["C172"] = "generalaviation",
        ["AT75"] = "turboprop",
        ["AS21"] = "glider",
        ["V22 slow"] = "tiltrotor",
        ["Q4"] = "uav",
        ["RFAL"] = "fighter",
        ["F15"] = "fighter",
        ["F18H"] = "fighter",
        ["F18S"] = "fighter",
        ["F22"] = "fighter",
        ["F35"] = "fighter",
        ["A10"] = "fighter",
        ["EUFI"] = "fighter",
        ["MIRA"] = "fighter",
        ["MRF1"] = "fighter",
        ["SB39"] = "fighter",
        ["A4"] = "fighter",
        ["F5"] = "fighter",
        ["HAWK"] = "fighter",
        ["L159"] = "fighter",
        ["AJET"] = "fighter",
        ["M326"] = "fighter",
        ["T38"] = "fighter",
        ["A400"] = "militarytransport",
        ["C17"] = "militarytransport",
        ["C5M"] = "militarytransport",
        ["C160"] = "militarytransport",
        ["C295"] = "militarytransport",
        ["CN35"] = "militarytransport",
        ["AN12"] = "militarytransport",
        ["AN26"] = "militarytransport",
        ["IL76"] = "militarytransport",
        ["A124"] = "militarytransport",
        ["A225"] = "militarytransport",
        ["H47"] = "militaryhelicopter",
        ["H64"] = "militaryhelicopter",
        ["NH90"] = "militaryhelicopter",
        ["TIGR"] = "militaryhelicopter",
        ["GAZL"] = "militaryhelicopter",
        ["UH1"] = "militaryhelicopter",
        ["MI24"] = "militaryhelicopter",
        ["LYNX"] = "militaryhelicopter",
        ["EC20"] = "helicopter",
        ["EC45"] = "helicopter",
        ["R44"] = "helicopter",
        ["AS32"] = "helicopter",
        ["AS65"] = "helicopter",
        ["S61"] = "helicopter",
        ["C208"] = "generalaviation",
        ["SR22"] = "generalaviation",
        ["P28A"] = "generalaviation",
        ["DA42"] = "generalaviation",
        ["PA46"] = "generalaviation",
        ["DO27"] = "generalaviation",
        ["PC12"] = "turboprop",
        ["B350"] = "turboprop",
        ["AT45"] = "turboprop",
        ["DH8C"] = "turboprop",
        ["DH8D"] = "turboprop",
        ["A19N"] = "airliner",
        ["A20N"] = "airliner",
        ["A21N"] = "airliner",
        ["A318"] = "airliner",
        ["A319"] = "airliner",
        ["A321"] = "airliner",
        ["A332"] = "airliner",
        ["A333"] = "airliner",
        ["A359"] = "airliner",
        ["A35K"] = "airliner",
        ["A388"] = "airliner",
        ["B738"] = "airliner",
        ["B38M"] = "airliner",
        ["B739"] = "airliner",
        ["B744"] = "airliner",
        ["B748"] = "airliner",
        ["B77W"] = "airliner",
        ["B789"] = "airliner",
        ["E170"] = "airliner",
        ["E195"] = "airliner",
        ["CRJ9"] = "airliner",
        ["C25B"] = "businessjet",
        ["FA7X"] = "businessjet",
        ["GLF6"] = "businessjet",
        ["LJ35"] = "businessjet",
        ["E35L"] = "businessjet",
    };

    private static readonly Dictionary<string, string> Representatives = new()
    {
        ["fighter"] = "F16",
        ["militarytransport"] = "C130",
        ["militaryhelicopter"] = "H60",
        ["helicopter"] = "EC35",
        ["airliner"] = "A320",
        ["businessjet"] = "C750",
        ["generalaviation"] = "C172",
        ["turboprop"] = "AT75",
        ["glider"] = "AS21",
        ["tiltrotor"] = "V22 slow",
        ["uav"] = "Q4",
    };

    private static readonly Dictionary<string, string> Fallback = new()
    {
        ["fighter"] = "fighter",
        ["militarytransport"] = "propeller",
        ["airliner"] = "airplane",
        ["businessjet"] = "airplane",
        ["generalaviation"] = "propeller",
        ["turboprop"] = "propeller",
        ["glider"] = "airplane",
        ["tiltrotor"] = "propeller",
        ["uav"] = "uav",
        ["unknown"] = "airplane",
    };

    private static string Category(string text, string kind)
    {
        if (Regex.IsMatch(text, "MILITARYHELICOPTER|ATTACKHELICOPTER")) return "militaryhelicopter";
        if (Regex.IsMatch(text, "JETFIGHTER|FIGHTERJET|FIGHTER|COMBATAIRCRAFT")) return "fighter";
        if (Regex.IsMatch(text, "MILITARYTRANSPORT|MILITARYCARGO")) return "militarytransport";
        if (Regex.IsMatch(text, "TILTROTOR|CONVERTIPLANE|OSPREY")) return "tiltrotor";
        if (Regex.IsMatch(text, "HELICOPTER|ROTORCRAFT") || kind == "helicopter") return "helicopter";
        if (Regex.IsMatch(text, "AIRLINER|COMMERCIALJET|PASSENGERJET")) return "airliner";
        if (Regex.IsMatch(text, "BUSINESSJET|PRIVATEJET")) return "businessjet";
        if (Regex.IsMatch(text, "TURBOPROP")) return "turboprop";
        if (Regex.IsMatch(text, "GENERALAVIATION|LIGHTAIRCRAFT|PISTON|PROPELLER")) return "generalaviation";
        if (Regex.IsMatch(text, "GLIDER|SAILPLANE")) return "glider";
        if (Regex.IsMatch(text, "UAV|DRONE|UNMANNED")) return "uav";
        return "unknown";
    }
}
