using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using MFDConnect.Shared.Contracts;

namespace MFDConnect.Persistence.Stores;

/// <summary>Separate document. Never migrate, reset or overwrite an unreadable profile.</summary>
public sealed class FileAircraftIconStore : IAircraftIconStore
{
    private sealed record Entry(IconScope Scope, int Ownship, int Traffic, Dictionary<string,string> Overrides);
    private sealed record Document(int Version, List<Entry> Entries);
    private readonly string _path;
    private readonly object _gate = new();
    private Document _current = new(1, []);
    public string? Error { get; }
    public event Action? Changed;

    private static string Key(string? title) =>
        string.IsNullOrWhiteSpace(title) ? "" :
        Regex.Replace(title.Normalize(NormalizationForm.FormC).Trim(), @"\s+", " ").ToUpperInvariant();

    private static bool ValidId(string? id) => id is not null &&
        Regex.IsMatch(id, @"\A(?:helicopter|(?:pack|generic)-[a-zA-Z0-9_ .()+-]{1,96})\z");

    public FileAircraftIconStore(string path)
    {
        _path = Path.GetFullPath(path);
        try { _current = Load(); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or JsonException)
        { Error = e.Message; }
    }

    private Document Load()
    {
        if (!File.Exists(_path)) return new(1, []);
        var doc = JsonSerializer.Deserialize<Document>(File.ReadAllText(_path));
        if (doc is not { Version: 1, Entries: not null } ||
            doc.Entries.Any(e => e is null || e.Ownship is < 50 or > 200 || e.Traffic is < 50 or > 200 ||
                e.Overrides is null || e.Overrides.Any(o => Key(o.Key) != o.Key || !ValidId(o.Value))) ||
            doc.Entries.Select(e => e.Scope).Distinct().Count() != doc.Entries.Count)
            throw new JsonException("Invalid aircraft icon preferences. Original file preserved.");
        return doc;
    }

    public AircraftIcons Read(IconScope scope, string? title)
    {
        lock (_gate)
        {
            var entry = _current.Entries.Find(x => x.Scope == scope);
            return entry is null ? new() : new(entry.Overrides.GetValueOrDefault(Key(title)), entry.Ownship, entry.Traffic);
        }
    }

    public void Save(IconScope scope, string? title, AircraftIcons preferences)
    {
        var key = Key(title);
        if (Error != null) throw new InvalidOperationException(Error);
        if (preferences.Ownship is < 50 or > 200 || preferences.Traffic is < 50 or > 200 ||
            (preferences.OverrideId is not null && (key.Length == 0 || !ValidId(preferences.OverrideId))))
            throw new ArgumentException("Expected 50–200% and a valid icon and aircraft title.");
        lock (_gate)
        {
            var next = Load();
            var overrides = next.Entries.Find(e => e.Scope == scope)?.Overrides ?? new();
            if (preferences.OverrideId is string id) overrides[key] = id;
            else if (key.Length != 0) overrides.Remove(key);
            next.Entries.RemoveAll(e => e.Scope == scope);
            next.Entries.Add(new(scope, preferences.Ownship, preferences.Traffic, overrides));
            Directory.CreateDirectory(Path.GetDirectoryName(_path)!);
            var temp = _path + Guid.NewGuid().ToString("N") + ".tmp";
            try
            {
                File.WriteAllText(temp, JsonSerializer.Serialize(next));
                File.Move(temp, _path, true);
                _current = next;
            }
            finally { File.Delete(temp); }
        }
        Changed?.Invoke();
    }
}
