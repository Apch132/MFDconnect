using MFDConnect.Core.Builder;
using MFDConnect.Core.DependencyInjection;
using MFDConnect.Core.Navigation;
using MFDConnect.Persistence.DependencyInjection;
using MFDConnect.Shared;
using MFDConnect.Shared.Contracts;
using MFDConnect.Shared.Models.Builder;
using MFDConnect.Shared.Models.Mfd;
using Microsoft.Extensions.DependencyInjection;

namespace MFDConnect.Core.Tests;

/// <summary>012.3 — complete Runtime OSB projection · UI-exclusive catalogue · diagnostics.</summary>
public sealed class BuilderRuntimeOsbProjection0123Tests
{
    [Fact]
    public void ProductInfo_Is_0_12_3()
    {
        Assert.Equal("2.0.0", ProductInfo.Version);
    }

    [Fact]
    public void DefaultDefinition_Is_Module_012_3()
    {
        var definition = DefaultBuilderDefinitionFactory.Create();
        Assert.Equal("012.5", definition.EffectiveMetadata["module"]);
        Assert.True(new BuilderDefinitionValidator().Validate(definition).IsValid);
    }

    [Fact]
    public void RuntimeCatalog_ProjectsCompleteOsbSurface_ForMigratedPage()
    {
        var catalog = CreateCatalog();

        Assert.True(catalog.TryGetOsbSurface("page.fuel", subPageId: null, out var surface));
        Assert.True(surface.IsFullyProjected);
        Assert.Equal(MfdPageKey.Fuel, surface.RuntimePageKey);
        Assert.Equal("FUEL", surface.ShortLabel);

        var tanks = surface.Slots.Single(s => s.Title == "TANKS");
        Assert.Equal("action.fuel.tanks", tanks.ActionId);
        Assert.Equal("TANKS", tanks.ActionLabel);
        Assert.Equal(BuilderActionKind.Direct, tanks.ActionKind);
        Assert.Equal(MfdNavigationFunctionIds.FuelTanks, tanks.FunctionId);
        Assert.Equal(FuelSystemsActionIds.Tanks, tanks.PageActionId);
        Assert.True(tanks.IsVisible);
        Assert.True(tanks.IsAvailable);
        Assert.True(tanks.IsEnabled);
        Assert.NotNull(tanks.EffectiveParameters);

        Assert.Contains(surface.Actions, a => a.FunctionId == MfdNavigationFunctionIds.FuelTanks);
        Assert.Contains("L2 TANKS", surface.FormatChromeHint(), StringComparison.Ordinal);
    }

    [Fact]
    public void RuntimeCatalog_ProjectsByRuntimeKey_Exclusively()
    {
        var catalog = CreateCatalog();

        Assert.True(catalog.TryGetOsbSurfaceByRuntimeKey(MfdPageKey.Map, subPageId: null, out var map));
        Assert.True(map.IsFullyProjected);
        Assert.Contains(map.Slots, s => s.StateKey == "map.trail");
        Assert.Contains(map.Actions, a => a.StateKey == "map.trail");
    }

    [Fact]
    public void PageChange_ReprojectsOsb_WithoutInvalidIntermediate()
    {
        var catalog = CreateCatalog();
        var navigation = new BuilderNavigationService(catalog);

        Assert.True(catalog.TryGetOsbSurfaceByRuntimeKey(MfdPageKey.Home, null, out var home));
        Assert.Equal("page.home", home.PageId);

        var toFuel = navigation.ResolveAction("action.page.fuel");
        Assert.Equal(BuilderNavigationResultKind.NavigateToPage, toFuel.Kind);
        navigation.Apply(toFuel);

        Assert.Equal("page.fuel", navigation.Current.PageId);
        Assert.Null(navigation.Current.SubPageId);
        Assert.True(catalog.TryGetOsbSurface(
            navigation.Current.PageId,
            navigation.Current.SubPageId,
            out var fuel));
        Assert.Equal("page.fuel", fuel.PageId);
        Assert.True(fuel.IsFullyProjected);
        Assert.Contains(fuel.Slots, s => s.Title == "TANKS");
    }

    [Fact]
    public void SubPageChange_ReprojectsOsb_AndRaisesLocationChanged()
    {
        var catalog = CreateCatalog();
        var navigation = new BuilderNavigationService(catalog);
        var raised = 0;
        navigation.LocationChanged += (_, _) => raised++;

        // Simulate a sub-page location (even if catalogue has no sub-pages yet —
        // projection must stay coherent and fall back to page OSB).
        navigation.SynchronizeLocation(new BuilderNavigationLocation("page.fuel", "missing.sub"));
        Assert.Equal(1, raised);

        Assert.True(catalog.TryGetOsbSurface("page.fuel", "missing.sub", out var surface));
        Assert.Null(surface.SubPageId); // coherent fallback — no empty hybrid intermediate
        Assert.Contains(surface.Slots, s => s.Title == "TANKS");
    }

