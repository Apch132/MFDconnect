using MFDConnect.Shared.Contracts;
using MFDConnect.Shared.Models.Configuration;
using MFDConnect.Shared.Models.Keymap;

namespace MFDConnect.Core.Keymap;

/// <summary>Structural validation for Keymap definitions (013.0 rules).</summary>
public sealed class KeymapDefinitionValidator : IKeymapDefinitionValidator
{
    private readonly IReadOnlySet<string> _knownFunctionIds;
    private readonly IReadOnlySet<int> _supportedSchemaVersions;

    public KeymapDefinitionValidator(
        IReadOnlySet<string>? knownFunctionIds = null,
        IReadOnlySet<int>? supportedSchemaVersions = null)
    {
        _knownFunctionIds = knownFunctionIds ?? DefaultKeymapDefinitionFactory.KnownFunctionIds;
        _supportedSchemaVersions = supportedSchemaVersions
            ?? new HashSet<int> { KeymapDefinition.CurrentSchemaVersion };
    }

    public KeymapValidationResult Validate(KeymapDefinition definition)
    {
        ArgumentNullException.ThrowIfNull(definition);
        var issues = new List<KeymapValidationIssue>();

        if (!_supportedSchemaVersions.Contains(definition.SchemaVersion))
        {
            issues.Add(Error(
                "KMP_SCHEMA_UNSUPPORTED",
                $"Schema version {definition.SchemaVersion} is not supported.",
                definition.Id.Value));
        }

        if (definition.Profiles.Count == 0)
        {
            issues.Add(Error("KMP_PROFILE_NONE", "Keymap definition has no profiles.", definition.Id.Value));
        }

        var profileIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var profile in definition.Profiles)
        {
            if (string.IsNullOrWhiteSpace(profile.Id.Value))
            {
                issues.Add(Error("KMP_PROFILE_ID_MISSING", "Profile has no identifier.", profile.Name));
            }
            else if (!profileIds.Add(profile.Id.Value))
            {
                issues.Add(Error(
                    "KMP_PROFILE_ID_DUP",
                    $"Duplicate profile id '{profile.Id.Value}'.",
                    profile.Id.Value));
            }

            if (!_supportedSchemaVersions.Contains(profile.SchemaVersion))
            {
                issues.Add(Error(
                    "KMP_SCHEMA_UNSUPPORTED",
                    $"Profile schema version {profile.SchemaVersion} is not supported.",
                    profile.Id.Value));
            }

            ValidateBindings(definition, profile, issues);
        }

        if (!definition.TryGetActiveProfile(out _))
        {
            issues.Add(Error(
                "KMP_ACTIVE_PROFILE_MISSING",
                $"Active profile '{definition.ActiveProfileId}' was not found.",
                definition.ActiveProfileId.Value));
        }

        ValidatePhysicalInputs(definition, issues);

