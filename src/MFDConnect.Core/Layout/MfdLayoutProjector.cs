using MFDConnect.Core.Keymap;
using MFDConnect.Core.Builder;
using MFDConnect.Shared.Contracts;
using MFDConnect.Shared.Models.Keymap;
using MFDConnect.Shared.Models.Layout;

namespace MFDConnect.Core.Layout;

/// <summary>
/// Projects <see cref="MfdLayoutDefinition"/> → Runtime <see cref="KeymapDefinition"/>.
/// Runtime remains unaware of layout origin.
/// </summary>
public sealed class MfdLayoutProjector : IMfdLayoutProjector
{
    public const string ProjectedDefinitionStableId = "mfdconnect-keymap-projected-v1";
    public const string ProjectedProfileStableId = "keymap.profile.user";
    public const string ProjectedProfileName = "User";

    /// <summary>Builder page id used to scope module-open PageAssignments (016.4A).</summary>
    public const string HomeOnlyPageContextId = DefaultBuilderDefinitionFactory.RootPageId;

    public KeymapDefinition Project(MfdLayoutDefinition layout)
    {
        ArgumentNullException.ThrowIfNull(layout);

        var bindings = new List<KeymapBinding>(layout.AssignmentCount);
        var byPhysical = layout.PhysicalInputs.ToDictionary(p => p.Id, p => p);

        foreach (var nav in layout.NavigationSlots.Where(n => n.IsEnabled))
        {
            if (!byPhysical.TryGetValue(nav.PhysicalInputId, out var descriptor))
            {
                continue;
            }

            bindings.Add(new KeymapBinding(
                Id: new KeymapBindingId($"proj-nav-{nav.Id.Value}"),
                PhysicalInputId: nav.PhysicalInputId,
                InputKind: descriptor.Kind,
                FunctionId: nav.FunctionId,
                Context: KeymapBindingContext.Global,
                IsEnabled: true,
                Priority: nav.Priority,
                Origin: KeymapBindingOrigin.UserProfile,
                Parameters: new Dictionary<string, string>(StringComparer.Ordinal)
                {
                    ["layoutSlot"] = nav.Id.Value,
                    ["layoutKind"] = nameof(MfdLayoutAssignmentKind.Navigation),
                }));
        }

        foreach (var page in layout.PageAssignments.Where(p => p.IsEnabled))
        {
            if (!byPhysical.TryGetValue(page.PhysicalInputId, out var descriptor))
            {
                continue;
            }

            // 016.4A — page hops are HOME-only; never Global.
            bindings.Add(new KeymapBinding(
                Id: new KeymapBindingId($"proj-page-{page.Id.Value}"),
                PhysicalInputId: page.PhysicalInputId,
                InputKind: descriptor.Kind,
                FunctionId: page.PageFunctionId,
                Context: new KeymapBindingContext(PageId: HomeOnlyPageContextId),
                IsEnabled: true,
                Priority: page.Priority,
                Origin: KeymapBindingOrigin.UserProfile,
                Parameters: new Dictionary<string, string>(StringComparer.Ordinal)
                {
                    ["layoutSlot"] = page.Id.Value,
                    ["layoutKind"] = nameof(MfdLayoutAssignmentKind.Page),
                    ["layoutPageId"] = page.PageId,
                    ["homeOnly"] = "true",
                }));
        }

        foreach (var function in layout.FunctionAssignments.Where(f => f.IsEnabled))
        {
            if (!byPhysical.TryGetValue(function.PhysicalInputId, out var descriptor))
            {
                continue;
            }

            bindings.Add(new KeymapBinding(
                Id: new KeymapBindingId($"proj-fn-{function.Id.Value}"),
                PhysicalInputId: function.PhysicalInputId,
                InputKind: descriptor.Kind,
                FunctionId: function.FunctionId,
                Context: function.ToBindingContext(),
                IsEnabled: function.FunctionId != Navigation.MfdOsbRoutes.EmptyFunction,
                Priority: function.Priority,
                Origin: KeymapBindingOrigin.UserProfile,
                Parameters: new Dictionary<string, string>(StringComparer.Ordinal)
                {
                    ["layoutSlot"] = function.Id.Value,
                    ["layoutKind"] = nameof(MfdLayoutAssignmentKind.Function),
                    ["layoutPageId"] = function.PageId,
                }));
        }

        // Add dedicated control defaults only on inputs not claimed by the saved layout.
        // Do not rewrite persisted profiles or resurrect an explicitly cleared input.
        var claimed = layout.NavigationSlots.Select(n => n.PhysicalInputId)
            .Concat(layout.PageAssignments.Select(p => p.PhysicalInputId))
            .Concat(layout.FunctionAssignments.Select(f => f.PhysicalInputId)).ToHashSet();
        bindings.AddRange(MfdDisplayControlBindings.Create(layout.PhysicalInputs)
            .Where(b => !claimed.Contains(b.PhysicalInputId)));

        var now = DateTimeOffset.UtcNow;
        var profile = new KeymapProfile(
            Id: new KeymapProfileId(ProjectedProfileStableId),
            Name: ProjectedProfileName,
            SchemaVersion: KeymapDefinition.CurrentSchemaVersion,
            Bindings: bindings,
            DisplayName: $"Projected from layout {layout.Id.Value}",
            CreatedAtUtc: now,
            UpdatedAtUtc: now,
            Metadata: new Dictionary<string, string>(layout.EffectiveMetadata
                .Where(x => x.Key.StartsWith("civil.", StringComparison.Ordinal)), StringComparer.Ordinal)
            {
                [RadarProfiles.Marker] = "1",
                ["projectedFrom"] = "MfdLayoutDefinition",
                ["layoutId"] = layout.Id.Value,
                ["module"] = "013.6",
            });

        // Keep embedded default profile alongside projected user profile for rollback / restore.
        var embedded = DefaultKeymapDefinitionFactory.Create();
        var profiles = new List<KeymapProfile> { embedded.Profiles[0], profile };

        return new KeymapDefinition(
            Id: new KeymapDefinitionId(ProjectedDefinitionStableId),
            DisplayName: $"Runtime Keymap projected from {layout.DisplayName}",
            SchemaVersion: KeymapDefinition.CurrentSchemaVersion,
            ActiveProfileId: profile.Id,
            Profiles: profiles,
            PhysicalInputs: layout.PhysicalInputs,
            Metadata: new Dictionary<string, string>(StringComparer.Ordinal)
            {
                [RadarProfiles.Marker] = "1",
                ["projectedFrom"] = "MfdLayoutDefinition",
                ["layoutId"] = layout.Id.Value,
                ["module"] = "013.6",
                ["hardware"] = layout.EffectiveMetadata.TryGetValue("hardware", out var hw)
                    ? hw
                    : "carrierace-mfd-c",
            });
    }
}
