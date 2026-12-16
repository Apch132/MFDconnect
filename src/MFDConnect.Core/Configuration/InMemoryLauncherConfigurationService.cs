using System.Diagnostics;
using MFDConnect.Shared;
using MFDConnect.Shared.Contracts;
using MFDConnect.Shared.Models.Configuration;

namespace MFDConnect.Core.Configuration;

/// <summary>
/// Launcher configuration service. Owns the in-memory model; optional store is a persistence adapter only.
/// </summary>
public sealed class InMemoryLauncherConfigurationService : ILauncherConfigurationService
{
    private readonly object _gate = new();
    private readonly ILauncherConfigurationStore? _store;
    private LauncherConfiguration _current = null!;
    private ConfigurationValidationResult _validation = null!;
    private LauncherConfigurationLoadStatus _lastLoadStatus;
    private string? _lastPersistenceMessage;

    public InMemoryLauncherConfigurationService()
        : this(store: null, initial: null)
    {
    }

    public InMemoryLauncherConfigurationService(LauncherConfiguration initial)
        : this(store: null, initial: initial)
    {
    }

    public InMemoryLauncherConfigurationService(ILauncherConfigurationStore store)
        : this(store, initial: null)
    {
        ArgumentNullException.ThrowIfNull(store);
    }

    private InMemoryLauncherConfigurationService(ILauncherConfigurationStore? store, LauncherConfiguration? initial)
    {
        _store = store;

        if (initial is not null)
        {
            _current = CloneImmutable(initial);
            _validation = LauncherConfigurationValidator.Validate(_current);
            _lastLoadStatus = LauncherConfigurationLoadStatus.Loaded;
            _lastPersistenceMessage = null;
            return;
        }

        if (_store is null)
        {
            _current = CloneImmutable(LauncherConfigurationFactory.CreateDefault());
            _validation = LauncherConfigurationValidator.Validate(_current);
            _lastLoadStatus = LauncherConfigurationLoadStatus.NotFound;
            _lastPersistenceMessage = "No persistence store attached; using in-memory default.";
            return;
        }

        ApplyLoadResult(_store.Load(), persistRecovery: true);
    }

    public LauncherConfiguration Current
    {
        get
        {
            lock (_gate)
            {
                return _current;
            }
        }
    }

    public ConfigurationValidationResult Validation
    {
        get
        {
            lock (_gate)
            {
                return _validation;
            }
        }
    }

    public LauncherConfigurationLoadStatus LastLoadStatus
    {
        get
        {
            lock (_gate)
            {
                return _lastLoadStatus;
            }
        }
    }

    public string? LastPersistenceMessage
    {
        get
        {
            lock (_gate)
            {
                return _lastPersistenceMessage;
            }
        }
    }

    public event EventHandler? ConfigurationChanged;

    public ConfigurationValidationResult Validate()
    {
        lock (_gate)
        {
            _validation = LauncherConfigurationValidator.Validate(_current);
            return _validation;
        }
    }

    public void Save()
    {
        if (_store is null)
        {
            return;
        }

        LauncherConfiguration snapshot;
        lock (_gate)
        {
            snapshot = _current;
        }

        _store.Save(snapshot);
    }

    public void Reset()
    {
        _store?.Reset();

        EventHandler? handlers;
        LauncherConfiguration snapshot;
        lock (_gate)
        {
            _current = CloneImmutable(LauncherConfigurationFactory.CreateDefault());
            _validation = LauncherConfigurationValidator.Validate(_current);
            _lastLoadStatus = LauncherConfigurationLoadStatus.NotFound;
            _lastPersistenceMessage = "Configuration reset to factory default.";
            snapshot = _current;
            handlers = ConfigurationChanged;
        }

        try
        {
            _store?.Save(snapshot);
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"[MFDConnect] Failed to persist reset configuration: {ex.Message}");
            lock (_gate)
            {
                _lastPersistenceMessage = $"Reset applied in memory; persist failed: {ex.Message}";
            }
        }

