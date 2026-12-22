using MFDConnect.Shared.Models.Mfd;
using MFDConnect.Shared.Models.LayoutBuilder;
using System.Text.Json;
using MFDConnect.Shared.Contracts;
using MFDConnect.Shared.Models.Hardware;

namespace MFDConnect.Core.Navigation;

// Selector memory only. Assignments are part of Layout.
public sealed class CivilSettings
{
    private sealed record Settings(bool Sync, bool? Last, Dictionary<string, bool> Modes);

    private readonly string _path;
    private readonly object _gate = new();
    private Settings _settings = new(false, null, new());
    private bool? _session;
    public static CivilSettings Current { get; } = new(Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "MFDConnect", "civil-display.json"));

    public CivilSettings(string path)
    {
        _path = Path.GetFullPath(path);
        try
        {
            if (File.Exists(_path) && JsonSerializer.Deserialize<Settings>(File.ReadAllText(_path))
                is { Modes: not null } loaded)
                _settings = loaded;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
        { System.Diagnostics.Trace.WriteLine(ex); }
    }

    public bool Synchronized { get { lock (_gate) return _settings.Sync; } }
    public bool Configure(bool sync)
    {
        lock (_gate)
        {
            var next = _settings with { Sync = sync };
            if (!Save(next)) return false;
            if (sync != _settings.Sync) _session = null;
            _settings = next;
        }

        return true;
    }

    // The differ delivers transitions only. A late reader joining a synchronized
    // session must not overwrite an earlier physical selection.
    public void Observe(string id, SwitchLogicalPosition position, bool baseline,
        IMfdNavigationEndpointRegistry registry)
    {
        lock (_gate)
        {
            if (!registry.TryGet(id, out var endpoint) || endpoint is not ICivilEndpoint origin) return;
            bool? selected = position switch
            {
                SwitchLogicalPosition.Position1 => true,
                SwitchLogicalPosition.Position3 => false,
                _ => null
            };
            if (!baseline && !selected.HasValue) return;
            var sync = _settings.Sync;
            var active = selected ?? (sync ? _settings.Last : null) ?? _settings.Modes.GetValueOrDefault(id);
            if (sync && baseline && _session.HasValue) active = _session.Value;
            if (sync && (selected.HasValue || _session.HasValue)) _session = active;
            var dirty = false;
            void Set(string key, ICivilEndpoint target)
            {
                if (!_settings.Modes.TryGetValue(key, out var prior) || prior != active)
                {
                    _settings.Modes[key] = active;
                    dirty = true;
                }
                target.SelectPosition(active ? SwitchLogicalPosition.Position1 : SwitchLogicalPosition.Position3);
            }
            Set(id, origin);
            if (sync)
            {
                if (_settings.Last != active) { _settings = _settings with { Last = active }; dirty = true; }
                foreach (var key in registry.RegisteredInstanceIds)
                    if (key != id && registry.TryGet(key, out var peer) && peer is ICivilEndpoint other)
                        Set(key, other);
            }
            if (dirty) Save(_settings);
        }
    }

    private bool Save(Settings value)
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(_path)!);
            File.WriteAllText(_path + ".tmp", JsonSerializer.Serialize(value));
            File.Move(_path + ".tmp", _path, true);
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        { System.Diagnostics.Trace.WriteLine(ex); return false; }
    }
}
