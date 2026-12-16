using System.Diagnostics;
using MFDConnect.Shared.Models.Configuration;

namespace MFDConnect.Core.Configuration;

/// <summary>
/// Repairs polluted launcher configurations (duplicate display/hardware targets, legacy demo labels).
/// Pure — does not touch disk or providers.
/// </summary>
public static class LauncherConfigurationNormalizer
{
    public const string LegacyDemoDisplayName = "Demo MFD (simulated)";
    public const string PrimaryInstanceDisplayName = "MFD 1";

    public sealed record NormalizationResult(
        LauncherConfiguration Configuration,
        int RemovedDisplayDuplicates,
        int RemovedHardwareDuplicates,
        bool RenamedLegacyDemo,
        string? LogMessage);

    public static NormalizationResult Normalize(LauncherConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(configuration);

        var cfg = configuration;
        var displayRemoved = 0;
        var hardwareRemoved = 0;
        var renamed = false;
        var logParts = new List<string>();

        cfg = DeduplicateDisplayTargets(cfg, out displayRemoved);
        if (displayRemoved > 0)
        {
            logParts.Add($"Removed {displayRemoved} duplicate display target(s).");
        }

        cfg = DeduplicateHardwareTargets(cfg, out hardwareRemoved);
        if (hardwareRemoved > 0)
        {
            logParts.Add($"Removed {hardwareRemoved} duplicate hardware target(s).");
        }

        cfg = RenameLegacyDemoInstance(cfg, out renamed);
        if (renamed)
        {
            logParts.Add($"Renamed legacy '{LegacyDemoDisplayName}' → '{PrimaryInstanceDisplayName}'.");
        }

        var log = logParts.Count == 0 ? null : string.Join(' ', logParts);
        if (log is not null)
        {
            Debug.WriteLine($"[MFDConnect] Configuration normalized: {log}");
        }

        return new NormalizationResult(cfg, displayRemoved, hardwareRemoved, renamed, log);
    }

    private static LauncherConfiguration DeduplicateDisplayTargets(
        LauncherConfiguration cfg,
        out int removed)
    {
        removed = 0;
        var groups = cfg.DisplayTargets
            .Where(t => !string.IsNullOrWhiteSpace(t.ExternalId))
            .GroupBy(t => t.ExternalId!, StringComparer.OrdinalIgnoreCase)
            .Where(g => g.Count() > 1)
            .ToList();

        if (groups.Count == 0)
        {
            return cfg;
        }

        var remap = new Dictionary<string, DisplayTargetId>(StringComparer.Ordinal);
        var drop = new HashSet<string>(StringComparer.Ordinal);

        foreach (var group in groups)
        {
            var groupTargets = group.ToList();
            var referenced = groupTargets.FirstOrDefault(t =>
                cfg.Instances.Any(i => i.DisplayTargetId == t.Id));
            var keep = referenced ?? PreferAutomaticThenFirst(groupTargets);

            foreach (var target in groupTargets)
            {
                if (target.Id == keep.Id)
                {
                    continue;
                }

                remap[target.Id.Value] = keep.Id;
                drop.Add(target.Id.Value);
                removed++;
            }
        }

        if (removed == 0)
        {
            return cfg;
        }

        var instances = cfg.Instances
            .Select(i =>
            {
                if (i.DisplayTargetId is not { } linked)
                {
                    return i;
                }

                return remap.TryGetValue(linked.Value, out var keepId)
                    ? i with { DisplayTargetId = keepId }
                    : i;
            })
            .ToList()
            .AsReadOnly();

        var remainingTargets = cfg.DisplayTargets
            .Where(t => !drop.Contains(t.Id.Value))
            .ToList()
            .AsReadOnly();

        return cfg with { Instances = instances, DisplayTargets = remainingTargets };
    }

    private static LauncherConfiguration DeduplicateHardwareTargets(
        LauncherConfiguration cfg,
        out int removed)
    {
        removed = 0;
        var groups = cfg.HardwareTargets
            .Where(t => !string.IsNullOrWhiteSpace(t.ExternalId))
            .GroupBy(t => t.ExternalId!, StringComparer.OrdinalIgnoreCase)
            .Where(g => g.Count() > 1)
            .ToList();

        if (groups.Count == 0)
        {
            return cfg;
        }

        var keepByExternal = new Dictionary<string, HardwareTargetId>(StringComparer.OrdinalIgnoreCase);
        var drop = new HashSet<string>(StringComparer.Ordinal);

        foreach (var group in groups)
        {
            var groupTargets = group.ToList();
            var referenced = groupTargets.FirstOrDefault(t =>
                cfg.Instances.Any(i => i.HardwareTargetId == t.Id));
            var keep = referenced ?? PreferAutomaticHardwareThenFirst(groupTargets);
            keepByExternal[group.Key] = keep.Id;

            foreach (var target in groupTargets.Where(t => t.Id != keep.Id))
            {
                drop.Add(target.Id.Value);
                removed++;
            }
        }

        var instances = cfg.Instances
            .Select(i =>
            {
                if (i.HardwareTargetId is not { } linked || !drop.Contains(linked.Value))
                {
                    return i;
                }

                var original = cfg.HardwareTargets.FirstOrDefault(t => t.Id == linked);
                if (original?.ExternalId is { } ext && keepByExternal.TryGetValue(ext, out var keepId))
                {
                    return i with { HardwareTargetId = keepId };
                }

                return i with { HardwareTargetId = null };
            })
            .ToList()
            .AsReadOnly();

        var remainingTargets = cfg.HardwareTargets
            .Where(t => !drop.Contains(t.Id.Value))
            .ToList()
            .AsReadOnly();

        return cfg with { Instances = instances, HardwareTargets = remainingTargets };
    }

    private static LauncherConfiguration RenameLegacyDemoInstance(
        LauncherConfiguration cfg,
        out bool renamed)
    {
        renamed = false;
        var index = cfg.Instances.ToList().FindIndex(i =>
            string.Equals(i.DisplayName, LegacyDemoDisplayName, StringComparison.OrdinalIgnoreCase)
            || i.Id == LauncherConfigurationFactory.LegacyDemoInstanceId);

        if (index < 0)
        {
            return cfg;
        }

        var list = cfg.Instances.ToList();
        if (string.Equals(list[index].DisplayName, PrimaryInstanceDisplayName, StringComparison.Ordinal))
        {
            return cfg;
        }

        list[index] = list[index] with { DisplayName = PrimaryInstanceDisplayName };
        renamed = true;
        return cfg with { Instances = list.AsReadOnly() };
    }

    private static DisplayTargetConfiguration PreferAutomaticThenFirst(
        IReadOnlyList<DisplayTargetConfiguration> targets) =>
        targets.FirstOrDefault(t => t.AssociationMode == AssociationMode.Automatic)
        ?? targets[0];

    private static HardwareTargetConfiguration PreferAutomaticHardwareThenFirst(
        IReadOnlyList<HardwareTargetConfiguration> targets) =>
        targets.FirstOrDefault(t => t.AssociationMode == AssociationMode.Automatic)
        ?? targets[0];
}
