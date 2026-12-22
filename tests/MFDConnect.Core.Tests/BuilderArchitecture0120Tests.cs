using MFDConnect.Core.Builder;
using MFDConnect.Core.DependencyInjection;
using MFDConnect.Shared;
using MFDConnect.Shared.Contracts;
using MFDConnect.Shared.Models.Builder;
using MFDConnect.Shared.Models.Mfd;
using Microsoft.Extensions.DependencyInjection;

namespace MFDConnect.Core.Tests;

/// <summary>012.0 — Builder V1 architecture foundation.</summary>
public sealed class BuilderArchitecture0120Tests
{
    [Fact]
    public void ProductInfo_Is_0_12_0_Or_Newer_ArchitectureBaseline()
    {
        // 012.0 introduced 0.12.0; later modules keep Builder architecture contracts.
        Assert.True(Version.Parse(ProductInfo.Version) >= Version.Parse("0.12.0"));
    }

    [Fact]
    public void DefaultDefinition_Validates_Clean()
    {
        var definition = DefaultBuilderDefinitionFactory.Create();
        var result = new BuilderDefinitionValidator().Validate(definition);

        Assert.True(result.IsValid, string.Join("; ", result.Issues.Select(i => $"{i.Code}:{i.Message}")));
        Assert.Equal(0, result.ErrorCount);
        Assert.Equal(DefaultBuilderDefinitionFactory.DefinitionStableId, definition.Id.Value);
        Assert.Equal(DefaultBuilderDefinitionFactory.RootPageId, definition.RootPageId.Value);
        Assert.Equal(BuilderRuntimePageKeys.OwnedByDefaultBuilder().Length, definition.Pages.Count);
        Assert.All(
            BuilderRuntimePageKeys.CivilOnly,
            key => Assert.DoesNotContain(definition.Pages, p => p.RuntimePageKey == key));
    }

    [Fact]
    public void DefaultDefinition_CoversAllRuntimePageKeys_Uniquely()
    {
        var definition = DefaultBuilderDefinitionFactory.Create();
        var keys = definition.Pages
            .Select(p => p.RuntimePageKey)
            .Where(k => k is not null)
            .Select(k => k!.Value)
            .ToArray();

        var expected = BuilderRuntimePageKeys.OwnedByDefaultBuilder();
        Assert.Equal(expected.Length, keys.Length);
        Assert.Equal(keys.Length, keys.Distinct().Count());
        Assert.Equal(expected.OrderBy(k => k), keys.OrderBy(k => k));
        Assert.All(BuilderRuntimePageKeys.CivilOnly, key => Assert.DoesNotContain(key, keys));
    }

    [Fact]
    public void Validator_Detects_DuplicatePageIds()
    {
        var baseDef = DefaultBuilderDefinitionFactory.Create();
        var dup = baseDef.Pages[0] with { Id = baseDef.Pages[1].Id };
        var broken = baseDef with
        {
            Pages = baseDef.Pages.Select((p, i) => i == 0 ? dup : p).ToArray(),
        };

        var result = new BuilderDefinitionValidator().Validate(broken);
        Assert.False(result.IsValid);
        Assert.Contains(result.Issues, i => i.Code == "BLD_PAGE_ID_DUP");
    }

    [Fact]
    public void Validator_Detects_MissingActionReference_OnOsb()
    {
        var baseDef = DefaultBuilderDefinitionFactory.Create();
        var home = baseDef.Pages.Single(p => p.Id.Value == "page.home");
        var badSlot = home.EffectiveOsbSlots[0] with
        {
            ActionId = new BuilderActionId("action.does-not-exist"),
        };
        var patchedHome = home with
        {
            OsbSlots = home.EffectiveOsbSlots.Select((s, i) => i == 0 ? badSlot : s).ToArray(),
        };
        var broken = baseDef with
        {
            Pages = baseDef.Pages.Select(p => p.Id.Value == "page.home" ? patchedHome : p).ToArray(),
        };

        var result = new BuilderDefinitionValidator().Validate(broken);
        Assert.False(result.IsValid);
        Assert.Contains(result.Issues, i => i.Code == "BLD_OSB_ACTION_MISSING");
    }

