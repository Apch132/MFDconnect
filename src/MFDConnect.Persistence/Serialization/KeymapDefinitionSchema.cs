using MFDConnect.Shared.Models.Keymap;

namespace MFDConnect.Persistence.Serialization;

/// <summary>
/// Persistence schema gate for Keymap documents.
/// Rejects incompatible versions; optional collections are normalized via defaults.
/// Future migrations plug in here without changing Runtime contracts.
/// </summary>
internal static class KeymapDefinitionSchema
{
    public const int CurrentSchemaVersion = KeymapDefinition.CurrentSchemaVersion;

    public static bool IsSupported(int schemaVersion) =>
        schemaVersion == CurrentSchemaVersion;

    public static KeymapDefinitionDocument PrepareForRead(KeymapDefinitionDocument document)
    {
        ArgumentNullException.ThrowIfNull(document);

        document.Profiles ??= [];
        document.PhysicalInputs ??= [];
        document.Metadata ??= new Dictionary<string, string>(StringComparer.Ordinal);

        foreach (var profile in document.Profiles)
        {
            profile.Bindings ??= [];
            profile.Metadata ??= new Dictionary<string, string>(StringComparer.Ordinal);

            foreach (var binding in profile.Bindings)
            {
                binding.Parameters ??= new Dictionary<string, string>(StringComparer.Ordinal);
                binding.Context ??= new KeymapBindingContextDocument();
            }
        }

        foreach (var input in document.PhysicalInputs)
        {
            input.Metadata ??= new Dictionary<string, string>(StringComparer.Ordinal);
        }

        return document;
    }
}
