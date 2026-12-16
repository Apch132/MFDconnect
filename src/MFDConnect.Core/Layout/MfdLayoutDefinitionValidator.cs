using MFDConnect.Shared.Contracts;
using MFDConnect.Shared.Models.Configuration;
using MFDConnect.Shared.Models.Keymap;
using MFDConnect.Shared.Models.Layout;

namespace MFDConnect.Core.Layout;

/// <summary>
/// Structural validation for MFD layout definitions.
/// Detects duplicate pages on a key, forbidden functions, invalid locations, nav conflicts.
/// </summary>
public sealed class MfdLayoutDefinitionValidator : IMfdLayoutDefinitionValidator
{
    private readonly IMfdLayoutPageCatalog _catalog;
    private readonly IReadOnlySet<int> _supportedSchemaVersions;

    public MfdLayoutDefinitionValidator(
        IMfdLayoutPageCatalog? catalog = null,
        IEnumerable<int>? supportedSchemaVersions = null)
    {
        _catalog = catalog ?? new DefaultMfdLayoutPageCatalog();
        _supportedSchemaVersions = supportedSchemaVersions?.ToHashSet()
            ?? new HashSet<int> { MfdLayoutDefinition.CurrentSchemaVersion };
    }

    public MfdLayoutValidationResult Validate(MfdLayoutDefinition definition)
    {
        ArgumentNullException.ThrowIfNull(definition);
        var issues = new List<MfdLayoutValidationIssue>();

        if (string.IsNullOrWhiteSpace(definition.Id.Value))
        {
            issues.Add(Error("MFD_LAYOUT_ID_EMPTY", "Layout definition id is empty."));
        }

        if (string.IsNullOrWhiteSpace(definition.DisplayName))
        {
            issues.Add(Error("MFD_LAYOUT_NAME_EMPTY", "Layout display name is empty."));
        }

        if (!_supportedSchemaVersions.Contains(definition.SchemaVersion))
        {
            issues.Add(Error(
                "MFD_LAYOUT_SCHEMA_UNSUPPORTED",
                $"Unsupported layout schemaVersion {definition.SchemaVersion}.",
                definition.Id.Value));
        }

        if (definition.PhysicalInputs.Count == 0)
        {
            issues.Add(Error("MFD_LAYOUT_PHYSICAL_EMPTY", "Layout physical input catalogue is empty."));
        }

        var physicalIds = new HashSet<PhysicalInputId>();
        foreach (var input in definition.PhysicalInputs)
        {
            if (input.Id.IsEmpty)
            {
                issues.Add(Error("MFD_LAYOUT_PHYSICAL_ID_EMPTY", "Physical input id is empty."));
                continue;
            }

            if (!physicalIds.Add(input.Id))
            {
                issues.Add(Error(
                    "MFD_LAYOUT_PHYSICAL_DUPLICATE",
                    $"Duplicate physical input '{input.Id}'.",
                    input.Id.Value));
            }
        }

        var occupiedGlobal = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        var pageOnPhysical = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        foreach (var nav in definition.NavigationSlots)
        {
            ValidateSlotBasics(nav.Id, nav.PhysicalInputId, nav.FunctionId, physicalIds, issues);

            if (!_catalog.Catalog.IsNavigationFunction(nav.FunctionId))
            {
                issues.Add(Error(
                    "MFD_LAYOUT_NAV_FUNCTION_UNKNOWN",
                    $"Navigation function '{nav.FunctionId}' is not a known nav FunctionId.",
                    nav.Id.Value));
            }

            ClaimGlobal(
                occupiedGlobal,
                nav.PhysicalInputId,
                $"nav:{nav.FunctionId}",
                nav.Id.Value,
                "MFD_LAYOUT_NAV_CONFLICT",
                issues);
        }

        foreach (var page in definition.PageAssignments)
        {
            ValidateSlotBasics(page.Id, page.PhysicalInputId, page.PageFunctionId, physicalIds, issues);

            if (!_catalog.Catalog.TryGetPage(page.PageId, out var catalogPage))
            {
                issues.Add(Error(
                    "MFD_LAYOUT_PAGE_ABSENT",
                    $"Page '{page.PageId}' is not present in the layout catalogue.",
                    page.Id.Value));
            }
            else
            {
                if (!catalogPage.IsAssignableAsMainPage)
                {
                    issues.Add(Error(
                        "MFD_LAYOUT_PAGE_NOT_ASSIGNABLE",
                        $"Page '{page.PageId}' cannot be assigned as a main page.",
                        page.Id.Value));
                }

                if (!string.Equals(catalogPage.PageFunctionId, page.PageFunctionId, StringComparison.OrdinalIgnoreCase))
                {
                    issues.Add(Error(
                        "MFD_LAYOUT_PAGE_FUNCTION_MISMATCH",
                        $"Page '{page.PageId}' expects FunctionId '{catalogPage.PageFunctionId}' but has '{page.PageFunctionId}'.",
                        page.Id.Value));
                }
            }

            var physicalKey = page.PhysicalInputId.Value;
            if (pageOnPhysical.TryGetValue(physicalKey, out var existingPage))
            {
                issues.Add(Error(
                    "MFD_LAYOUT_PAGE_DUPLICATE_PHYSICAL",
                    $"Two pages ('{existingPage}' and '{page.PageId}') are assigned to physical input '{physicalKey}'.",
                    page.Id.Value));
            }
            else
            {
                pageOnPhysical[physicalKey] = page.PageId;
            }

            ClaimGlobal(
                occupiedGlobal,
                page.PhysicalInputId,
                $"page:{page.PageId}",
                page.Id.Value,
                "MFD_LAYOUT_NAV_CONFLICT",
                issues);
        }

        var functionKeys = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var function in definition.FunctionAssignments)
        {
            ValidateSlotBasics(function.Id, function.PhysicalInputId, function.FunctionId, physicalIds, issues);

            if (!_catalog.Catalog.TryGetPage(function.PageId, out var catalogPage))
            {
                issues.Add(Error(
                    "MFD_LAYOUT_PAGE_ABSENT",
                    $"Page '{function.PageId}' is not present in the layout catalogue.",
                    function.Id.Value));
            }
            else if (!string.IsNullOrWhiteSpace(function.SubPageId)
                     && catalogPage.EffectiveSubPages.Count > 0
                     && catalogPage.EffectiveSubPages.All(s =>
                         !string.Equals(s.SubPageId, function.SubPageId, StringComparison.OrdinalIgnoreCase)))
            {
                issues.Add(Error(
                    "MFD_LAYOUT_SUBPAGE_ABSENT",
                    $"Sub-page '{function.SubPageId}' is not present under page '{function.PageId}'.",
                    function.Id.Value));
            }

            if (!_catalog.IsFunctionAllowed(function.PageId, function.FunctionId, function.SubPageId))
            {
                issues.Add(Error(
                    "MFD_LAYOUT_FUNCTION_FORBIDDEN",
                    $"Function '{function.FunctionId}' is not allowed on page '{function.PageId}'.",
                    function.Id.Value));
            }

            var dupKey =
                $"{function.PhysicalInputId.Value}|{function.PageId}|{function.SubPageId ?? ""}|{function.Priority}";
            if (!functionKeys.Add(dupKey))
            {
                issues.Add(Error(
                    "MFD_LAYOUT_FUNCTION_DUPLICATE",
                    $"Duplicate function assignment on '{function.PhysicalInputId}' for page '{function.PageId}'.",
                    function.Id.Value));
            }
        }

