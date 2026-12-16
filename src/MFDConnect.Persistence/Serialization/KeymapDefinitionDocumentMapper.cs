using MFDConnect.Shared.Models.Keymap;

namespace MFDConnect.Persistence.Serialization;

/// <summary>
/// Maps persistence DTOs ↔ domain Keymap models. Persistence types stay internal.
/// PhysicalInputId values are preserved verbatim — never derived from list position or display names.
/// </summary>
internal static class KeymapDefinitionDocumentMapper
{
    public static KeymapDefinition ToModel(KeymapDefinitionDocument document)
    {
        ArgumentNullException.ThrowIfNull(document);

        if (string.IsNullOrWhiteSpace(document.DefinitionId))
        {
            throw new InvalidOperationException("Keymap definitionId is missing.");
        }

        if (string.IsNullOrWhiteSpace(document.ActiveProfileId))
        {
            throw new InvalidOperationException("Keymap activeProfileId is missing.");
        }

        var physicalInputs = document.PhysicalInputs
            .Select(ToPhysicalInput)
            .ToArray();

        var profiles = document.Profiles
            .Select(ToProfile)
            .ToArray();

        IReadOnlyDictionary<string, string>? metadata = null;
        if (document.Metadata is { Count: > 0 })
        {
            metadata = document.Metadata
                .OrderBy(kv => kv.Key, StringComparer.Ordinal)
                .ToDictionary(kv => kv.Key, kv => kv.Value, StringComparer.Ordinal);
        }

        return new KeymapDefinition(
            Id: new KeymapDefinitionId(document.DefinitionId),
            DisplayName: document.DisplayName ?? string.Empty,
            SchemaVersion: document.SchemaVersion,
            ActiveProfileId: new KeymapProfileId(document.ActiveProfileId),
            Profiles: profiles,
            PhysicalInputs: physicalInputs,
            Metadata: metadata);
    }

    public static KeymapDefinitionDocument ToDocument(KeymapDefinition definition, DateTimeOffset? writtenAtUtc = null)
    {
        ArgumentNullException.ThrowIfNull(definition);

        return new KeymapDefinitionDocument
        {
            SchemaVersion = definition.SchemaVersion,
            DefinitionId = definition.Id.Value,
            DisplayName = definition.DisplayName,
            ActiveProfileId = definition.ActiveProfileId.Value,
            Profiles = definition.Profiles
                .OrderBy(p => p.Id.Value, StringComparer.Ordinal)
                .Select(ToProfileDocument)
                .ToList(),
            PhysicalInputs = definition.PhysicalInputs
                .OrderBy(p => p.Id.Value, StringComparer.OrdinalIgnoreCase)
                .Select(ToPhysicalInputDocument)
                .ToList(),
            Metadata = definition.EffectiveMetadata.Count == 0
                ? null
                : definition.EffectiveMetadata
                    .OrderBy(kv => kv.Key, StringComparer.Ordinal)
                    .ToDictionary(kv => kv.Key, kv => kv.Value, StringComparer.Ordinal),
            WrittenAtUtc = writtenAtUtc ?? DateTimeOffset.UtcNow,
        };
    }

    private static KeymapProfile ToProfile(KeymapProfileDocument profile)
    {
        if (string.IsNullOrWhiteSpace(profile.Id))
        {
            throw new InvalidOperationException("Keymap profile id is missing.");
        }

        IReadOnlyDictionary<string, string>? metadata = null;
        if (profile.Metadata is { Count: > 0 })
        {
            metadata = profile.Metadata
                .OrderBy(kv => kv.Key, StringComparer.Ordinal)
                .ToDictionary(kv => kv.Key, kv => kv.Value, StringComparer.Ordinal);
        }

        return new KeymapProfile(
            Id: new KeymapProfileId(profile.Id),
            Name: profile.Name ?? string.Empty,
            SchemaVersion: profile.SchemaVersion,
            Bindings: profile.Bindings.Select(ToBinding).ToArray(),
            DisplayName: profile.DisplayName,
            CreatedAtUtc: profile.CreatedAtUtc,
            UpdatedAtUtc: profile.UpdatedAtUtc,
            Metadata: metadata);
    }

    private static KeymapProfileDocument ToProfileDocument(KeymapProfile profile) =>
        new()
        {
            Id = profile.Id.Value,
            Name = profile.Name,
            SchemaVersion = profile.SchemaVersion,
            DisplayName = profile.DisplayName,
            CreatedAtUtc = profile.CreatedAtUtc,
            UpdatedAtUtc = profile.UpdatedAtUtc,
            Bindings = profile.Bindings
                .OrderBy(b => b.Id.Value, StringComparer.Ordinal)
                .Select(ToBindingDocument)
                .ToList(),
            Metadata = profile.EffectiveMetadata.Count == 0
                ? null
                : profile.EffectiveMetadata
                    .OrderBy(kv => kv.Key, StringComparer.Ordinal)
                    .ToDictionary(kv => kv.Key, kv => kv.Value, StringComparer.Ordinal),
        };