        handlers?.Invoke(this, EventArgs.Empty);
    }

    public MfdInstanceId AddInstance(string displayName)
    {
        var name = NormalizeName(displayName, "MFD");
        var id = MfdInstanceId.CreateNew();

        Mutate(cfg =>
        {
            var order = cfg.Instances.Count == 0 ? 0 : cfg.Instances.Max(i => i.DisplayOrder) + 1;
            var instance = new MfdInstanceConfiguration(
                Id: id,
                DisplayName: name,
                DisplayOrder: order,
                IsEnabled: true,
                DisplayTargetId: null,
                HardwareTargetId: null,
                Calibration: D1CalibrationConfiguration.Nominal,
                InitialDestination: new InitialDestinationConfiguration(DestinationKind.Page, "home", "Home"),
                UxProfileOverrideId: null);

            return cfg with { Instances = Append(cfg.Instances, instance) };
        });

        return id;
    }

    public bool RemoveInstance(MfdInstanceId instanceId) =>
        Mutate(cfg =>
        {
            if (cfg.Instances.All(i => i.Id != instanceId))
            {
                return null;
            }

            return cfg with { Instances = cfg.Instances.Where(i => i.Id != instanceId).ToList().AsReadOnly() };
        });

    public bool RenameInstance(MfdInstanceId instanceId, string displayName)
    {
        var name = NormalizeName(displayName, rejectEmpty: true);
        if (name is null)
        {
            return false;
        }

        return UpdateInstance(instanceId, i => i with { DisplayName = name });
    }

    public bool SetInstanceEnabled(MfdInstanceId instanceId, bool isEnabled) =>
        UpdateInstance(instanceId, i => i with { IsEnabled = isEnabled });

    public bool AssociateDisplay(MfdInstanceId instanceId, DisplayTargetId? displayTargetId) =>
        Mutate(cfg =>
        {
            if (cfg.Instances.All(i => i.Id != instanceId))
            {
                return null;
            }

            if (displayTargetId is { } targetId
                && cfg.DisplayTargets.All(t => t.Id != targetId))
            {
                return null;
            }

            var instances = cfg.Instances
                .Select(i =>
                {
                    if (i.Id == instanceId)
                    {
                        var nextMode = i.DisplayMode;
                        // Seed mode only on first association — never silently flip after the user saved a choice.
                        if (displayTargetId is { } tid && i.DisplayTargetId is null)
                        {
                            var target = cfg.DisplayTargets.First(t => t.Id == tid);
                            nextMode = SuggestDisplayMode(target);
                        }

                        return i with { DisplayTargetId = displayTargetId, DisplayMode = nextMode };
                    }

                    // One configured display target may bind to only one instance.
                    if (displayTargetId is not null && i.DisplayTargetId == displayTargetId)
                    {
                        return i with { DisplayTargetId = null };
                    }

                    return i;
                })
                .ToList()
                .AsReadOnly();

            return cfg with { Instances = instances };
        });

    public bool AssociateHardware(MfdInstanceId instanceId, HardwareTargetId? hardwareTargetId) =>
        Mutate(cfg =>
        {
            if (cfg.Instances.All(i => i.Id != instanceId))
            {
                return null;
            }

            if (hardwareTargetId is { } targetId
                && cfg.HardwareTargets.All(t => t.Id != targetId))
            {
                return null;
            }

            var instances = cfg.Instances
                .Select(i =>
                {
                    if (i.Id == instanceId)
                    {
                        return i with { HardwareTargetId = hardwareTargetId };
                    }

                    if (hardwareTargetId is not null && i.HardwareTargetId == hardwareTargetId)
                    {
                        return i with { HardwareTargetId = null };
                    }

                    return i;
                })
                .ToList()
                .AsReadOnly();

            return cfg with { Instances = instances };
        });

    public bool SetCalibration(MfdInstanceId instanceId, D1CalibrationConfiguration calibration)
    {
        ArgumentNullException.ThrowIfNull(calibration);
        if (calibration.Width <= 0 || calibration.Height <= 0)
        {
            return false;
        }

        return UpdateInstance(instanceId, i => i with { Calibration = calibration });
    }

    public bool SetDisplayMode(MfdInstanceId instanceId, MfdDisplayMode displayMode) =>
        UpdateInstance(instanceId, i => i with { DisplayMode = displayMode });

    public bool SetInitialDestination(MfdInstanceId instanceId, InitialDestinationConfiguration destination)
    {
        ArgumentNullException.ThrowIfNull(destination);
        if (string.IsNullOrWhiteSpace(destination.Key))
        {
            return false;
        }

        return UpdateInstance(instanceId, i => i with { InitialDestination = destination });
    }

    public bool SetActiveUxProfile(UxProfileId profileId) =>
        Mutate(cfg =>
        {
            if (cfg.UxProfiles.All(p => p.Id != profileId))
            {
                return null;
            }

            return cfg with { ActiveUxProfileId = profileId };
        });

    public bool UpdateUxProfile(UxProfileConfiguration profile)
    {
        ArgumentNullException.ThrowIfNull(profile);
        if (string.IsNullOrWhiteSpace(profile.Name))
        {
            return false;
        }

        return Mutate(cfg =>
        {
            if (cfg.UxProfiles.All(p => p.Id != profile.Id))
            {
                return null;
            }

            var profiles = cfg.UxProfiles
                .Select(p => p.Id == profile.Id ? profile : p)
                .ToList()
                .AsReadOnly();
            return cfg with { UxProfiles = profiles };
        });
    }

    public DisplayTargetId AddDisplayTarget(DisplayTargetConfiguration target)
    {
        ArgumentNullException.ThrowIfNull(target);
        var id = string.IsNullOrWhiteSpace(target.Id.Value) ? DisplayTargetId.CreateNew() : target.Id;
        var normalized = target with
        {
            Id = id,
            DisplayName = NormalizeName(target.DisplayName, "Display")!,
        };

        Mutate(cfg => cfg with { DisplayTargets = Append(cfg.DisplayTargets, normalized) });
        return id;
    }

    public DisplayTargetId UpsertDisplayTarget(DisplayTargetConfiguration target)
    {
        ArgumentNullException.ThrowIfNull(target);

        if (string.IsNullOrWhiteSpace(target.ExternalId))
        {
            return AddDisplayTarget(target);
        }

        DisplayTargetId? existingId = null;
        Mutate(cfg =>
        {
            var match = cfg.DisplayTargets.FirstOrDefault(t =>
                string.Equals(t.ExternalId, target.ExternalId, StringComparison.OrdinalIgnoreCase));
            if (match is null)
            {
                var id = string.IsNullOrWhiteSpace(target.Id.Value) ? DisplayTargetId.CreateNew() : target.Id;
                existingId = id;
                var inserted = target with
                {
                    Id = id,
                    DisplayName = NormalizeName(target.DisplayName, "Display")!,
                };
                return cfg with { DisplayTargets = Append(cfg.DisplayTargets, inserted) };
            }

            existingId = match.Id;
            var updated = target with
            {
                Id = match.Id,
                DisplayName = NormalizeName(target.DisplayName, match.DisplayName)!,
            };
            var list = cfg.DisplayTargets.Select(t => t.Id == match.Id ? updated : t).ToList().AsReadOnly();
            return cfg with { DisplayTargets = list };
        });

        return existingId ?? throw new InvalidOperationException("UpsertDisplayTarget failed to resolve identity.");
    }

    public bool RemoveDisplayTarget(DisplayTargetId displayTargetId) =>
        Mutate(cfg =>
        {
            if (cfg.DisplayTargets.All(t => t.Id != displayTargetId))
            {
                return null;
            }

            var instances = cfg.Instances
                .Select(i => i.DisplayTargetId == displayTargetId ? i with { DisplayTargetId = null } : i)
                .ToList()
                .AsReadOnly();
            var targets = cfg.DisplayTargets.Where(t => t.Id != displayTargetId).ToList().AsReadOnly();
            return cfg with { Instances = instances, DisplayTargets = targets };
        });

    public HardwareTargetId AddHardwareTarget(HardwareTargetConfiguration target)
    {
        ArgumentNullException.ThrowIfNull(target);
        var id = string.IsNullOrWhiteSpace(target.Id.Value) ? HardwareTargetId.CreateNew() : target.Id;
        var normalized = target with
        {
            Id = id,
            DisplayName = NormalizeName(target.DisplayName, "Hardware")!,
        };

        Mutate(cfg => cfg with { HardwareTargets = Append(cfg.HardwareTargets, normalized) });
        return id;
    }

    public HardwareTargetId UpsertHardwareTarget(HardwareTargetConfiguration target)
    {
        ArgumentNullException.ThrowIfNull(target);

        if (string.IsNullOrWhiteSpace(target.ExternalId))
        {
            return AddHardwareTarget(target);
        }

        HardwareTargetId? existingId = null;
        Mutate(cfg =>
        {
            var match = cfg.HardwareTargets.FirstOrDefault(t =>
                string.Equals(t.ExternalId, target.ExternalId, StringComparison.OrdinalIgnoreCase));
            if (match is null)
            {
                var id = string.IsNullOrWhiteSpace(target.Id.Value) ? HardwareTargetId.CreateNew() : target.Id;
                existingId = id;
                var inserted = target with
                {
                    Id = id,
                    DisplayName = NormalizeName(target.DisplayName, "Hardware")!,
                };
                return cfg with { HardwareTargets = Append(cfg.HardwareTargets, inserted) };
            }

            existingId = match.Id;
            var updated = target with
            {
                Id = match.Id,
                DisplayName = NormalizeName(target.DisplayName, match.DisplayName)!,
            };
            var list = cfg.HardwareTargets.Select(t => t.Id == match.Id ? updated : t).ToList().AsReadOnly();
            return cfg with { HardwareTargets = list };
        });

        return existingId ?? throw new InvalidOperationException("UpsertHardwareTarget failed to resolve identity.");
    }

    public bool RemoveHardwareTarget(HardwareTargetId hardwareTargetId) =>
        Mutate(cfg =>
        {
            if (cfg.HardwareTargets.All(t => t.Id != hardwareTargetId))
            {
                return null;
            }

            var instances = cfg.Instances
                .Select(i => i.HardwareTargetId == hardwareTargetId ? i with { HardwareTargetId = null } : i)
                .ToList()
                .AsReadOnly();
            var targets = cfg.HardwareTargets.Where(t => t.Id != hardwareTargetId).ToList().AsReadOnly();
            return cfg with { Instances = instances, HardwareTargets = targets };
        });

    public LauncherConfigurationNormalizationResult Normalize()
    {
        LauncherConfigurationNormalizationResult result;
        EventHandler? handlers;
        lock (_gate)
        {
            var normalized = LauncherConfigurationNormalizer.Normalize(_current);
            result = new LauncherConfigurationNormalizationResult(
                normalized.RemovedDisplayDuplicates,
                normalized.RemovedHardwareDuplicates,
                normalized.RenamedLegacyDemo,
                normalized.LogMessage);

            if (normalized.RemovedDisplayDuplicates == 0
                && normalized.RemovedHardwareDuplicates == 0
                && !normalized.RenamedLegacyDemo)
            {
                return result;
            }

            _current = CloneImmutable(normalized.Configuration);
            _validation = LauncherConfigurationValidator.Validate(_current);
            if (!string.IsNullOrWhiteSpace(normalized.LogMessage))
            {
                _lastPersistenceMessage = normalized.LogMessage;
            }

            handlers = ConfigurationChanged;
        }

        handlers?.Invoke(this, EventArgs.Empty);
        Save();
        return result;
    }

    public FunctionBindingId AddFunctionBinding(string functionId, string physicalCommandId)
    {
        if (string.IsNullOrWhiteSpace(functionId) || string.IsNullOrWhiteSpace(physicalCommandId))
        {
            throw new ArgumentException("Function and physical command ids are required.");
        }

        var id = FunctionBindingId.CreateNew();
        Mutate(cfg =>
        {
            var binding = new FunctionBindingConfiguration(id, functionId.Trim(), physicalCommandId.Trim());
            return cfg with { FunctionBindings = Append(cfg.FunctionBindings, binding) };
        });
        return id;
    }

    public bool RemoveFunctionBinding(FunctionBindingId bindingId) =>
        Mutate(cfg =>
        {
            if (cfg.FunctionBindings.All(b => b.Id != bindingId))
            {
                return null;
            }

            return cfg with { FunctionBindings = cfg.FunctionBindings.Where(b => b.Id != bindingId).ToList().AsReadOnly() };
        });

    private void ApplyLoadResult(LauncherConfigurationLoadResult result, bool persistRecovery)
    {
        switch (result.Status)
        {
            case LauncherConfigurationLoadStatus.Loaded when result.Configuration is not null:
            {
                var validation = LauncherConfigurationValidator.Validate(result.Configuration);
                if (validation.IsEditableValid)
                {
                    // Valid or editable-but-not-launchable → accept, then repair duplicates.
                    var repaired = LauncherConfigurationNormalizer.Normalize(result.Configuration);
                    var message = result.Message;
                    if (repaired.LogMessage is not null)
                    {
                        message = string.IsNullOrWhiteSpace(message)
                            ? repaired.LogMessage
                            : $"{message} | {repaired.LogMessage}";
                    }

                    SetState(repaired.Configuration, LauncherConfigurationLoadStatus.Loaded, message);
                    if (persistRecovery
                        && _store is not null
                        && (repaired.RemovedDisplayDuplicates > 0
                            || repaired.RemovedHardwareDuplicates > 0
                            || repaired.RenamedLegacyDemo))
                    {
                        try
                        {
                            _store.Save(_current);
                            _lastPersistenceMessage = (message ?? string.Empty) + " Normalized configuration persisted.";
                        }
                        catch (Exception ex)
                        {
                            Debug.WriteLine($"[MFDConnect] Failed to persist normalized configuration: {ex.Message}");
                        }
                    }

                    return;
                }

                var recoveryMessage =
                    $"Loaded configuration failed structural validation; default recreated. {result.Message}";
                RecoverWithDefault(LauncherConfigurationLoadStatus.Invalid, recoveryMessage, persistRecovery);
                return;
            }

            case LauncherConfigurationLoadStatus.NotFound:
                SetState(
                    LauncherConfigurationFactory.CreateDefault(),
                    LauncherConfigurationLoadStatus.NotFound,
                    result.Message);
                return;

            case LauncherConfigurationLoadStatus.UnknownVersion:
                // Preserve the on-disk document for a future migrator; do not overwrite.
                SetState(
                    LauncherConfigurationFactory.CreateDefault(),
                    LauncherConfigurationLoadStatus.UnknownVersion,
                    result.Message);
                Debug.WriteLine($"[MFDConnect] {result.Message}");
                return;

            case LauncherConfigurationLoadStatus.Corrupted:
            case LauncherConfigurationLoadStatus.Invalid:
            default:
                RecoverWithDefault(
                    result.Status == LauncherConfigurationLoadStatus.Invalid
                        ? LauncherConfigurationLoadStatus.Invalid
                        : LauncherConfigurationLoadStatus.Corrupted,
                    result.Message ?? "Configuration unusable; default recreated.",
                    persistRecovery);
                return;
        }
    }

    private void RecoverWithDefault(
        LauncherConfigurationLoadStatus status,
        string message,
        bool persistRecovery)
    {
        Debug.WriteLine($"[MFDConnect] {message}");
        SetState(LauncherConfigurationFactory.CreateDefault(), status, message);

        if (!persistRecovery || _store is null)
        {
            return;
        }

        try
        {
            _store.Save(_current);
            _lastPersistenceMessage = message + " Default persisted.";
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"[MFDConnect] Failed to persist recovered default: {ex.Message}");
            _lastPersistenceMessage = message + $" Persist failed: {ex.Message}";
        }
    }

    private void SetState(
        LauncherConfiguration configuration,
        LauncherConfigurationLoadStatus status,
        string? message)
    {
        _current = CloneImmutable(configuration);
        _validation = LauncherConfigurationValidator.Validate(_current);
        _lastLoadStatus = status;
        _lastPersistenceMessage = message;
    }

    private bool UpdateInstance(MfdInstanceId instanceId, Func<MfdInstanceConfiguration, MfdInstanceConfiguration> updater) =>
        Mutate(cfg => ReplaceInstance(cfg, instanceId, updater));

    private static LauncherConfiguration? ReplaceInstance(
        LauncherConfiguration cfg,
        MfdInstanceId instanceId,
        Func<MfdInstanceConfiguration, MfdInstanceConfiguration> updater)
    {
        var index = cfg.Instances.ToList().FindIndex(i => i.Id == instanceId);
        if (index < 0)
        {
            return null;
        }

        var list = cfg.Instances.ToList();
        list[index] = updater(list[index]);
        return cfg with { Instances = list.AsReadOnly() };
    }

    private bool Mutate(Func<LauncherConfiguration, LauncherConfiguration?> mutation)
    {
        EventHandler? handlers;
        lock (_gate)
        {
            var next = mutation(_current);
            if (next is null)
            {
                return false;
            }

            _current = CloneImmutable(next);
            _validation = LauncherConfigurationValidator.Validate(_current);
            handlers = ConfigurationChanged;
        }

        handlers?.Invoke(this, EventArgs.Empty);
        return true;
    }

    private static IReadOnlyList<T> Append<T>(IReadOnlyList<T> source, T item)
    {
        var list = source.ToList();
        list.Add(item);
        return list.AsReadOnly();
    }

    private static LauncherConfiguration CloneImmutable(LauncherConfiguration source) =>
        source with
        {
            UxProfiles = source.UxProfiles.ToList().AsReadOnly(),
            Instances = source.Instances.ToList().AsReadOnly(),
            DisplayTargets = source.DisplayTargets.ToList().AsReadOnly(),
            HardwareTargets = source.HardwareTargets.ToList().AsReadOnly(),
            FunctionBindings = source.FunctionBindings.ToList().AsReadOnly(),
        };

    private static string NormalizeName(string? displayName, string fallback)
    {
        var trimmed = displayName?.Trim();
        return string.IsNullOrWhiteSpace(trimmed) ? fallback : trimmed;
    }

    private static string? NormalizeName(string? displayName, bool rejectEmpty)
    {
        var trimmed = displayName?.Trim();
        if (string.IsNullOrWhiteSpace(trimmed))
        {
            return rejectEmpty ? null : trimmed;
        }

        return trimmed;
    }

    /// <summary>
    /// Seeds PhysicalD1 when expected geometry matches nominal D1; otherwise DesktopFallback.
    /// Only used on first association — never overwrites an explicit saved mode later.
    /// </summary>
    internal static MfdDisplayMode SuggestDisplayMode(DisplayTargetConfiguration target)
    {
        if (target.ExpectedWidth == D1Geometry.PhysicalWidth
            && target.ExpectedHeight == D1Geometry.PhysicalHeight)
        {
            return MfdDisplayMode.PhysicalD1;
        }

        return MfdDisplayMode.DesktopFallback;
    }
}