        foreach (var zone in definition.EffectiveZones)
        {
            if (string.IsNullOrWhiteSpace(zone.Id.Value))
            {
                issues.Add(Error("MFD_LAYOUT_ZONE_ID_EMPTY", "Layout zone id is empty."));
            }

            foreach (var physicalId in zone.EffectivePhysicalInputIds)
            {
                if (!physicalIds.Contains(physicalId))
                {
                    issues.Add(Error(
                        "MFD_LAYOUT_LOCATION_INVALID",
                        $"Zone '{zone.Id}' references unknown physical input '{physicalId}'.",
                        zone.Id.Value));
                }
            }
        }

        return MfdLayoutValidationResult.FromIssues(issues);
    }

    private static void ValidateSlotBasics(
        MfdLayoutSlotId id,
        PhysicalInputId physicalInputId,
        string functionOrPageId,
        HashSet<PhysicalInputId> physicalIds,
        List<MfdLayoutValidationIssue> issues)
    {
        if (string.IsNullOrWhiteSpace(id.Value))
        {
            issues.Add(Error("MFD_LAYOUT_SLOT_ID_EMPTY", "Layout slot id is empty."));
        }

        if (physicalInputId.IsEmpty)
        {
            issues.Add(Error("MFD_LAYOUT_LOCATION_INVALID", "Physical input id is empty.", id.Value));
        }
        else if (!physicalIds.Contains(physicalInputId))
        {
            issues.Add(Error(
                "MFD_LAYOUT_LOCATION_INVALID",
                $"Physical input '{physicalInputId}' is not in the layout catalogue.",
                id.Value));
        }

        if (string.IsNullOrWhiteSpace(functionOrPageId))
        {
            issues.Add(Error("MFD_LAYOUT_TARGET_EMPTY", "Assignment target id is empty.", id.Value));
        }
    }

    private static void ClaimGlobal(
        Dictionary<string, string> occupied,
        PhysicalInputId physicalInputId,
        string claim,
        string targetId,
        string code,
        List<MfdLayoutValidationIssue> issues)
    {
        var key = physicalInputId.Value;
        if (occupied.TryGetValue(key, out var existing))
        {
            issues.Add(Error(
                code,
                $"Physical input '{key}' already claimed by '{existing}' (conflict with '{claim}').",
                targetId));
            return;
        }

        occupied[key] = claim;
    }

    private static MfdLayoutValidationIssue Error(string code, string message, string? targetId = null) =>
        new(ValidationSeverity.Error, code, message, targetId);
}
