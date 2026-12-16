using MFDConnect.Shared.Contracts;
using MFDConnect.Shared.Models.Keymap;

namespace MFDConnect.Core.Keymap;

/// <summary>
/// Runtime catalogue projected from a validated Keymap definition.
/// Maintains a rebuildable binding cache invalidated on profile lifecycle events (013.3).
/// Exposes FunctionIds only — never page or UI wiring.
/// </summary>
public sealed class KeymapRuntimeCatalog : IKeymapRuntimeCatalog, IDisposable
{
    private readonly IKeymapRuntimeService _runtime;
    private readonly IKeymapResolver _resolver;
    private readonly IKeymapRuntimeProfileManager? _profiles;
    private readonly object _cacheGate = new();

    private Dictionary<PhysicalInputId, KeymapBinding>? _globalBindingsByPhysicalId;
    private string? _cachedProfileId;
    private bool _disposed;

    public KeymapRuntimeCatalog(
        IKeymapRuntimeService runtime,
        IKeymapResolver resolver,
        IKeymapRuntimeProfileManager? profiles = null)
    {
        _runtime = runtime ?? throw new ArgumentNullException(nameof(runtime));
        _resolver = resolver ?? throw new ArgumentNullException(nameof(resolver));
        _profiles = profiles;

        if (_profiles is not null)
        {
            _profiles.ProfileChanged += OnProfileLifecycle;
            _profiles.ProfileReloaded += OnProfileLifecycle;
            _profiles.FallbackActivated += OnProfileLifecycle;
            _profiles.ReloadFailed += OnProfileLifecycle;
        }

        RebuildCache();
    }

    public bool IsReady =>
        _profiles is { IsShutdown: true }
            ? false
            : _runtime.IsLoaded && _runtime.Validation.IsValid;

    public string ActiveProfileId => _runtime.ActiveProfile.Id.Value;

    public IReadOnlyList<PhysicalInputDescriptor> PhysicalInputs => _runtime.Definition.PhysicalInputs;

    public IReadOnlyList<KeymapBinding> Bindings => _runtime.ActiveProfile.Bindings;

    public KeymapLoadDiagnostics Diagnostics => _runtime.Diagnostics;

    public bool TryGetBinding(PhysicalInputId physicalInputId, out KeymapBinding binding)
    {
        EnsureCache();
        lock (_cacheGate)
        {
            if (_globalBindingsByPhysicalId is not null
                && _globalBindingsByPhysicalId.TryGetValue(physicalInputId, out binding!))
            {
                return true;
            }
        }

        binding = null!;
        return false;
    }

    public KeymapResolutionResult Resolve(
        PhysicalInputId physicalInputId,
        string? activePageId = null,
        string? activeSubPageId = null) =>
        _resolver.Resolve(_runtime.Definition, physicalInputId, activePageId, activeSubPageId);

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        if (_profiles is not null)
        {
            _profiles.ProfileChanged -= OnProfileLifecycle;
            _profiles.ProfileReloaded -= OnProfileLifecycle;
            _profiles.FallbackActivated -= OnProfileLifecycle;
            _profiles.ReloadFailed -= OnProfileLifecycle;
        }
    }

    private void OnProfileLifecycle(object? sender, KeymapProfileLifecycleEventArgs e)
    {
        if (e.Kind is KeymapProfileLifecycleKind.ReloadFailed && !e.Result.Succeeded && !e.Result.RolledBack)
        {
            InvalidateCache();
            return;
        }

        RebuildCache();
    }

    private void EnsureCache()
    {
        var activeId = _runtime.IsLoaded ? _runtime.Definition.ActiveProfileId.Value : null;
        lock (_cacheGate)
        {
            if (_globalBindingsByPhysicalId is not null
                && string.Equals(_cachedProfileId, activeId, StringComparison.OrdinalIgnoreCase))
            {
                return;
            }
        }

        RebuildCache();
    }

    private void InvalidateCache()
    {
        lock (_cacheGate)
        {
            _globalBindingsByPhysicalId = null;
            _cachedProfileId = null;
        }
    }

    private void RebuildCache()
    {
        if (!_runtime.IsLoaded || !_runtime.Validation.IsValid)
        {
            InvalidateCache();
            return;
        }

        var profile = _runtime.ActiveProfile;
        var map = new Dictionary<PhysicalInputId, KeymapBinding>();
        foreach (var binding in profile.Bindings)
        {
            if (!binding.Context.IsGlobal)
            {
                continue;
            }

            map.TryAdd(binding.PhysicalInputId, binding);
        }

        lock (_cacheGate)
        {
            _globalBindingsByPhysicalId = map;
            _cachedProfileId = profile.Id.Value;
        }
    }
}
