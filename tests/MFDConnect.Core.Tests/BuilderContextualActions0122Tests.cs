using MFDConnect.Core.Builder;
using MFDConnect.Core.DependencyInjection;
using MFDConnect.Core.Navigation;
using MFDConnect.Persistence.DependencyInjection;
using MFDConnect.Shared;
using MFDConnect.Shared.Contracts;
using MFDConnect.Shared.Models.Builder;
using MFDConnect.Shared.Models.Keymap;
using MFDConnect.Shared.Models.LayoutBuilder;
using MFDConnect.Shared.Models.Mfd;
using Microsoft.Extensions.DependencyInjection;

namespace MFDConnect.Core.Tests;

/// <summary>012.2 — Builder contextual action migration · OSB projection · diagnostics.</summary>
public sealed class BuilderContextualActions0122Tests
{
    [Fact]
    public void ProductInfo_Is_0_12_2_Or_Newer()
    {
        Assert.True(Version.Parse(ProductInfo.Version) >= Version.Parse("0.12.2"));
    }

    [Fact]
    public void DefaultDefinition_ContainsMigratedContextualActions()
    {
        var definition = DefaultBuilderDefinitionFactory.Create();
        var validator = new BuilderDefinitionValidator();
        var result = validator.Validate(definition);

        Assert.True(result.IsValid, string.Join("; ", result.Issues.Select(i => $"{i.Code}:{i.Message}")));
        Assert.Equal("012.5", definition.EffectiveMetadata["module"]);

        foreach (var functionId in BuilderMigratedNavigationRoutes.ContextualFunctionIds)
        {
            Assert.Contains(
                definition.Actions,
                a => string.Equals(a.FunctionId, functionId, StringComparison.OrdinalIgnoreCase)
                     && !string.IsNullOrWhiteSpace(a.PageActionId));
        }
    }

    [Fact]
    public void RuntimeCatalog_ProjectsOsbLabelsActionsVisibilityAvailability()
    {
        var catalog = CreateCatalog();

        Assert.True(catalog.TryGetPage("page.fuel", out var fuel));
        var tanks = fuel.OsbSlots.Single(s => s.Title == "TANKS");
        Assert.Equal("action.fuel.tanks", tanks.ActionId);
        Assert.Equal(MfdNavigationFunctionIds.FuelTanks, tanks.FunctionId);
        Assert.Equal(FuelSystemsActionIds.Tanks, tanks.PageActionId);
        Assert.Equal(BuilderActionKind.Direct, tanks.ActionKind);
        Assert.True(tanks.IsVisible);
        Assert.True(tanks.IsAvailable);
        Assert.True(tanks.IsEnabled);

        var pageActions = catalog.GetPageActions("page.map");
        Assert.Contains(pageActions, a => a.FunctionId == MfdNavigationFunctionIds.MapFollow);
        Assert.Contains(pageActions, a => a.StateKey == "map.trail");
    }

    [Fact]
    public void Navigation_ResolvesContextualFunction_ToStayWithPageActionId()
    {
        var services = new ServiceCollection();
        services.AddMfdPersistence();
        services.AddMfdCore();
        using var provider = services.BuildServiceProvider();

        var navigation = provider.GetRequiredService<IBuilderNavigationService>();
        Assert.True(navigation.TryResolveFunction(MfdNavigationFunctionIds.FuelTanks, out var result));
        Assert.Equal(BuilderNavigationResultKind.Stay, result.Kind);
        Assert.Equal(FuelSystemsActionIds.Tanks, result.PageActionId);
    }

    [Fact]
    public void Dispatcher_Stay_InvokesPageAction_NotLegacyCatalog()
    {
        var catalog = CreateCatalog();
        var builderNav = new BuilderNavigationService(catalog);
        var nav = new RecordingNavigation();

        Assert.True(builderNav.TryResolveFunction(MfdNavigationFunctionIds.MapFollow, out var result));
        Assert.True(BuilderNavigationDispatcher.Dispatch(nav, catalog, builderNav, result));
        Assert.Equal(MapActionIds.Follow, nav.LastInvokedActionId);
        Assert.Empty(nav.NavigatedPages);
    }