    private static KeymapBinding ToBinding(KeymapBindingDocument binding)
    {
        if (string.IsNullOrWhiteSpace(binding.Id))
        {
            throw new InvalidOperationException("Keymap binding id is missing.");
        }

        if (string.IsNullOrWhiteSpace(binding.PhysicalInputId))
        {
            throw new InvalidOperationException($"Keymap binding '{binding.Id}' is missing physicalInputId.");
        }

        if (!TryParseRequiredEnum<PhysicalInputKind>(binding.InputKind, out var inputKind))
        {
            throw new InvalidOperationException(
                $"Keymap binding '{binding.Id}' has unknown inputKind '{binding.InputKind}'.");
        }

        if (!TryParseRequiredEnum<KeymapBindingOrigin>(binding.Origin, out var origin))
        {
            // Unknown origin is explicit — treat as Fallback rather than inventing Default silently.
            if (string.IsNullOrWhiteSpace(binding.Origin))
            {
                origin = KeymapBindingOrigin.Default;
            }
            else
            {
                throw new InvalidOperationException(
                    $"Keymap binding '{binding.Id}' has unknown origin '{binding.Origin}'.");
            }
        }

        IReadOnlyDictionary<string, string>? parameters = null;
        if (binding.Parameters is { Count: > 0 })
        {
            parameters = binding.Parameters
                .OrderBy(kv => kv.Key, StringComparer.Ordinal)
                .ToDictionary(kv => kv.Key, kv => kv.Value, StringComparer.Ordinal);
        }

        var context = binding.Context is null
            ? KeymapBindingContext.Global
            : new KeymapBindingContext(binding.Context.PageId, binding.Context.SubPageId);

        return new KeymapBinding(
            Id: new KeymapBindingId(binding.Id),
            PhysicalInputId: new PhysicalInputId(binding.PhysicalInputId),
            InputKind: inputKind,
            FunctionId: binding.FunctionId ?? string.Empty,
            Context: context,
            IsEnabled: binding.IsEnabled,
            Priority: binding.Priority,
            Origin: origin,
            Parameters: parameters);
    }

    private static KeymapBindingDocument ToBindingDocument(KeymapBinding binding) =>
        new()
        {
            Id = binding.Id.Value,
            PhysicalInputId = binding.PhysicalInputId.Value,
            InputKind = binding.InputKind.ToString(),
            FunctionId = binding.FunctionId,
            Context = binding.Context.IsGlobal
                ? null
                : new KeymapBindingContextDocument
                {
                    PageId = binding.Context.PageId,
                    SubPageId = binding.Context.SubPageId,
                },
            IsEnabled = binding.IsEnabled,
            Priority = binding.Priority,
            Origin = binding.Origin.ToString(),
            Parameters = binding.EffectiveParameters.Count == 0
                ? null
                : binding.EffectiveParameters
                    .OrderBy(kv => kv.Key, StringComparer.Ordinal)
                    .ToDictionary(kv => kv.Key, kv => kv.Value, StringComparer.Ordinal),
        };

    private static PhysicalInputDescriptor ToPhysicalInput(PhysicalInputDocument input)
    {
        if (string.IsNullOrWhiteSpace(input.Id))
        {
            throw new InvalidOperationException("Keymap physical input id is missing.");
        }

        if (!TryParseRequiredEnum<PhysicalInputKind>(input.Kind, out var kind))
        {
            throw new InvalidOperationException(
                $"Keymap physical input '{input.Id}' has unknown kind '{input.Kind}'.");
        }

        IReadOnlyDictionary<string, string>? metadata = null;
        if (input.Metadata is { Count: > 0 })
        {
            metadata = input.Metadata
                .OrderBy(kv => kv.Key, StringComparer.Ordinal)
                .ToDictionary(kv => kv.Key, kv => kv.Value, StringComparer.Ordinal);
        }

        return new PhysicalInputDescriptor(
            Id: new PhysicalInputId(input.Id),
            Kind: kind,
            DisplayName: input.DisplayName ?? string.Empty,
            BezelIndex: input.BezelIndex,
            Metadata: metadata);
    }

    private static PhysicalInputDocument ToPhysicalInputDocument(PhysicalInputDescriptor input) =>
        new()
        {
            Id = input.Id.Value,
            Kind = input.Kind.ToString(),
            DisplayName = input.DisplayName,
            BezelIndex = input.BezelIndex,
            Metadata = input.EffectiveMetadata.Count == 0
                ? null
                : input.EffectiveMetadata
                    .OrderBy(kv => kv.Key, StringComparer.Ordinal)
                    .ToDictionary(kv => kv.Key, kv => kv.Value, StringComparer.Ordinal),
        };

    private static bool TryParseRequiredEnum<TEnum>(string? value, out TEnum parsed)
        where TEnum : struct, Enum
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            parsed = default;
            return false;
        }

        return Enum.TryParse(value, ignoreCase: true, out parsed);
    }
}
