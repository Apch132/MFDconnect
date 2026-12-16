using MFDConnect.Core.Builder;
using MFDConnect.Core.DependencyInjection;
using MFDConnect.Persistence.DependencyInjection;
using MFDConnect.Shared;
using MFDConnect.Shared.Contracts;
using MFDConnect.Shared.Models.Builder;
using MFDConnect.Shared.Models.Configuration;
using MFDConnect.Shared.Models.Mfd;
using Microsoft.Extensions.DependencyInjection;

namespace MFDConnect.Core.Tests;

/// <summary>012.4 — advanced Builder coherence validation · report · diagnostics.</summary>
public sealed class BuilderAdvancedValidation0124Tests
{
    [Fact]
    public void ProductInfo_Is_0_12_5()
    {
        Assert.Equal("1.0.0", ProductInfo.Version);
    }

    [Fact]
    public void DefaultDefinition_Is_Module_012_5_And_ValidWithWarnings()
    {
        var definition = DefaultBuilderDefinitionFactory.Create();
        var result = new BuilderDefinitionValidator().Validate(definition);

        Assert.Equal("012.5", definition.EffectiveMetadata["module"]);
        Assert.True(result.IsValid, string.Join("; ", result.Report.Errors.Select(i => $"{i.Code}:{i.Message}")));
        Assert.Equal(0, result.ErrorCount);
        Assert.True(result.WarningCount > 0);
        Assert.Equal(BuilderValidationStatus.ValidWithWarnings, result.Status);
        Assert.Contains(result.Issues, i => i.Code == "BLD_PAGE_HYBRID" && i.TargetId == "page.hud");
        Assert.DoesNotContain(result.Issues, i => i.Code == "BLD_PAGE_HYBRID" && i.TargetId == "page.engine");
        Assert.Empty(result.Report.UnreachablePages);
        Assert.Contains(result.Report.Recommendations, r => r.Contains("hybrid", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void DefaultDefinition_DoesNotEmitFalsePositiveBlockingErrors()
    {
        var result = new BuilderDefinitionValidator().Validate(DefaultBuilderDefinitionFactory.Create());

        Assert.Empty(result.Report.Errors);
        Assert.DoesNotContain(result.Issues, i => i.Code == "BLD_PAGE_INACCESSIBLE");
        Assert.DoesNotContain(result.Issues, i => i.Code == "BLD_NAV_SELF_LOOP");
        Assert.DoesNotContain(result.Issues, i => i.Code == "BLD_NAV_DEAD_NEVER");
        Assert.DoesNotContain(result.Issues, i => i.Code == "BLD_NAV_IMPOSSIBLE_SUBPAGE");
        // Known intentional warnings: hybrid HUD/ENGINE · OSB-unreachable AP/ENV · residual unbound locals · BACK label on settings/hardware.
        Assert.Contains(result.Issues, i => i.Code == "BLD_OSB_LABEL_COLLISION");
    }

    [Fact]
    public void Report_ContainsErrorsWarningsStatisticsIgnoredAndRecommendations()
    {
        // Both WX and RDR are bound now. Supply an explicit unbound shortcut for this report.
        var catalog = DefaultBuilderDefinitionFactory.Create();
        var spare = catalog.Actions.Single(a => a.FunctionId == MfdNavigationFunctionIds.PageWeather)
            with { Id = new("action.extra"), FunctionId = null };
        var result = new BuilderDefinitionValidator().Validate(catalog with { Actions = [.. catalog.Actions, spare] });
        var report = result.Report;

        Assert.NotNull(report.Statistics);
        Assert.True(report.Statistics.PageCount > 0);
        Assert.True(report.Statistics.ActionCount > 0);
        Assert.Equal(1, report.Statistics.HybridPageCount);
        Assert.Equal(0, report.Statistics.UnreachablePageCount);
        Assert.Equal(result.ErrorCount, report.Statistics.ErrorCount);
        Assert.Equal(result.WarningCount, report.Statistics.WarningCount);
        Assert.NotEmpty(report.Warnings);
        Assert.NotEmpty(report.IgnoredElements);
        Assert.NotEmpty(report.Recommendations);
        Assert.Contains(report.HybridPages, id => id == "page.hud");
    }

    [Fact]
    public void Validator_Detects_InaccessiblePage()
    {
        var baseDef = DefaultBuilderDefinitionFactory.Create();
        var orphan = new BuilderPageDefinition(
            Id: new BuilderPageId("page.ghost"),
            Title: "GHOST",
            ShortLabel: "GHST",
            Order: 99,
            IsEntrypoint: false,
            ContentZones:
            [
                new BuilderContentZoneDefinition(
                    new BuilderContentZoneId("page.ghost.zone.main"),
                    BuilderContentZoneKind.Main,
                    "Main"),
            ]);

        var broken = baseDef with { Pages = baseDef.Pages.Append(orphan).ToArray() };
        var result = new BuilderDefinitionValidator().Validate(broken);

        Assert.False(result.IsValid);
        Assert.Contains(result.Issues, i => i.Code == "BLD_PAGE_ORPHAN" && i.TargetId == "page.ghost");
        Assert.Contains(result.Issues, i => i.Code == "BLD_PAGE_INACCESSIBLE" && i.TargetId == "page.ghost");
        Assert.Equal(BuilderValidationStatus.Invalid, result.Status);
    }

    [Fact]
    public void Validator_Detects_OrphanSubPage()
    {
        var baseDef = DefaultBuilderDefinitionFactory.Create();
        var home = baseDef.Pages.Single(p => p.Id.Value == "page.home");
        var orphanSub = new BuilderSubPageDefinition(
            new BuilderSubPageId("page.home.sub.orphan"),
            home.Id,
            "ORPHAN SUB",
            "ORPH");
        var patched = home with { SubPages = [orphanSub] };
        var definition = baseDef with
        {
            Pages = baseDef.Pages.Select(p => p.Id.Value == "page.home" ? patched : p).ToArray(),
        };

        var result = new BuilderDefinitionValidator().Validate(definition);
        Assert.True(result.IsValid);
        Assert.Contains(result.Issues, i => i.Code == "BLD_SUBPAGE_ORPHAN" && i.TargetId == "page.home.sub.orphan");
        Assert.Contains(result.Report.OrphanSubPages, id => id == "page.home.sub.orphan");
    }

    [Fact]
    public void Validator_Detects_SelfLoopNavigation()
    {
        var baseDef = DefaultBuilderDefinitionFactory.Create();
        var loop = new BuilderActionDefinition(
            new BuilderActionId("action.loop.home"),
            "LOOP",
            BuilderActionKind.NavigatePage,
            FunctionId: "mfd.loop.home",
            TargetPageId: new BuilderPageId("page.home"));

        var home = baseDef.Pages.Single(p => p.Id.Value == "page.home");
        var slot = new BuilderOsbSlotDefinition(
            new BuilderOsbSlotId("home.osb.loop"),
            BuilderOsbEdge.Bottom,
            1,
            "LOOP",
            new BuilderActionId("action.loop.home"));
        var patchedHome = home with
        {
            OsbSlots = home.EffectiveOsbSlots.Append(slot).ToArray(),
        };

        var definition = baseDef with
        {
            Actions = baseDef.Actions.Append(loop).ToArray(),
            Pages = baseDef.Pages.Select(p => p.Id.Value == "page.home" ? patchedHome : p).ToArray(),
        };

        var result = new BuilderDefinitionValidator().Validate(definition);
        Assert.False(result.IsValid);
        Assert.Contains(result.Issues, i => i.Code == "BLD_NAV_SELF_LOOP");
    }

    [Fact]
    public void Validator_Detects_ImpossibleSubPageDestination()
    {
        var baseDef = DefaultBuilderDefinitionFactory.Create();
        var fuel = baseDef.Pages.Single(p => p.Id.Value == "page.fuel");
        var sub = new BuilderSubPageDefinition(
            new BuilderSubPageId("page.fuel.sub.tanks"),
            fuel.Id,
            "TANKS",
            "TNK");
        var patchedFuel = fuel with { SubPages = [sub] };

        var badNav = new BuilderActionDefinition(
            new BuilderActionId("action.open.wrong"),
            "WRONG",
            BuilderActionKind.OpenSubPage,
            FunctionId: "mfd.open.wrong",
            TargetPageId: new BuilderPageId("page.home"),
            TargetSubPageId: new BuilderSubPageId("page.fuel.sub.tanks"));

        var definition = baseDef with
        {
            Actions = baseDef.Actions.Append(badNav).ToArray(),
            Pages = baseDef.Pages.Select(p => p.Id.Value == "page.fuel" ? patchedFuel : p).ToArray(),
        };

        var result = new BuilderDefinitionValidator().Validate(definition);
        Assert.False(result.IsValid);
        Assert.Contains(result.Issues, i => i.Code == "BLD_NAV_IMPOSSIBLE_SUBPAGE");
    }

    [Fact]
    public void Validator_Detects_DeadNavigationToNeverPage()
    {
        var baseDef = DefaultBuilderDefinitionFactory.Create();
        var map = baseDef.Pages.Single(p => p.Id.Value == "page.map") with
        {
            Visibility = BuilderVisibilityCondition.Never,
        };
        var definition = baseDef with
        {
            Pages = baseDef.Pages.Select(p => p.Id.Value == "page.map" ? map : p).ToArray(),
        };

        var result = new BuilderDefinitionValidator().Validate(definition);
        Assert.False(result.IsValid);
        Assert.Contains(result.Issues, i => i.Code == "BLD_NAV_DEAD_NEVER");
    }

    [Fact]
    public void Validator_Detects_UnreachableAction()
    {
        var ghost = new BuilderActionDefinition(
            new BuilderActionId("action.ghost.local"),
            "GHOST",
            BuilderActionKind.Direct,
            PageActionId: "ghost.do");

        var definition = DefaultBuilderDefinitionFactory.Create() with
        {
            Actions = DefaultBuilderDefinitionFactory.Create().Actions.Append(ghost).ToArray(),
        };

        var result = new BuilderDefinitionValidator().Validate(definition);
        Assert.True(result.IsValid);
        Assert.Contains(result.Issues, i => i.Code == "BLD_ACTION_UNREACHABLE" && i.TargetId == "action.ghost.local");
    }

    [Fact]
    public void Validator_Detects_UnusedUnknownWidget()
    {
        var baseDef = DefaultBuilderDefinitionFactory.Create();
        var home = baseDef.Pages.Single(p => p.Id.Value == "page.home");
        var zone = home.EffectiveContentZones[0];
        var unknown = new BuilderWidgetDefinition(
            new BuilderWidgetId("page.home.widget.unknown"),
            BuilderWidgetKind.Unknown,
            zone.Id,
            "Unknown");
        var patched = home with
        {
            Widgets = home.EffectiveWidgets.Append(unknown).ToArray(),
        };
        var definition = baseDef with
        {
            Pages = baseDef.Pages.Select(p => p.Id.Value == "page.home" ? patched : p).ToArray(),
        };

        var result = new BuilderDefinitionValidator().Validate(definition);
        Assert.True(result.IsValid);
        Assert.Contains(result.Issues, i => i.Code == "BLD_WIDGET_UNUSED_UNKNOWN");
    }

    [Fact]
    public void Validator_Detects_OsbLabelCollision()
    {
        var baseDef = DefaultBuilderDefinitionFactory.Create();
        var home = baseDef.Pages.Single(p => p.Id.Value == "page.home");
        var dup = new BuilderOsbSlotDefinition(
            new BuilderOsbSlotId("home.osb.dup-label"),
            BuilderOsbEdge.Bottom,
            2,
            "HUD",
            new BuilderActionId("action.page.info"));
        var patched = home with
        {
            OsbSlots = home.EffectiveOsbSlots.Append(dup).ToArray(),
        };
        var definition = baseDef with
        {
            Pages = baseDef.Pages.Select(p => p.Id.Value == "page.home" ? patched : p).ToArray(),
        };

        var result = new BuilderDefinitionValidator().Validate(definition);
        Assert.True(result.IsValid);
        Assert.Contains(result.Issues, i => i.Code == "BLD_OSB_LABEL_COLLISION");
    }

    [Fact]
    public void Validator_Detects_VisibilityConflictAndContradiction()
    {
        var baseDef = DefaultBuilderDefinitionFactory.Create();
        var action = baseDef.Actions.Single(a => a.Id.Value == "action.page.map") with
        {
            Visibility = BuilderVisibilityCondition.Never,
        };
        var home = baseDef.Pages.Single(p => p.Id.Value == "page.home") with
        {
            Visibility = BuilderVisibilityCondition.All(
                BuilderVisibilityCondition.Always,
                BuilderVisibilityCondition.Never),
        };

        var definition = baseDef with
        {
            Actions = baseDef.Actions.Select(a => a.Id.Value == "action.page.map" ? action : a).ToArray(),
            Pages = baseDef.Pages.Select(p => p.Id.Value == "page.home" ? home : p).ToArray(),
        };

        var result = new BuilderDefinitionValidator().Validate(definition);
        Assert.True(result.IsValid);
        Assert.Contains(result.Issues, i => i.Code == "BLD_VISIBILITY_CONFLICT");
        Assert.Contains(result.Issues, i => i.Code == "BLD_VISIBILITY_CONTRADICTION");
    }

    [Fact]
    public void Validator_Detects_VisibilityRefMissing_AsError()
    {
        var baseDef = DefaultBuilderDefinitionFactory.Create();
        var home = baseDef.Pages.Single(p => p.Id.Value == "page.home") with
        {
            Visibility = new BuilderVisibilityCondition(BuilderVisibilityKind.FeatureEnabled),
        };
        var definition = baseDef with
        {
            Pages = baseDef.Pages.Select(p => p.Id.Value == "page.home" ? home : p).ToArray(),
        };

        var result = new BuilderDefinitionValidator().Validate(definition);
        Assert.False(result.IsValid);
        Assert.Contains(result.Issues, i => i.Code == "BLD_VISIBILITY_REF_MISSING");
    }

    [Fact]
    public void Validator_Detects_StateKeyConflict()
    {
        var baseDef = DefaultBuilderDefinitionFactory.Create();
        var extra = new BuilderActionDefinition(
            new BuilderActionId("action.engine.focus2"),
            "FOCUS2",
            BuilderActionKind.Option,
            PageActionId: "engine.cycle-focus-2",
            StateKey: "engine.focus");

        var engine = baseDef.Pages.Single(p => p.Id.Value == "page.engine");
        var slot = new BuilderOsbSlotDefinition(
            new BuilderOsbSlotId("page.engine.osb.focus2"),
            BuilderOsbEdge.Left,
            2,
            "FOCUS2",
            new BuilderActionId("action.engine.focus2"));
        var patched = engine with
        {
            OsbSlots = engine.EffectiveOsbSlots.Append(new BuilderOsbSlotDefinition(new("page.engine.osb.focus"), BuilderOsbEdge.Right, 4, "FOCUS", new BuilderActionId("action.engine.focus"))).Append(slot).ToArray(),
        };

        var definition = baseDef with
        {
            Actions = baseDef.Actions.Append(extra).ToArray(),
            Pages = baseDef.Pages.Select(p => p.Id.Value == "page.engine" ? patched : p).ToArray(),
        };

        var result = new BuilderDefinitionValidator().Validate(definition);
        Assert.True(result.IsValid);
        Assert.Contains(result.Issues, i => i.Code == "BLD_STATE_KEY_CONFLICT");
    }

    [Fact]
    public void Validator_Detects_NavigationCycle_AsWarning()
    {
        var baseDef = DefaultBuilderDefinitionFactory.Create();
        var toHome = new BuilderActionDefinition(
            new BuilderActionId("action.map.to-home"),
            "HOME",
            BuilderActionKind.NavigatePage,
            FunctionId: "mfd.map.to-home",
            TargetPageId: new BuilderPageId("page.home"));

        var map = baseDef.Pages.Single(p => p.Id.Value == "page.map");
        var slot = new BuilderOsbSlotDefinition(
            new BuilderOsbSlotId("page.map.osb.to-home"),
            BuilderOsbEdge.Right,
            9,
            "HOME NAV",
            new BuilderActionId("action.map.to-home"));
        var patchedMap = map with
        {
            OsbSlots = map.EffectiveOsbSlots.Append(slot).ToArray(),
        };

        var definition = baseDef with
        {
            Actions = baseDef.Actions.Append(toHome).ToArray(),
            Pages = baseDef.Pages.Select(p => p.Id.Value == "page.map" ? patchedMap : p).ToArray(),
        };

        var result = new BuilderDefinitionValidator().Validate(definition);
        Assert.True(result.IsValid);
        Assert.Contains(result.Issues, i => i.Code == "BLD_NAV_CYCLE");
    }

    [Fact]
    public void Runtime_AcceptsWarnings_RejectsOnlyBlockingErrors()
    {
        var source = new InMemoryBuilderDefinitionSource();
        var service = new BuilderRuntimeService(source, new BuilderDefinitionValidator());

        Assert.True(service.IsLoaded);
        Assert.True(service.Validation.IsValid);
        Assert.Equal(BuilderValidationStatus.ValidWithWarnings, service.Validation.Status);
        Assert.True(service.Diagnostics.WarningCount > 0);
        Assert.Equal(0, service.Diagnostics.ErrorCount);
        Assert.Equal(BuilderValidationStatus.ValidWithWarnings, service.Diagnostics.ValidationStatus);
        Assert.Contains(service.Diagnostics.EffectiveHybridPages, id => id == "page.hud");
        Assert.Empty(service.Diagnostics.EffectiveUnreachablePages);
        Assert.Contains("validationStatus=", service.Diagnostics.Summary, StringComparison.Ordinal);
        Assert.Contains("warnings=", service.Diagnostics.Summary, StringComparison.Ordinal);
    }

    [Fact]
    public void Runtime_FallsBack_OnBlockingErrors()
    {
        var broken = DefaultBuilderDefinitionFactory.Create() with
        {
            Pages = Array.Empty<BuilderPageDefinition>(),
        };
        var source = new InMemoryBuilderDefinitionSource(() => broken);
        var service = new BuilderRuntimeService(source, new BuilderDefinitionValidator());

        Assert.True(service.IsLoaded);
        Assert.Equal(DefaultBuilderDefinitionFactory.DefinitionStableId, service.Definition.Id.Value);
        Assert.Equal(BuilderDefinitionSourceKind.EmbeddedFallback, service.Diagnostics.ActiveSource);
        Assert.Contains("failed validation", service.Diagnostics.LastFallbackReason, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Diagnostics_ExposeAdvancedFields_ViaDi()
    {
        var services = new ServiceCollection();
        services.AddMfdPersistence();
        services.AddMfdCore();
        using var provider = services.BuildServiceProvider();

        var diagnostics = provider.GetRequiredService<IBuilderLoadDiagnostics>().Current;
        Assert.Equal(BuilderValidationStatus.ValidWithWarnings, diagnostics.ValidationStatus);
        Assert.True(diagnostics.WarningCount > 0);
        Assert.Equal(0, diagnostics.ErrorCount);
        Assert.Single(diagnostics.EffectiveHybridPages);
        Assert.Empty(diagnostics.EffectiveUnreachablePages);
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
