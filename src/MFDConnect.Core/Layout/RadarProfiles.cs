using MFDConnect.Core.Builder;
using MFDConnect.Shared.Models.Builder;
using MFDConnect.Shared.Models.Layout;
using MFDConnect.Shared.Models.Mfd;

namespace MFDConnect.Core.Layout;

internal static class RadarProfiles
{
    // Keep the HOME wire id and physical position. Only move the former local commands.
    internal const string Marker = "radarContextsV1";
    internal static MfdLayoutDefinition Upgrade(MfdLayoutDefinition layout)
    {
        if (layout.EffectiveMetadata.ContainsKey(Marker)) return layout;
        return layout with
        {
            Metadata = new Dictionary<string, string>(layout.EffectiveMetadata) { [Marker] = "1" },
            FunctionAssignments = layout.FunctionAssignments.Select(f =>
                f.PageId == "page.environment" && !f.FunctionId.StartsWith("mfd.radar.", StringComparison.Ordinal)
                    ? f with { PageId = "page.weather" } : f).ToArray()
        };
    }

    internal static BuilderDefinition Upgrade(BuilderDefinition builder)
    {
        if (builder.Pages.Any(p => p.Id.Value == "page.weather") ||
            !builder.Pages.Any(p => p.Id.Value == "page.environment" && p.RuntimePageKey == MfdPageKey.Environment))
            return builder;
        var defaults = DefaultBuilderDefinitionFactory.Create();
        var radar = defaults.Pages.Single(p => p.RuntimePageKey == MfdPageKey.Radar);
        var actions = builder.Actions.Select(a => a.FunctionId switch
        {
            MfdNavigationFunctionIds.PageEnvironment => a with { Label = "RDR" },
            MfdNavigationFunctionIds.PageWeather => a with { Label = "WX", TargetPageId = new BuilderPageId("page.weather") },
            _ => a
        }).ToList();
        foreach (var a in defaults.Actions.Where(a => a.FunctionId == MfdNavigationFunctionIds.PageWeather ||
            a.FunctionId?.StartsWith("mfd.radar.", StringComparison.Ordinal) == true))
            if (!actions.Any(existing => existing.FunctionId == a.FunctionId)) actions.Add(a);
        return builder with
        {
            Actions = actions,
            Pages = builder.Pages.Select(p => p.Id.Value == "page.environment"
                ? p with { Id = new("page.weather"), Title = "WEATHER", ShortLabel = "WX", Order = 16 }
                : p with { OsbSlots = p.OsbSlots?.Select(s => s.ActionId?.Value == "action.page.env"
                    ? s with { Title = "RDR" } : s).ToArray() }).Append(radar).ToArray()
        };
    }
}
