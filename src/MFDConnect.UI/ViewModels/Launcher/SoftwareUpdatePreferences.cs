using System.Text.Json;
using MFDConnect.Shared.Updates;

namespace MFDConnect.UI.ViewModels.Launcher;

public sealed class SoftwareUpdatePreferences
{
    private readonly string _fileName;
    private SoftwareUpdatePreferencesState _value = SoftwareUpdatePreferencesState.Defaults;

    public SoftwareUpdatePreferences() : this(null) { }

    public SoftwareUpdatePreferences(string? fileName)
    {
        _fileName = fileName ?? Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "MFDConnect", "software-updates.json");
        try
        {
            if (File.Exists(_fileName) &&
                JsonSerializer.Deserialize<SoftwareUpdatePreferencesState>(File.ReadAllText(_fileName)) is { } saved)
                _value = saved.Normalized();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
        {
            Warning = ex.Message;
            _value = SoftwareUpdatePreferencesState.Defaults;
        }
    }

    public string Warning { get; private set; } = "";
    public SoftwareUpdatePreferencesState Current => _value;

    public void Save(SoftwareUpdatePreferencesState next)
    {
        _value = next.Normalized();
        try
        {
            AtomicFile.WriteAllText(_fileName, JsonSerializer.Serialize(_value));
            Warning = "";
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Warning = ex.Message;
        }
    }
}
