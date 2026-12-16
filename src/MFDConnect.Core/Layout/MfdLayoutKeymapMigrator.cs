using MFDConnect.Shared.Contracts;
using MFDConnect.Shared.Models.Hardware;
using MFDConnect.Shared.Models.Keymap;
using MFDConnect.Shared.Models.Layout;
using MFDConnect.Shared.Models.Mfd;

namespace MFDConnect.Core.Layout;

/// <summary>
/// Migrates 013.4 Keymap profiles into <see cref="MfdLayoutDefinition"/> without losing
/// recoverable assignments.
/// </summary>
public sealed class MfdLayoutKeymapMigrator : IMfdLayoutKeymapMigrator
{
    private readonly IMfdLayoutPageCatalog _catalog;

    public MfdLayoutKeymapMigrator(IMfdLayoutPageCatalog? catalog = null)
    {
        _catalog = catalog ?? new DefaultMfdLayoutPageCatalog();
    }

    public MfdLayoutMigrationResult Migrate(KeymapDefinition keymap)
    {
        ArgumentNullException.ThrowIfNull(keymap);

        if (!keymap.TryGetActiveProfile(out var profile))
        {
            return new MfdLayoutMigrationResult(
                Succeeded: false,
                Layout: null,
                Summary: "Keymap has no active profile to migrate.",
                NavigationMigrated: 0,
                PagesMigrated: 0,
                FunctionsMigrated: 0,
                Skipped: 0,
                Warnings: ["No active Keymap profile."]);
        }

        var warnings = new List<string>();
        var navigation = new List<MfdLayoutNavigationSlot>();
        var pages = new List<MfdLayoutPageAssignment>();
        var functions = new List<MfdLayoutFunctionAssignment>();
        var claimedGlobal = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var skipped = 0;

        foreach (var original in profile.Bindings.Where(b => b.IsEnabled || b.FunctionId == Navigation.MfdOsbRoutes.EmptyFunction))
        {
            var binding = original.Context.PageId == "page.environment" &&
                (original.FunctionId.StartsWith("mfd.env.", StringComparison.Ordinal) ||
                 original.FunctionId == Navigation.MfdOsbRoutes.EmptyFunction && !keymap.EffectiveMetadata.ContainsKey(RadarProfiles.Marker))
                ? original with { Context = original.Context with { PageId = "page.weather" } } : original;
            if (_catalog.Catalog.IsNavigationFunction(binding.FunctionId))
            {
                if (!claimedGlobal.Add(binding.PhysicalInputId.Value))
                {
                    warnings.Add($"Skipped duplicate nav on '{binding.PhysicalInputId}'.");
                    skipped++;
                    continue;
                }

                navigation.Add(new MfdLayoutNavigationSlot(
                    Id: new MfdLayoutSlotId($"migrated-nav-{binding.Id.Value}"),
                    PhysicalInputId: binding.PhysicalInputId,
                    FunctionId: binding.FunctionId,
                    IsEnabled: binding.IsEnabled,
                    Priority: binding.Priority));
                continue;
            }

            if (_catalog.Catalog.TryGetPageByFunctionId(binding.FunctionId, out var pageEntry))
            {
                // 016.4A — page opens may be Global (legacy) or scoped to page.home;
                // both become layout PageAssignments (re-projected HOME-only).
                if (!binding.Context.IsGlobal
                    && !string.Equals(
                        binding.Context.PageId,
                        MfdLayoutProjector.HomeOnlyPageContextId,
                        StringComparison.OrdinalIgnoreCase))
                {
                    warnings.Add(
                        $"Skipped page open '{binding.FunctionId}' — unexpected context '{binding.Context.PageId}'.");
                    skipped++;
                    continue;
                }

                if (!claimedGlobal.Add(binding.PhysicalInputId.Value))
                {
                    warnings.Add($"Skipped duplicate page on '{binding.PhysicalInputId}'.");
                    skipped++;
                    continue;
                }

                pages.Add(new MfdLayoutPageAssignment(
                    Id: new MfdLayoutSlotId($"migrated-page-{binding.Id.Value}"),
                    PhysicalInputId: binding.PhysicalInputId,
                    PageId: pageEntry.PageId,
                    PageFunctionId: pageEntry.PageFunctionId,
                    IsEnabled: binding.IsEnabled,
                    Priority: binding.Priority));
                continue;
            }

            if (binding.Context.PageId is { } contextPage &&
                _catalog.IsFunctionAllowed(contextPage, binding.FunctionId, binding.Context.SubPageId) &&
                (binding.Context.SubPageId is not null || binding.FunctionId == Navigation.MfdOsbRoutes.EmptyFunction))
            {
                functions.Add(new(new($"migrated-fn-{binding.Id.Value}"), binding.PhysicalInputId, contextPage,
                    binding.FunctionId, binding.Context.SubPageId,
                    binding.FunctionId == Navigation.MfdOsbRoutes.EmptyFunction || binding.IsEnabled, binding.Priority));
                continue;
            }

            if (_catalog.Catalog.TryGetPageOwningFunction(binding.FunctionId, out var owner))
            {
                var pageId = string.IsNullOrWhiteSpace(binding.Context.PageId)
                    ? owner.PageId
                    : binding.Context.PageId!;

                if (!_catalog.IsFunctionAllowed(pageId, binding.FunctionId, binding.Context.SubPageId))
                {
                    warnings.Add(
                        $"Skipped function '{binding.FunctionId}' — not allowed on page '{pageId}'.");
                    skipped++;
                    continue;
                }

                functions.Add(new MfdLayoutFunctionAssignment(
                    Id: new MfdLayoutSlotId($"migrated-fn-{binding.Id.Value}"),
                    PhysicalInputId: binding.PhysicalInputId,
                    PageId: pageId,
                    FunctionId: binding.FunctionId,
                    SubPageId: binding.Context.SubPageId,
                    IsEnabled: binding.IsEnabled,
                    Priority: binding.Priority));
                continue;
            }

            // 017 reference bindings are re-projected from the dedicated catalogue.
            // Do not migrate them into the unrelated page.hardware context.
            if (Navigation.MfdDisplayControls.IsControl(binding.FunctionId) &&
                binding.Context.IsGlobal && binding.Origin == KeymapBindingOrigin.Default)
                continue;

            // Reserved HW FunctionIds — preserve as navigation-like global slots via function list warning.
            if (binding.FunctionId.StartsWith("mfd.hw.", StringComparison.OrdinalIgnoreCase)
                || binding.FunctionId.StartsWith("mfd.axis.", StringComparison.OrdinalIgnoreCase)
                || binding.FunctionId.StartsWith("mfd.switch.", StringComparison.OrdinalIgnoreCase))
            {
                warnings.Add(
                    $"Preserved hardware FunctionId '{binding.FunctionId}' as layout function on page.hardware.");
                functions.Add(new MfdLayoutFunctionAssignment(
                    Id: new MfdLayoutSlotId($"migrated-hw-{binding.Id.Value}"),
                    PhysicalInputId: binding.PhysicalInputId,
                    PageId: "page.hardware",
                    FunctionId: binding.FunctionId,
                    IsEnabled: binding.IsEnabled,
                    Priority: binding.Priority));
                continue;
            }

            warnings.Add($"Skipped unmapped FunctionId '{binding.FunctionId}' on '{binding.PhysicalInputId}'.");
            skipped++;
        }

        // Ensure HOME/BACK exist when missing (fallback defaults).
        EnsureNavigation(
            navigation,
            claimedGlobal,
            MfdNavigationFunctionIds.Home,
            CarrierAceButton.Top1,
            "migrated-nav-home-fallback");
        EnsureNavigation(
            navigation,
            claimedGlobal,
            MfdNavigationFunctionIds.Back,
            CarrierAceButton.Top9,
            "migrated-nav-back-fallback");

        var baseline = DefaultMfdLayoutDefinitionFactory.Create();
        var layout = new MfdLayoutDefinition(
            Id: new MfdLayoutDefinitionId($"mfdconnect-layout-migrated-{Guid.NewGuid():N}"),
            DisplayName: $"Migrated from Keymap {keymap.DisplayName}",
            SchemaVersion: MfdLayoutDefinition.CurrentSchemaVersion,
            PhysicalInputs: keymap.PhysicalInputs.Count > 0
                ? keymap.PhysicalInputs
                : baseline.PhysicalInputs,
            NavigationSlots: navigation,
            PageAssignments: pages,
            FunctionAssignments: functions,
            Zones: baseline.Zones,
            Metadata: new Dictionary<string, string>(StringComparer.Ordinal)
            {
                [RadarProfiles.Marker] = "1",
                ["catalogue"] = "migrated-from-keymap-013.4",
                ["module"] = "013.5",
                ["migratedFromKeymapId"] = keymap.Id.Value,
                ["migratedFromProfileId"] = profile.Id.Value,
            });

        var summary =
            $"Migrated Keymap '{keymap.Id}' profile '{profile.Id}': " +
            $"nav={navigation.Count}, pages={pages.Count}, functions={functions.Count}, skipped={skipped}.";

        return new MfdLayoutMigrationResult(
            Succeeded: true,
            Layout: layout,
            Summary: summary,
            NavigationMigrated: navigation.Count,
            PagesMigrated: pages.Count,
            FunctionsMigrated: functions.Count,
            Skipped: skipped,
            Warnings: warnings);
    }

    private static void EnsureNavigation(
        List<MfdLayoutNavigationSlot> navigation,
        HashSet<string> claimedGlobal,
        string functionId,
        CarrierAceButton button,
        string slotId)
    {
        if (navigation.Any(n =>
                string.Equals(n.FunctionId, functionId, StringComparison.OrdinalIgnoreCase)))
        {
            return;
        }

        var physical = new PhysicalInputId(
            Shared.Models.Hardware.CarrierAceControlIds.Button(button));
        if (!claimedGlobal.Add(physical.Value))
        {
            return;
        }

        navigation.Add(new MfdLayoutNavigationSlot(
            Id: new MfdLayoutSlotId(slotId),
            PhysicalInputId: physical,
            FunctionId: functionId));
    }
}
