using MFDConnect.Core.Hardware;
using MFDConnect.Shared.Contracts;
using MFDConnect.Shared.Models.Configuration;
using MFDConnect.Shared.Models.Display;
using MFDConnect.Shared.Models.Hardware;

namespace MFDConnect.Core.Configuration;

/// <summary>
/// Ensures a physical Launcher path: primary MFD instance, unique D1 auto-bind, unique MFD hardware auto-bind.
/// Does not promote Probable → Confirmed. Respects existing valid Manual associations.
/// </summary>
public sealed class LauncherPhysicalSetupService
{
    private readonly ILauncherConfigurationService _configuration;
    private readonly IDisplayProvider _displayProvider;
    private readonly IHardwareProvider _hardwareProvider;

    public LauncherPhysicalSetupService(
        ILauncherConfigurationService configuration,
        IDisplayProvider displayProvider,
        IHardwareProvider hardwareProvider)
    {
        _configuration = configuration ?? throw new ArgumentNullException(nameof(configuration));
        _displayProvider = displayProvider ?? throw new ArgumentNullException(nameof(displayProvider));
        _hardwareProvider = hardwareProvider ?? throw new ArgumentNullException(nameof(hardwareProvider));
    }

    public LauncherPhysicalSetupResult Apply(bool persist = true)
    {
        var messages = new List<string>();
        var changed = false;

        var normalized = _configuration.Normalize();
        if (normalized.RemovedDisplayDuplicates > 0
            || normalized.RemovedHardwareDuplicates > 0
            || normalized.RenamedLegacyDemo)
        {
            changed = true;
            if (normalized.LogMessage is not null)
            {
                messages.Add(normalized.LogMessage);
            }
        }

        EnsurePrimaryInstance(messages, ref changed);

        var displayBound = TryAutoAssociateDisplay(messages, ref changed);
        var hardwareBound = TryAutoAssociateHardware(messages, ref changed);

        if (changed && persist)
        {
            _configuration.Save();
        }

        return new LauncherPhysicalSetupResult(
            Changed: changed,
            DisplayAssociated: displayBound,
            HardwareAssociated: hardwareBound,
            IsLaunchable: _configuration.Validation.IsLaunchable,
            Message: messages.Count == 0
                ? "No physical setup changes."
                : string.Join(' ', messages));
    }

    /// <summary>
    /// Displays discovery: create a dedicated configuration for each newly identified physical
    /// unit. Existing (including disabled) instances reserve their hardware. No display is guessed.
    /// </summary>
    public void EnsureDetectedInstances()
    {
        var groups = _hardwareProvider.GetDevices().Where(d => d.IsPresent && d.IsMfdCandidate)
            .GroupBy(HardwareAutoAssociationSelector.PhysicalUnitKey, StringComparer.OrdinalIgnoreCase);
        bool changed = false;
        foreach (var group in groups)
        {
            var device = HardwareAutoAssociationSelector.PreferAssociationInterface(group.ToList());
            var cfg = _configuration.Current;
            if (cfg.Instances.Any(i => i.HardwareTargetId is { } id &&
                cfg.HardwareTargets.FirstOrDefault(t => t.Id == id) is { } target &&
                MatchesUnit(target.ExternalId, device, group))) continue;

            int number = 1;
            while (cfg.Instances.Any(i => string.Equals(i.DisplayName, $"MFD {number}", StringComparison.OrdinalIgnoreCase))) number++;
            var instance = _configuration.AddInstance($"MFD {number}");
            var targetId = UpsertObservedHardware(device, AssociationMode.Automatic);
            _configuration.AssociateHardware(instance, targetId);
            changed = true;
        }
        if (changed) _configuration.Save();
    }

    private static bool MatchesUnit(string? externalId, ObservedHardwareDevice device,
        IEnumerable<ObservedHardwareDevice> interfaces)
    {
        if (string.IsNullOrWhiteSpace(externalId)) return false;
        return string.Equals(externalId, HardwareAutoAssociationSelector.PhysicalUnitKey(device), StringComparison.OrdinalIgnoreCase)
            || interfaces.Any(d => string.Equals(externalId, d.Id, StringComparison.OrdinalIgnoreCase))
            || (string.IsNullOrWhiteSpace(device.Identity.SerialNumber) &&
                IsSamePhysicalHardware(externalId, device, HardwareAutoAssociationSelector.PhysicalUnitKey(device)));
    }