        return KeymapValidationResult.FromIssues(issues);
    }

    private void ValidateBindings(
        KeymapDefinition definition,
        KeymapProfile profile,
        List<KeymapValidationIssue> issues)
    {
        var physicalIds = new HashSet<PhysicalInputId>();
        var kindById = new Dictionary<PhysicalInputId, PhysicalInputKind>();
        foreach (var input in definition.PhysicalInputs)
        {
            if (input.Id.IsEmpty)
            {
                continue;
            }

            physicalIds.Add(input.Id);
            kindById.TryAdd(input.Id, input.Kind);
        }

        var bindingIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var contextPhysicalKeys = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var priorityConflicts = new Dictionary<string, List<KeymapBinding>>(StringComparer.OrdinalIgnoreCase);

        foreach (var binding in profile.Bindings)
        {
            if (string.IsNullOrWhiteSpace(binding.Id.Value))
            {
                issues.Add(Error("KMP_BINDING_ID_MISSING", "Binding has no identifier.", profile.Id.Value));
            }
            else if (!bindingIds.Add(binding.Id.Value))
            {
                issues.Add(Error(
                    "KMP_BINDING_ID_DUP",
                    $"Duplicate binding id '{binding.Id.Value}'.",
                    binding.Id.Value));
            }

            if (binding.PhysicalInputId.IsEmpty)
            {
                issues.Add(Error("KMP_PHYSICAL_ID_EMPTY", "Binding has an empty physical input id.", binding.Id.Value));
            }
            else if (!physicalIds.Contains(binding.PhysicalInputId))
            {
                issues.Add(Error(
                    "KMP_PHYSICAL_ID_UNKNOWN",
                    $"Physical input '{binding.PhysicalInputId}' is not in the catalogue.",
                    binding.Id.Value));
            }
            else if (kindById.TryGetValue(binding.PhysicalInputId, out var expectedKind)
                     && binding.InputKind != expectedKind)
            {
                issues.Add(Error(
                    "KMP_INPUT_KIND_MISMATCH",
                    $"Binding kind {binding.InputKind} does not match catalogue kind {expectedKind} for '{binding.PhysicalInputId}'.",
                    binding.Id.Value));
            }

            if (!IsInputKindCompatible(binding.InputKind, binding.FunctionId))
            {
                issues.Add(Error(
                    "KMP_INPUT_KIND_INCOMPATIBLE",
                    $"Binding kind {binding.InputKind} cannot map to function '{binding.FunctionId}'.",
                    binding.Id.Value));
            }

            if (string.IsNullOrWhiteSpace(binding.FunctionId))
            {
                issues.Add(Error("KMP_FUNCTION_EMPTY", "Binding has an empty FunctionId.", binding.Id.Value));
            }
            else if (!_knownFunctionIds.Contains(binding.FunctionId))
            {
                issues.Add(Error(
                    "KMP_FUNCTION_UNKNOWN",
                    $"FunctionId '{binding.FunctionId}' is not a known Builder function.",
                    binding.Id.Value));
            }

            if (!binding.Context.IsGlobal)
            {
                if (string.IsNullOrWhiteSpace(binding.Context.PageId))
                {
                    issues.Add(Error(
                        "KMP_CONTEXT_INVALID",
                        "Contextual binding requires a page id.",
                        binding.Id.Value));
                }
            }

            var dupKey = $"{binding.PhysicalInputId.Value}|{binding.Context.StableKey}";
            if (!contextPhysicalKeys.Add(dupKey.ToLowerInvariant()))
            {
                issues.Add(Error(
                    "KMP_BINDING_DUP",
                    $"Duplicate binding for physical input '{binding.PhysicalInputId}' in context '{binding.Context.StableKey}'.",
                    binding.Id.Value));
            }

            var priorityKey = $"{binding.PhysicalInputId.Value}|{binding.Context.StableKey}|{binding.Priority}";
            if (!priorityConflicts.TryGetValue(priorityKey, out var siblings))
            {
                siblings = [];
                priorityConflicts[priorityKey] = siblings;
            }

            siblings.Add(binding);
        }

        foreach (var (key, siblings) in priorityConflicts)
        {
            if (siblings.Count > 1)
            {
                issues.Add(Error(
                    "KMP_PRIORITY_CONFLICT",
                    $"Priority conflict for key '{key}' ({siblings.Count} bindings).",
                    siblings[0].Id.Value));
            }
        }
    }

    private static void ValidatePhysicalInputs(
        KeymapDefinition definition,
        List<KeymapValidationIssue> issues)
    {
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var input in definition.PhysicalInputs)
        {
            if (input.Id.IsEmpty)
            {
                issues.Add(Error("KMP_PHYSICAL_ID_EMPTY", "Physical input has an empty id.", input.DisplayName));
                continue;
            }

            if (!seen.Add(input.Id.Value))
            {
                issues.Add(Error(
                    "KMP_PHYSICAL_ID_DUP",
                    $"Duplicate physical input id '{input.Id.Value}'.",
                    input.Id.Value));
            }
        }
    }

    /// <summary>
    /// Axis / switch must not be treated as simple press-only page navigation without parameters.
    /// V1 default OSB bindings are button kinds only — axis/switch remain unbound until dedicated functions exist.
    /// </summary>
    private static bool IsInputKindCompatible(PhysicalInputKind kind, string functionId)
    {
        if (string.IsNullOrWhiteSpace(functionId))
        {
            return false;
        }

        // Axis and 3-position switch are never compatible with plain page navigation FunctionIds.
        if (kind is PhysicalInputKind.Axis or PhysicalInputKind.Switch3Position)
        {
            return functionId.StartsWith("mfd.hw.", StringComparison.OrdinalIgnoreCase)
                || functionId.StartsWith("mfd.axis.", StringComparison.OrdinalIgnoreCase)
                || functionId.StartsWith("mfd.switch.", StringComparison.OrdinalIgnoreCase);
        }

        return true;
    }

    private static KeymapValidationIssue Error(string code, string message, string? targetId) =>
        new(ValidationSeverity.Error, code, message, targetId);
}
