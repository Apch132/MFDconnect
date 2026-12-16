using MFDConnect.Core.Navigation;
using System.Reflection;
using MFDConnect.Shared.Models.Configuration;
using MFDConnect.Shared.Models.Hardware;
using MFDConnect.Shared.Models.Keymap;
using MFDConnect.Shared.Models.Mfd;

namespace MFDConnect.Core.Keymap;

/// <summary>
/// Embedded default Keymap V1 — mirrors provisional <see cref="MfdDefaultOsbBindings"/>
/// as proper Keymap bindings. Full bezel personalization remains 013.x.
/// </summary>
public static class DefaultKeymapDefinitionFactory
{
    public const string DefinitionStableId = "mfdconnect-keymap-default-v1";
    public const string ProfileStableId = "keymap.profile.default";
    public const string ProfileName = "Default";

    public static KeymapDefinition Create()
    {
        var physicalInputs = CarrierAcePhysicalInputCatalog.Create();
        var bindings = CreateDefaultBindings(physicalInputs);
        var profile = new KeymapProfile(
            Id: new KeymapProfileId(ProfileStableId),
            Name: ProfileName,
            SchemaVersion: KeymapDefinition.CurrentSchemaVersion,
            Bindings: bindings,
            DisplayName: "MFDConnect default Keymap V1",
            CreatedAtUtc: DateTimeOffset.UnixEpoch,
            UpdatedAtUtc: DateTimeOffset.UnixEpoch,
            Metadata: new Dictionary<string, string>(StringComparer.Ordinal)
            {
                ["catalogue"] = "embedded-default-v1",
                ["module"] = "013.4",
            });

        return new KeymapDefinition(
            Id: new KeymapDefinitionId(DefinitionStableId),
            DisplayName: "MFDConnect default Keymap V1",
            SchemaVersion: KeymapDefinition.CurrentSchemaVersion,
            ActiveProfileId: profile.Id,
            Profiles: [profile],
            PhysicalInputs: physicalInputs,
            Metadata: new Dictionary<string, string>(StringComparer.Ordinal)
            {
                ["catalogue"] = "embedded-default-v1",
                ["module"] = "013.4",
                ["hardware"] = "carrierace-mfd-c",
            });
    }

    /// <summary>
    /// Embedded default plus a second alternate profile for Runtime profile-switch tests (013.3).
    /// </summary>
    public static KeymapDefinition CreateWithAlternateProfile()
    {
        var baseline = Create();
        var alternateBindings = baseline.Profiles[0].Bindings
            .Select(b => b with
            {
                Id = new KeymapBindingId(b.Id.Value + ".alt"),
                Origin = KeymapBindingOrigin.UserProfile,
                FunctionId = b.FunctionId == MfdNavigationFunctionIds.PageHud
                    ? MfdNavigationFunctionIds.PageEngine
                    : b.FunctionId,
            })
            .ToList();

        var alternate = new KeymapProfile(
            Id: new KeymapProfileId("keymap.profile.alternate"),
            Name: "Alternate",
            SchemaVersion: KeymapDefinition.CurrentSchemaVersion,
            Bindings: alternateBindings,
            DisplayName: "MFDConnect alternate Keymap profile",
            CreatedAtUtc: DateTimeOffset.UnixEpoch,
            UpdatedAtUtc: DateTimeOffset.UnixEpoch,
            Metadata: new Dictionary<string, string>(StringComparer.Ordinal)
            {
                ["catalogue"] = "embedded-alternate-v1",
                ["module"] = "013.4",
            });

        return baseline with
        {
            Profiles = [baseline.Profiles[0], alternate],
        };
    }

    /// <summary>All known Builder FunctionIds from <see cref="MfdNavigationFunctionIds"/>.</summary>
    public static IReadOnlySet<string> KnownFunctionIds { get; } = CollectKnownFunctionIds();