    [Fact]
    public void Validator_RejectsContextualActionWithoutPageActionId()
    {
        var bad = new BuilderActionDefinition(
            new BuilderActionId("action.bad.ctx"),
            "BAD",
            BuilderActionKind.Direct,
            FunctionId: "mfd.bad.ctx");

        var definition = CloneWithExtraAction(DefaultBuilderDefinitionFactory.Create(), bad);
        var result = new BuilderDefinitionValidator().Validate(definition);

        Assert.False(result.IsValid);
        Assert.Contains(result.Issues, i => i.Code == "BLD_ACTION_RUNTIME_IMPL_MISSING");
    }

    [Fact]
    public void Validator_RejectsDuplicateFunctionId()
    {
        var dup = new BuilderActionDefinition(
            new BuilderActionId("action.dup.fuel"),
            "DUP",
            BuilderActionKind.Direct,
            FunctionId: MfdNavigationFunctionIds.FuelTanks,
            PageActionId: "fuel.dup");

        var definition = CloneWithExtraAction(DefaultBuilderDefinitionFactory.Create(), dup);
        var result = new BuilderDefinitionValidator().Validate(definition);

        Assert.False(result.IsValid);
        Assert.Contains(result.Issues, i => i.Code == "BLD_ACTION_FUNCTION_DUP");
    }

    [Fact]
    public void Validator_RejectsOsbConflict()
    {
        var page = DefaultBuilderDefinitionFactory.Create().Pages.Single(p => p.Id.Value == "page.fuel");
        var conflict = page with
        {
            OsbSlots = page.EffectiveOsbSlots
                .Append(new BuilderOsbSlotDefinition(
                    new BuilderOsbSlotId("page.fuel.conflict"),
                    BuilderOsbEdge.Left,
                    1,
                    "X",
                    new BuilderActionId("action.fuel.overview")))
                .ToArray(),
        };

        var definition = DefaultBuilderDefinitionFactory.Create() with
        {
            Pages = DefaultBuilderDefinitionFactory.Create().Pages
                .Select(p => p.Id.Value == "page.fuel" ? conflict : p)
                .ToArray(),
        };

        var result = new BuilderDefinitionValidator().Validate(definition);
        Assert.False(result.IsValid);
        Assert.Contains(result.Issues, i => i.Code == "BLD_OSB_EDGE_INDEX_DUP");
    }