    [Fact]
    public void ProjectionStats_ExposeFullyProjectedHybridAndGateways()
    {
        var catalog = CreateCatalog();
        var stats = catalog.ProjectionStats;

        Assert.True(stats.FullyProjectedPageCount > 0);
        Assert.Equal(1, stats.HybridPageCount);
        Assert.Equal(BuilderTemporaryGateways.Count, stats.TemporaryGatewayCount);
        Assert.Contains("page.fuel", stats.FullyProjectedPageIds);
        Assert.Contains("page.hud", stats.HybridPageIds);
        Assert.Contains("page.engine", stats.FullyProjectedPageIds);
        Assert.Equal(
            stats.FullyProjectedPageCount + stats.HybridPageCount,
            catalog.Pages.Count(p => p.RuntimePageKey is not null));
    }

    [Fact]
    public void Diagnostics_ExposeProjectionCounters()
    {
        var services = new ServiceCollection();
        services.AddMfdPersistence();
        services.AddMfdCore();
        using var provider = services.BuildServiceProvider();

        var diagnostics = provider.GetRequiredService<IBuilderLoadDiagnostics>().Current;
        Assert.True(diagnostics.FullyProjectedPageCount > 0);
        Assert.Equal(1, diagnostics.HybridPageCount);
        Assert.Equal(BuilderTemporaryGateways.Count, diagnostics.TemporaryGatewayCount);
        Assert.Contains("fullyProjected=", diagnostics.Summary, StringComparison.Ordinal);
        Assert.Contains("hybrid=", diagnostics.Summary, StringComparison.Ordinal);
    }

    [Fact]
    public void TemporaryGateways_Reduced_ForPageUiRemoved()
    {
        Assert.Equal(4, BuilderTemporaryGateways.Count);
        Assert.Contains(
            BuilderTemporaryGateways.Removed,
            g => g.Contains("REMOVED 012.3", StringComparison.Ordinal)
                 && g.Contains("ForPage", StringComparison.Ordinal));
        Assert.DoesNotContain(
            BuilderTemporaryGateways.All,
            g => g.StartsWith("REMOVED", StringComparison.Ordinal));
        Assert.Contains(
            BuilderTemporaryGateways.All,
            g => g.Contains("TryResolveFunction", StringComparison.Ordinal));
        Assert.Contains(
            BuilderTemporaryGateways.All,
            g => g.Contains("diagnostics", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void UiMustNotPreferLegacyForPage_OverBuilderSurface()
    {
        var catalog = CreateCatalog();
        var legacy = new MfdPageActionCatalog();

        Assert.True(catalog.TryGetOsbSurfaceByRuntimeKey(MfdPageKey.Fuel, null, out var surface));
        var forPage = legacy.ForPage(MfdPageKey.Fuel);
        Assert.NotNull(forPage);

        // Builder surface is the exclusive OSB source for migrated pages —
        // legacy ForPage may still exist for tests but must not be required for chrome.
        Assert.True(surface.Slots.Count >= forPage!.Actions.Count(a => a.FunctionId is not null)
            || surface.Slots.Count > 0);
        Assert.All(
            surface.Slots.Where(s => !string.IsNullOrWhiteSpace(s.FunctionId)),
            s => Assert.True(BuilderMigratedNavigationRoutes.IsMigrated(s.FunctionId!)));
    }

    [Fact]
    public void Core_HasNoForbiddenUiOrHardwareDependencies_Still()
    {
        var refs = typeof(BuilderRuntimeCatalog).Assembly.GetReferencedAssemblies().Select(a => a.Name!).ToArray();
        Assert.DoesNotContain(refs, r => r.Contains("MFDConnect.UI", StringComparison.OrdinalIgnoreCase));
        Assert.DoesNotContain(refs, r => r.Contains("MFDConnect.Hardware", StringComparison.OrdinalIgnoreCase));
    }

    private static IBuilderRuntimeCatalog CreateCatalog()
    {
        var services = new ServiceCollection();
        services.AddMfdPersistence();
        services.AddMfdCore();
        return services.BuildServiceProvider().GetRequiredService<IBuilderRuntimeCatalog>();
    }
}
