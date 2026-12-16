using System.Text.Json;
using System.ComponentModel;

namespace MFDConnect.UI.ViewModels.Launcher;

public sealed class LauncherPreferences : INotifyPropertyChanged
{
    private readonly string FileName = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "MFDConnect", "launcher-view.json");
    public sealed record Position(double X, double Y);
    public sealed record Options(bool Kneeboard, Position[] Slots, Dictionary<string, Position>? MfdPositions = null, bool Classic = false);
    private Options _value = new(false, []);
    public string Warning { get; private set; } = "";
    public bool Kneeboard => _value.Kneeboard && !_value.Classic;
    public bool Classic => _value.Classic;

    public event PropertyChangedEventHandler? PropertyChanged;
    private void OnPropertyChanged(string name) => PropertyChanged?.Invoke(this, new(name));

    public LauncherPreferences() : this(null) { }

    internal LauncherPreferences(string? fileName)
    {
        if (fileName != null) FileName = fileName;
        try
        {
            if (File.Exists(FileName) && JsonSerializer.Deserialize<Options>(File.ReadAllText(FileName))
                is { Slots: not null } saved && saved.Slots.All(ValidPosition) &&
                (saved.MfdPositions == null || saved.MfdPositions.Values.All(ValidPosition)))
                _value = saved;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
        { Warning = ex.Message; }
    }

    private static bool ValidPosition(Position? p) => p != null && double.IsFinite(p.X) && double.IsFinite(p.Y) && p.X >= 0 && p.Y >= 0;
    public Position At(int index) => _value.Slots.ElementAtOrDefault(index) ?? new(index * 372, 0);
    public void Arrange(Position[] slots) => Save(_value with { Slots = slots, MfdPositions = null });

    public Position? PositionFor(string id, int legacyIndex)
    {
        if (_value.MfdPositions != null)
            return _value.MfdPositions.GetValueOrDefault(id);
        return _value.Slots.ElementAtOrDefault(legacyIndex);
    }

    // Merge rather than replace: a temporarily removed instance keeps its position.
    public void ArrangeById(IReadOnlyDictionary<string, Position> positions)
    {
        var next = _value.MfdPositions == null ? new Dictionary<string, Position>() : new(_value.MfdPositions);
        bool changed = _value.MfdPositions == null;
        foreach (var (id, position) in positions)
        {
            if (!ValidPosition(position)) continue;
            if (next.GetValueOrDefault(id) == position) continue;
            next[id] = position;
            changed = true;
        }
        if (changed) Save(_value with { Slots = [], MfdPositions = next });
    }
    public void Select(bool tablet)
    {
        Save(_value with { Kneeboard = tablet, Classic = false });
        OnPropertyChanged(nameof(Kneeboard));
        OnPropertyChanged(nameof(Classic));
    }

    public void SelectClassic()
    {
        Save(_value with { Kneeboard = false, Classic = true });
        OnPropertyChanged(nameof(Kneeboard));
        OnPropertyChanged(nameof(Classic));
    }

    private void Save(Options next)
    {
        _value = next;
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(FileName)!);
            File.WriteAllText(FileName + ".tmp", JsonSerializer.Serialize(next));
            File.Move(FileName + ".tmp", FileName, true);
            Warning = "";
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        { Warning = ex.Message; }
        OnPropertyChanged(nameof(Warning));
    }
}