    private static IReadOnlyList<KeymapBinding> CreateDefaultBindings(
        IReadOnlyList<PhysicalInputDescriptor> physicalInputs)
    {
        var byId = physicalInputs.ToDictionary(p => p.Id, p => p);
        var list = new List<KeymapBinding>();

        void Bind(string stableId, string functionId, CarrierAceButton button, KeymapBindingContext? context = null)
        {
            var physicalId = new PhysicalInputId(CarrierAceControlIds.Button(button));
            if (!byId.TryGetValue(physicalId, out var descriptor))
            {
                throw new InvalidOperationException($"Missing physical input descriptor for {physicalId}.");
            }

            list.Add(new KeymapBinding(
                Id: new KeymapBindingId(stableId),
                PhysicalInputId: physicalId,
                InputKind: descriptor.Kind,
                FunctionId: functionId,
                Context: context ?? KeymapBindingContext.Global,
                IsEnabled: true,
                Priority: 0,
                Origin: KeymapBindingOrigin.Default));
        }

        // HOME/BACK remain global. Module opens are HOME-only (016.4A).
        var homeOnly = new KeymapBindingContext(PageId: "page.home");
        Bind("keymap-default-home", MfdNavigationFunctionIds.Home, CarrierAceButton.Top1);
        Bind("keymap-default-back", MfdNavigationFunctionIds.Back, CarrierAceButton.Top9);
        Bind("keymap-default-hud", MfdNavigationFunctionIds.PageHud, CarrierAceButton.Left1, homeOnly);
        Bind("keymap-default-engine", MfdNavigationFunctionIds.PageEngine, CarrierAceButton.Left2, homeOnly);
        Bind("keymap-default-info", MfdNavigationFunctionIds.PageInfo, CarrierAceButton.Left3, homeOnly);
        Bind("keymap-default-hsi", MfdNavigationFunctionIds.PageHsi, CarrierAceButton.Left4, homeOnly);
        Bind("keymap-default-radios", MfdNavigationFunctionIds.PageRadios, CarrierAceButton.Left5, homeOnly);
        Bind("keymap-default-checklist", MfdNavigationFunctionIds.PageChecklist, CarrierAceButton.Left6, homeOnly);
        Bind("keymap-default-map", MfdNavigationFunctionIds.PageMap, CarrierAceButton.Left7, homeOnly);
        Bind("keymap-default-settings", MfdNavigationFunctionIds.PageSettings, CarrierAceButton.Left8, homeOnly);
        Bind("keymap-default-hardware", MfdNavigationFunctionIds.PageHardware, CarrierAceButton.Left9, homeOnly);
        Bind("keymap-default-fuel", MfdNavigationFunctionIds.PageFuel, CarrierAceButton.Right1, homeOnly);
        Bind("keymap-default-elec", MfdNavigationFunctionIds.PageElectrical, CarrierAceButton.Right2, homeOnly);
        Bind("keymap-default-hyd", MfdNavigationFunctionIds.PageHydraulics, CarrierAceButton.Right3, homeOnly);
        Bind("keymap-default-gear", MfdNavigationFunctionIds.PageGear, CarrierAceButton.Right4, homeOnly);
        Bind("keymap-default-autopilot", MfdNavigationFunctionIds.PageAutopilot, CarrierAceButton.Right5, homeOnly);
        Bind("keymap-default-environment", MfdNavigationFunctionIds.PageEnvironment, CarrierAceButton.Right6, homeOnly);
        Bind("keymap-default-weather", MfdNavigationFunctionIds.PageWeather, CarrierAceButton.Right7, homeOnly);

        list.AddRange(MfdDisplayControlBindings.Create(physicalInputs));
        return list;
    }

    private static IReadOnlySet<string> CollectKnownFunctionIds()
    {
        var set = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var field in typeof(MfdNavigationFunctionIds).GetFields(
                     BindingFlags.Public | BindingFlags.Static | BindingFlags.FlattenHierarchy))
        {
            if (field is { IsLiteral: true, IsInitOnly: false }
                && field.FieldType == typeof(string)
                && field.GetRawConstantValue() is string value
                && !string.IsNullOrWhiteSpace(value))
            {
                set.Add(value);
            }
        }

        set.Add(MfdOsbRoutes.EmptyFunction);
        foreach (var scope in MapOsbMenus.Scopes())
            foreach (var entry in MapOsbMenus.Choices(scope)) set.Add("mfd." + entry.ActionId);
        return set;
    }
}