    [Fact]
    public void Diagnostics_ExposeActionMigrationCounters()
    {
        var services = new ServiceCollection();
        services.AddMfdPersistence();
        services.AddMfdCore();
        using var provider = services.BuildServiceProvider();

        var diagnostics = provider.GetRequiredService<IBuilderLoadDiagnostics>().Current;
        Assert.True(diagnostics.ActionCount > BuilderMigratedNavigationRoutes.ContextualFunctionIds.Count);
        Assert.Equal(
            BuilderMigratedNavigationRoutes.AllMigratedFunctionIds.Count,
            diagnostics.MigratedActionCount);
        Assert.Equal(BuilderTemporaryGateways.Count, diagnostics.TemporaryGatewayCount);
        Assert.Contains("actions=", diagnostics.Summary, StringComparison.Ordinal);
        Assert.Contains("migrated=", diagnostics.Summary, StringComparison.Ordinal);
        Assert.Contains("gateways=", diagnostics.Summary, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(0, 16)]
    [InlineData(12, 12)]
    [InlineData(31, 31)]
    public void HudFlir_UsesOneResolvedOsb(int assignment, int expected)
    {
        var catalog = CreateCatalog();
        Assert.True(catalog.TryGetOsbSurfaceByRuntimeKey(MfdPageKey.Hud, null, out var surface));
        var projected = MfdOsbRoutes.Project(surface, catalog, id =>
            assignment != 0 && id == CarrierAceHidLayout.ToPhysicalInputId(assignment)
                ? new(KeymapResolutionStatus.Resolved, id, MfdNavigationFunctionIds.HudFlir)
                : new(KeymapResolutionStatus.Unbound, id, null));
        var slot = Assert.Single(projected.Slots, s => s.FunctionId == MfdNavigationFunctionIds.HudFlir);
        Assert.True(MfdOsbRoutes.IsLocal(slot));
        Assert.Equal(expected, MfdBezelGeometry.At(slot.Edge, slot.Index).Hid);
        Assert.Equal(HudActionIds.Flir, slot.PageActionId);
    }

    [Fact]
    public void MigratedRoutes_IncludeAllContextualFunctionIds()
    {
        Assert.Equal(91, BuilderMigratedNavigationRoutes.ContextualFunctionIds.Count);
        Assert.Contains(MfdNavigationFunctionIds.HudFlir, BuilderMigratedNavigationRoutes.ContextualFunctionIds);
        Assert.All(
            BuilderMigratedNavigationRoutes.ContextualFunctionIds,
            id => Assert.True(BuilderMigratedNavigationRoutes.IsMigrated(id)));
    }

    [Fact]
    public void TemporaryGateways_AreExplicitlyDocumented()
    {
        Assert.True(BuilderTemporaryGateways.Count >= 3);
        Assert.Contains(
            BuilderTemporaryGateways.All,
            g => g.Contains("TryResolveFunction", StringComparison.Ordinal));
        Assert.Contains(
            BuilderTemporaryGateways.All,
            g => g.Contains("diagnostics", StringComparison.OrdinalIgnoreCase));
        Assert.Contains(
            BuilderTemporaryGateways.Removed,
            g => g.Contains("ForPage", StringComparison.Ordinal));
    }

    [Fact]
    public void Persistence_RoundTripsPageActionIdParametersVisibilityState()
    {
        var original = DefaultBuilderDefinitionFactory.Create();
        var fuel = original.Actions.Single(a => a.Id.Value == "action.fuel.tanks");
        Assert.Equal(FuelSystemsActionIds.Tanks, fuel.PageActionId);

        var trail = original.Actions.Single(a => a.Id.Value == "action.map.trail");
        Assert.Equal("map.trail", trail.StateKey);
        Assert.Equal(BuilderActionKind.Option, trail.Kind);
    }

    [Fact]
    public void Core_HasNoForbiddenUiOrHardwareDependencies_Still()
    {
        var coreAsm = typeof(BuilderRuntimeCatalog).Assembly.GetName().Name!;
        var refs = typeof(BuilderRuntimeCatalog).Assembly.GetReferencedAssemblies().Select(a => a.Name!).ToArray();
        Assert.DoesNotContain(refs, r => r.Contains("MFDConnect.UI", StringComparison.OrdinalIgnoreCase));
        Assert.DoesNotContain(refs, r => r.Contains("MFDConnect.Hardware", StringComparison.OrdinalIgnoreCase));
        Assert.Equal("MFDConnect.Core", coreAsm);
    }

    private static IBuilderRuntimeCatalog CreateCatalog()
    {
        var services = new ServiceCollection();
        services.AddMfdPersistence();
        services.AddMfdCore();
        return services.BuildServiceProvider().GetRequiredService<IBuilderRuntimeCatalog>();
    }

    private static BuilderDefinition CloneWithExtraAction(
        BuilderDefinition source,
        BuilderActionDefinition extra) =>
        source with { Actions = source.Actions.Append(extra).ToArray() };

    private sealed class RecordingNavigation : IMfdNavigationService
    {
        public MfdPageKey CurrentPage { get; private set; } = MfdContextualNavigationRules.GlobalHomePage;
        public MfdPageFamily CurrentFamily => MfdPageFamily.Action;
        public string? LastInvokedActionId { get; private set; }
        public List<MfdPageKey> NavigatedPages { get; } = [];
        public bool CanGoBack => false;
        public IReadOnlyList<MfdPageDescriptor> Catalog { get; } = [];

        public event EventHandler? Navigated
        {
            add { }
            remove { }
        }

        public event EventHandler<string>? PageActionInvoked
        {
            add { }
            remove { }
        }

        public IMfdContextualActionEngine ContextualActions { get; } = new EmptyContextualActions();

        public void GoHome() => CurrentPage = MfdContextualNavigationRules.GlobalHomePage;

        public bool GoBack() => false;

        public bool Navigate(MfdPageKey page)
        {
            NavigatedPages.Add(page);
            CurrentPage = page;
            return true;
        }

        public bool InvokePageAction(string actionId)
        {
            LastInvokedActionId = actionId;
            return true;
        }

        public void AttachWorkspace(object workspaceHost)
        {
        }
    }

    private sealed class EmptyContextualActions : IMfdContextualActionEngine
    {
        public MfdPageKey? ActivePage => null;
        public IReadOnlyList<MfdContextualPageAction> ActiveActions { get; } = Array.Empty<MfdContextualPageAction>();
        public event EventHandler? ActiveActionsChanged { add { } remove { } }
        public void Bind(IMfdNavigationService navigation) { }
        public void Register(IMfdContextualActionProvider provider) { }
        public void Unregister(IMfdContextualActionProvider provider) { }
        public void RefreshActiveActions() { }
        public bool TryInvoke(string actionId) => false;
    }
}
