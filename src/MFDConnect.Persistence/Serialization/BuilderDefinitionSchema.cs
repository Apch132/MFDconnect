using MFDConnect.Shared.Models.Builder;

namespace MFDConnect.Persistence.Serialization;

/// <summary>
/// Persistence schema gate for Builder documents.
/// Rejects incompatible versions; optional fields are tolerated via defaults.
/// </summary>
internal static class BuilderDefinitionSchema
{
    public const int CurrentDocumentVersion = BuilderDefinition.CurrentSchemaVersion;

    public static bool IsSupported(int documentVersion) =>
        documentVersion == CurrentDocumentVersion;

    public static BuilderDefinitionDocument PrepareForRead(BuilderDefinitionDocument document)
    {
        ArgumentNullException.ThrowIfNull(document);

        document.Pages ??= [];
        document.Actions ??= [];
        document.Metadata ??= new Dictionary<string, string>(StringComparer.Ordinal);

        foreach (var action in document.Actions)
        {
            action.Parameters ??= new Dictionary<string, string>(StringComparer.Ordinal);
            PrepareVisibility(action.Visibility);
        }

        foreach (var page in document.Pages)
        {
            page.SubPages ??= [];
            page.Zones ??= [];
            page.Widgets ??= [];
            page.OsbSlots ??= [];
            PrepareVisibility(page.Visibility);

            foreach (var sub in page.SubPages)
            {
                sub.Zones ??= [];
                sub.Widgets ??= [];
                sub.OsbSlots ??= [];
                PrepareVisibility(sub.Visibility);
            }

            foreach (var zone in page.Zones)
            {
                PrepareVisibility(zone.Visibility);
            }

            foreach (var widget in page.Widgets)
            {
                widget.Parameters ??= new Dictionary<string, string>(StringComparer.Ordinal);
                PrepareVisibility(widget.Visibility);
            }

            foreach (var osb in page.OsbSlots)
            {
                PrepareVisibility(osb.Visibility);
            }
        }

        return document;
    }

    private static void PrepareVisibility(BuilderVisibilityDocument? visibility)
    {
        if (visibility is null)
        {
            return;
        }

        visibility.Children ??= [];
        foreach (var child in visibility.Children)
        {
            PrepareVisibility(child);
        }
    }
}