    private void EnsurePrimaryInstance(List<string> messages, ref bool changed)
    {
        var cfg = _configuration.Current;
        if (cfg.Instances.Count == 0)
        {
            _configuration.AddInstance(LauncherConfigurationNormalizer.PrimaryInstanceDisplayName);
            messages.Add("Created primary MFD instance.");
            changed = true;
            return;
        }

        foreach (var instance in cfg.Instances)
        {
            if (!string.Equals(
                    instance.DisplayName,
                    LauncherConfigurationNormalizer.LegacyDemoDisplayName,
                    StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            if (_configuration.RenameInstance(
                    instance.Id,
                    LauncherConfigurationNormalizer.PrimaryInstanceDisplayName))
            {
                messages.Add("Renamed legacy demo instance to MFD 1.");
                changed = true;
            }
        }
    }

    private bool TryAutoAssociateDisplay(List<string> messages, ref bool changed)
    {
        var observed = _displayProvider.GetDisplays();
        var candidates = observed
            .Where(d => d.Classification is D1Classification.Confirmed or D1Classification.Probable)
            .ToList();

        if (candidates.Count == 0)
        {
            messages.Add("No Probable/Confirmed D1 observed — display auto-association skipped.");
            return false;
        }

        if (candidates.Count > 1)
        {
            messages.Add("Multiple D1 candidates — no arbitrary display auto-association.");
            return false;
        }

        var display = candidates[0];
        var cfg = _configuration.Current;

        // A disabled instance is an explicitly removed MFD. Keep its saved target reserved.
        if (cfg.Instances.Any(i => !i.IsEnabled && i.DisplayTargetId is { } tid &&
            cfg.DisplayTargets.Any(t => t.Id == tid && string.Equals(t.ExternalId, display.Id, StringComparison.OrdinalIgnoreCase))))
        {
            messages.Add("D1 reserved by a disabled MFD — auto-association skipped.");
            return false;
        }

        // Idempotent: any instance already bound to this ExternalId is fine.
        var alreadyBound = cfg.Instances.Any(i =>
            i.IsEnabled
            && i.DisplayTargetId is { } tid
            && cfg.DisplayTargets.FirstOrDefault(t => t.Id == tid) is { } linked
            && string.Equals(linked.ExternalId, display.Id, StringComparison.OrdinalIgnoreCase));

        if (alreadyBound)
        {
            // Still upsert so expected geometry stays current without creating duplicates.
            var existingId = UpsertObservedDisplay(display, AssociationMode.Automatic);
            _ = existingId;
            return true;
        }

        var instance = SelectInstanceForDisplayAutoBind(cfg, display.Id);
        if (instance is null)
        {
            messages.Add("All enabled instances have a protected Manual display association — skipped.");
            return false;
        }

        var targetId = UpsertObservedDisplay(display, AssociationMode.Automatic);
        if (!_configuration.AssociateDisplay(instance.Id, targetId))
        {
            messages.Add($"Failed to auto-associate display {display.WindowsDisplayLabel}.");
            return false;
        }

        _ = _configuration.SetDisplayMode(instance.Id, MfdDisplayMode.PhysicalD1);

        messages.Add($"Auto-associated {instance.DisplayName} → {display.WindowsDisplayLabel} ({display.Classification}).");
        changed = true;
        return true;
    }

    private bool TryAutoAssociateHardware(List<string> messages, ref bool changed)
    {
        var selection = HardwareAutoAssociationSelector.SelectUniqueMfdCandidate(_hardwareProvider.GetDevices());
        if (selection.Device is null)
        {
            messages.Add(selection.Message);
            return false;
        }

        if (selection.InterfaceCount > 1)
        {
            messages.Add(selection.Message);
        }

        var device = selection.Device;
        var cfg = _configuration.Current;
        var physicalKey = HardwareAutoAssociationSelector.PhysicalUnitKey(device);

        var interfaces = _hardwareProvider.GetDevices().Where(d => d.IsPresent &&
            string.Equals(HardwareAutoAssociationSelector.PhysicalUnitKey(d), physicalKey, StringComparison.OrdinalIgnoreCase));
        if (cfg.Instances.Any(i => !i.IsEnabled && i.HardwareTargetId is { } id &&
            cfg.HardwareTargets.Any(t => t.Id == id && MatchesUnit(t.ExternalId, device, interfaces))))
        {
            messages.Add("Hardware reserved by a disabled MFD — auto-association skipped.");
            return false;
        }

        var alreadyBound = cfg.Instances.Any(i =>
            i.IsEnabled
            && i.HardwareTargetId is { } hid
            && cfg.HardwareTargets.FirstOrDefault(t => t.Id == hid) is { } linked
            && IsSamePhysicalHardware(linked.ExternalId, device, physicalKey));

        if (alreadyBound)
        {
            var linkedMode = cfg.Instances
                .Where(i => i.IsEnabled && i.HardwareTargetId is { })
                .Select(i => cfg.HardwareTargets.FirstOrDefault(t => t.Id == i.HardwareTargetId))
                .Where(t => t is not null && IsSamePhysicalHardware(t!.ExternalId, device, physicalKey))
                .Select(t => t!.AssociationMode)
                .DefaultIfEmpty(AssociationMode.Automatic)
                .First();

            UpsertObservedHardware(
                device,
                linkedMode == AssociationMode.Manual ? AssociationMode.Manual : AssociationMode.Automatic);
            return true;
        }

        var instance = SelectInstanceForHardwareAutoBind(cfg, device.Id, physicalKey);
        if (instance is null)
        {
            messages.Add("All enabled instances have a protected Manual hardware association — skipped.");
            return false;
        }

        var targetId = UpsertObservedHardware(device, AssociationMode.Automatic);
        if (!_configuration.AssociateHardware(instance.Id, targetId))
        {
            messages.Add($"Failed to auto-associate hardware {device.Name}.");
            return false;
        }

        messages.Add($"Auto-associated {instance.DisplayName} → hardware {device.Name} ({device.Classification}).");
        changed = true;
        return true;
    }

    private static bool IsSamePhysicalHardware(
        string? linkedExternalId,
        ObservedHardwareDevice device,
        string physicalKey)
    {
        if (string.IsNullOrWhiteSpace(linkedExternalId))
        {
            return false;
        }

        if (string.Equals(linkedExternalId, device.Id, StringComparison.OrdinalIgnoreCase)
            || string.Equals(linkedExternalId, physicalKey, StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        // Same VID/PID unit even when ExternalId points at a sibling HID interface LogicalId.
        if (device.Identity.VendorId is not { } vid || device.Identity.ProductId is not { } pid)
        {
            return false;
        }

        var vidPidToken = $"{vid:X4}:{pid:X4}";
        return linkedExternalId.Contains(vidPidToken, StringComparison.OrdinalIgnoreCase);
    }

    private DisplayTargetId UpsertObservedDisplay(DisplayInfo display, AssociationMode mode)
    {
        var target = new DisplayTargetConfiguration(
            DisplayTargetId.CreateNew(),
            display.FriendlyName ?? display.Name,
            mode,
            display.Id,
            display.WindowsDisplayNumber,
            display.BoundsWidth,
            display.BoundsHeight,
            D1CalibrationConfiguration.Nominal);

        return _configuration.UpsertDisplayTarget(target);
    }

    private HardwareTargetId UpsertObservedHardware(ObservedHardwareDevice device, AssociationMode mode)
    {
        var target = new HardwareTargetConfiguration(
            HardwareTargetId.CreateNew(),
            device.Name,
            device.Kind,
            mode,
            device.Id);

        return _configuration.UpsertHardwareTarget(target);
    }

    private static MfdInstanceConfiguration? SelectInstanceForDisplayAutoBind(
        LauncherConfiguration cfg,
        string displayExternalId)
    {
        var enabled = cfg.Instances.Where(i => i.IsEnabled).OrderBy(i => i.DisplayOrder).ToList();
        if (enabled.Count == 0)
        {
            return null;
        }

        // Prefer unbound.
        var unbound = enabled.FirstOrDefault(i => i.DisplayTargetId is null);
        if (unbound is not null)
        {
            return unbound;
        }

        // Replace Automatic / obsolete only — never replace Manual pointing elsewhere.
        foreach (var instance in enabled)
        {
            var target = cfg.DisplayTargets.FirstOrDefault(t => t.Id == instance.DisplayTargetId);
            if (target is null)
            {
                return instance; // orphaned link
            }

            if (string.Equals(target.ExternalId, displayExternalId, StringComparison.OrdinalIgnoreCase))
            {
                return instance;
            }

            if (target.AssociationMode == AssociationMode.Automatic)
            {
                return instance;
            }
        }

        return null;
    }

    private static MfdInstanceConfiguration? SelectInstanceForHardwareAutoBind(
        LauncherConfiguration cfg,
        string hardwareExternalId,
        string physicalKey)
    {
        var enabled = cfg.Instances.Where(i => i.IsEnabled).OrderBy(i => i.DisplayOrder).ToList();
        if (enabled.Count == 0)
        {
            return null;
        }

        var unbound = enabled.FirstOrDefault(i => i.HardwareTargetId is null);
        if (unbound is not null)
        {
            return unbound;
        }

        foreach (var instance in enabled)
        {
            var target = cfg.HardwareTargets.FirstOrDefault(t => t.Id == instance.HardwareTargetId);
            if (target is null)
            {
                return instance;
            }

            if (string.Equals(target.ExternalId, hardwareExternalId, StringComparison.OrdinalIgnoreCase)
                || string.Equals(target.ExternalId, physicalKey, StringComparison.OrdinalIgnoreCase))
            {
                return instance;
            }

            if (target.AssociationMode == AssociationMode.Automatic)
            {
                return instance;
            }
        }

        return null;
    }
}

public sealed record LauncherPhysicalSetupResult(
    bool Changed,
    bool DisplayAssociated,
    bool HardwareAssociated,
    bool IsLaunchable,
    string Message);