    [Fact]
    public void Validator_Detects_OrphanPage()
    {
        var baseDef = DefaultBuilderDefinitionFactory.Create();
        var orphan = new BuilderPageDefinition(
            Id: new BuilderPageId("page.orphan"),
            Title: "ORPHAN",
            ShortLabel: "ORPH",
            Order: 99,
            IsEntrypoint: false,
            ContentZones:
            [
                new BuilderContentZoneDefinition(
                    new BuilderContentZoneId("page.orphan.zone.main"),
                    BuilderContentZoneKind.Main,
                    "Main"),
            ]);

        var broken = baseDef with { Pages = baseDef.Pages.Append(orphan).ToArray() };
        var result = new BuilderDefinitionValidator().Validate(broken);

        Assert.False(result.IsValid);
        Assert.Contains(result.Issues, i => i.Code == "BLD_PAGE_ORPHAN" && i.TargetId == "page.orphan");
    }

    [Fact]
    public void Validator_Detects_DuplicateOsbEdgeIndex()
    {
        var baseDef = DefaultBuilderDefinitionFactory.Create();
        var home = baseDef.Pages.Single(p => p.Id.Value == "page.home");
        var dup = home.EffectiveOsbSlots[1] with
        {
            Id = new BuilderOsbSlotId("home.osb.dup"),
            Edge = home.EffectiveOsbSlots[0].Edge,
            Index = home.EffectiveOsbSlots[0].Index,
        };
        var patched = home with
        {
            OsbSlots = home.EffectiveOsbSlots.Append(dup).ToArray(),
        };
        var broken = baseDef with
        {
            Pages = baseDef.Pages.Select(p => p.Id.Value == "page.home" ? patched : p).ToArray(),
        };

        var result = new BuilderDefinitionValidator().Validate(broken);
        Assert.False(result.IsValid);
        Assert.Contains(result.Issues, i => i.Code == "BLD_OSB_EDGE_INDEX_DUP");
    }

    [Fact]
    public void Validator_Detects_MissingWidgetZone()
    {
        var baseDef = DefaultBuilderDefinitionFactory.Create();
        var home = baseDef.Pages.Single(p => p.Id.Value == "page.home");
        var badWidget = home.EffectiveWidgets[0] with
        {
            ZoneId = new BuilderContentZoneId("zone.missing"),
        };
        var patched = home with { Widgets = [badWidget] };
        var broken = baseDef with
        {
            Pages = baseDef.Pages.Select(p => p.Id.Value == "page.home" ? patched : p).ToArray(),
        };

        var result = new BuilderDefinitionValidator().Validate(broken);
        Assert.False(result.IsValid);
        Assert.Contains(result.Issues, i => i.Code == "BLD_WIDGET_ZONE_MISSING");
    }

    [Fact]
    public void RuntimeService_LoadsAndExposes_DefaultDefinition()
    {
        var service = CreateService();
        Assert.True(service.IsLoaded);
        Assert.True(service.Validation.IsValid);
        Assert.True(service.TryGetPage("page.map", out var map));
        Assert.Equal("MAP", map.Title);
        Assert.Equal(MfdPageKey.Map, map.RuntimePageKey);

        var osb = service.GetOsbSlots("page.home");
        Assert.Contains(osb, s => s.Title == "HUD" && s.ActionId is { Value: "action.page.hud" });
    }

