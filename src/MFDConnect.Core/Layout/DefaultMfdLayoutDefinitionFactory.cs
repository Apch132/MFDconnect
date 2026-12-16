using MFDConnect.Shared.Models.Hardware;
using MFDConnect.Shared.Models.Keymap;
using MFDConnect.Shared.Models.Layout;
using MFDConnect.Shared.Models.Mfd;

namespace MFDConnect.Core.Layout;

/// <summary>
/// Embedded default MFD layout V1 — mirrors provisional OSB page allocation.
/// Source of truth for user configuration; Keymap Runtime is projected from this.
/// </summary>
public static class DefaultMfdLayoutDefinitionFactory
{
    public const string DefinitionStableId = "mfdconnect-layout-default-v1";

    public static MfdLayoutDefinition Create()
    {
        var physicalInputs = CarrierAcePhysicalInputCatalog.Create();
        var catalog = DefaultMfdLayoutPageCatalog.Build();

        return new MfdLayoutDefinition(
            Id: new MfdLayoutDefinitionId(DefinitionStableId),
            DisplayName: "MFDConnect default MFD layout V1",
            SchemaVersion: MfdLayoutDefinition.CurrentSchemaVersion,
            PhysicalInputs: physicalInputs,
            NavigationSlots: CreateNavigationSlots(),
            PageAssignments: CreatePageAssignments(catalog),
            FunctionAssignments: Array.Empty<MfdLayoutFunctionAssignment>(),
            Zones: CreateZones(physicalInputs),
            Metadata: new Dictionary<string, string>(StringComparer.Ordinal)
            {
                [RadarProfiles.Marker] = "1",
                ["catalogue"] = "embedded-default-v1",
                ["module"] = "013.6",
                ["hardware"] = "carrierace-mfd-c",
            });
    }

    private static IReadOnlyList<MfdLayoutNavigationSlot> CreateNavigationSlots() =>
    [
        new(
            Id: new MfdLayoutSlotId("layout-nav-home"),
            PhysicalInputId: new PhysicalInputId(CarrierAceControlIds.Button(CarrierAceButton.Top1)),
            FunctionId: MfdNavigationFunctionIds.Home),
        new(
            Id: new MfdLayoutSlotId("layout-nav-back"),
            PhysicalInputId: new PhysicalInputId(CarrierAceControlIds.Button(CarrierAceButton.Top9)),
            FunctionId: MfdNavigationFunctionIds.Back),
    ];

    private static IReadOnlyList<MfdLayoutPageAssignment> CreatePageAssignments(MfdLayoutPageCatalog catalog)
    {
        MfdLayoutPageAssignment Assign(string slotId, string pageId, CarrierAceButton button)
        {
            if (!catalog.TryGetPage(pageId, out var page))
            {
                throw new InvalidOperationException($"Missing layout catalogue page '{pageId}'.");
            }

            return new MfdLayoutPageAssignment(
                Id: new MfdLayoutSlotId(slotId),
                PhysicalInputId: new PhysicalInputId(CarrierAceControlIds.Button(button)),
                PageId: page.PageId,
                PageFunctionId: page.PageFunctionId);
        }

        return
        [
            Assign("layout-page-hud", "page.hud", CarrierAceButton.Left1),
            Assign("layout-page-engine", "page.engine", CarrierAceButton.Left2),
            Assign("layout-page-info", "page.info", CarrierAceButton.Left3),
            Assign("layout-page-hsi", "page.hsi", CarrierAceButton.Left4),
            Assign("layout-page-radios", "page.radios", CarrierAceButton.Left5),
            Assign("layout-page-checklist", "page.checklist", CarrierAceButton.Left6),
            Assign("layout-page-map", "page.map", CarrierAceButton.Left7),
            Assign("layout-page-settings", "page.settings", CarrierAceButton.Left8),
            Assign("layout-page-hardware", "page.hardware", CarrierAceButton.Left9),
            Assign("layout-page-fuel", "page.fuel", CarrierAceButton.Right1),
            Assign("layout-page-elec", "page.electrical", CarrierAceButton.Right2),
            Assign("layout-page-hyd", "page.hydraulics", CarrierAceButton.Right3),
            Assign("layout-page-gear", "page.gear", CarrierAceButton.Right4),
            Assign("layout-page-autopilot", "page.autopilot", CarrierAceButton.Right5),
            Assign("layout-page-environment", "page.environment", CarrierAceButton.Right6),
            Assign("layout-page-weather", "page.weather", CarrierAceButton.Right7),
        ];
    }

    private static IReadOnlyList<MfdLayoutZoneDefinition> CreateZones(
        IReadOnlyList<PhysicalInputDescriptor> physicalInputs)
    {
        IReadOnlyList<PhysicalInputId> OfKind(PhysicalInputKind kind) =>
            physicalInputs.Where(p => p.Kind == kind).Select(p => p.Id).ToList();

        return
        [
            new(
                new MfdLayoutZoneId("zone.osb.top"),
                MfdLayoutZoneKind.Navigation,
                "OSB Top",
                OfKind(PhysicalInputKind.OsbTop),
                Order: 0),
            new(
                new MfdLayoutZoneId("zone.osb.left"),
                MfdLayoutZoneKind.Primary,
                "OSB Left",
                OfKind(PhysicalInputKind.OsbLeft),
                Order: 1),
            new(
                new MfdLayoutZoneId("zone.osb.right"),
                MfdLayoutZoneKind.Primary,
                "OSB Right",
                OfKind(PhysicalInputKind.OsbRight),
                Order: 2),
            new(
                new MfdLayoutZoneId("zone.osb.bottom"),
                MfdLayoutZoneKind.Secondary,
                "OSB Bottom",
                OfKind(PhysicalInputKind.OsbBottom),
                Order: 3),
            new(
                new MfdLayoutZoneId("zone.intermediate"),
                MfdLayoutZoneKind.Intermediate,
                "GAIN / CONT / SYM / BRT",
                physicalInputs
                    .Where(p => p.Kind == PhysicalInputKind.IntermediateButton)
                    .Select(p => p.Id)
                    .ToList(),
                Order: 4),
            new(
                new MfdLayoutZoneId("zone.hardware"),
                MfdLayoutZoneKind.Hardware,
                "DAY / NGT / Switch / Axis",
                physicalInputs
                    .Where(p =>
                        p.Kind is PhysicalInputKind.MainButton
                            or PhysicalInputKind.Switch3Position
                            or PhysicalInputKind.Axis)
                    .Select(p => p.Id)
                    .ToList(),
                Order: 5),
        ];
    }
}