    [Fact]
    public void RuntimeCatalog_ProjectsOnlyFromBuilder_NoInventedPages()
    {
        var provider = BuildProvider();
        var catalog = provider.GetRequiredService<IBuilderRuntimeCatalog>();
        var runtime = provider.GetRequiredService<IBuilderRuntimeService>();

        Assert.True(catalog.IsReady);
        Assert.Equal(runtime.Definition.RootPageId.Value, catalog.RootPageId);
        Assert.Equal(runtime.Definition.Pages.Count, catalog.Pages.Count);

        Assert.True(catalog.TryGetPageByRuntimeKey(MfdPageKey.Checklist, out var checklist));
        Assert.Equal("page.checklist", checklist.PageId);
        Assert.Contains(checklist.Widgets, w => w.Kind == BuilderWidgetKind.ChecklistPanel);
        Assert.Contains(checklist.Zones, z => z.Kind == BuilderContentZoneKind.Main);

        var homeOsb = catalog.GetOsbSlots("page.home");
        Assert.Contains(homeOsb, o =>
            o.Edge == BuilderOsbEdge.Left
            && o.Index == 7
            && o.Title == "MAP"
            && o.FunctionId == MfdNavigationFunctionIds.PageMap
            && o.TargetPageId == "page.map");
    }

    [Fact]
    public void AddMfdCore_RegistersBuilderSingletons()
    {
        var provider = BuildProvider();

        Assert.Same(
            provider.GetRequiredService<IBuilderRuntimeService>(),
            provider.GetRequiredService<IBuilderRuntimeService>());
        Assert.Same(
            provider.GetRequiredService<IBuilderRuntimeCatalog>(),
            provider.GetRequiredService<IBuilderRuntimeCatalog>());
        Assert.Same(
            provider.GetRequiredService<IBuilderDefinitionValidator>(),
            provider.GetRequiredService<IBuilderDefinitionValidator>());
    }

    [Fact]
    public void Builder_HasNoForbiddenLayerDependencies_InSourceTree()
    {
        var repoRoot = FindRepoRoot();
        var builderDir = Path.Combine(repoRoot, "src", "MFDConnect.Core", "Builder");
        Assert.True(Directory.Exists(builderDir));

        foreach (var file in Directory.EnumerateFiles(builderDir, "*.cs"))
        {
            var text = File.ReadAllText(file);
            Assert.DoesNotContain("MFDConnect.UI", text, StringComparison.Ordinal);
            Assert.DoesNotContain("MFDConnect.SimConnect", text, StringComparison.Ordinal);
            Assert.DoesNotContain("MFDConnect.Hardware", text, StringComparison.Ordinal);
            Assert.DoesNotContain("Microsoft.UI", text, StringComparison.Ordinal);
            Assert.DoesNotContain("HidSharp", text, StringComparison.Ordinal);
        }

        var sharedBuilder = Path.Combine(repoRoot, "src", "MFDConnect.Shared", "Models", "Builder");
        Assert.True(Directory.Exists(sharedBuilder));
        foreach (var file in Directory.EnumerateFiles(sharedBuilder, "*.cs"))
        {
            var text = File.ReadAllText(file);
            Assert.DoesNotContain("MFDConnect.Core", text, StringComparison.Ordinal);
            Assert.DoesNotContain("MFDConnect.UI", text, StringComparison.Ordinal);
            Assert.DoesNotContain("Microsoft.UI", text, StringComparison.Ordinal);
        }
    }

    private static IBuilderRuntimeService CreateService()
    {
        var source = new InMemoryBuilderDefinitionSource();
        var validator = new BuilderDefinitionValidator();
        return new BuilderRuntimeService(source, validator);
    }

    private static ServiceProvider BuildProvider()
    {
        var services = new ServiceCollection();
        services.AddMfdCore();
        return services.BuildServiceProvider();
    }

    private static string FindRepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null)
        {
            if (File.Exists(Path.Combine(dir.FullName, "src", "MFDConnect.sln"))
                && Directory.Exists(Path.Combine(dir.FullName, "src")))
            {
                return dir.FullName;
            }

            dir = dir.Parent;
        }

        throw new InvalidOperationException("Repository root not found from test base directory.");
    }
}
