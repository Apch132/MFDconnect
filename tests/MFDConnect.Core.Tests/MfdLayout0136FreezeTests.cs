using MFDConnect.Core.DependencyInjection;
using MFDConnect.Core.Keymap;
using MFDConnect.Core.Layout;
using MFDConnect.Persistence;
using MFDConnect.Persistence.DependencyInjection;
using MFDConnect.Persistence.Stores;
using MFDConnect.Shared;
using MFDConnect.Shared.Contracts;
using MFDConnect.Shared.Models.Hardware;
using MFDConnect.Shared.Models.Keymap;
using MFDConnect.Shared.Models.Layout;
using MFDConnect.Shared.Models.Mfd;
using Microsoft.Extensions.DependencyInjection;

namespace MFDConnect.Core.Tests;

/// <summary>013.6 — Structural freeze guards for module 013 Keymap / MFD Layout backend.</summary>
public sealed class MfdLayout0136FreezeTests
{
    [Fact]
    public void ProductInfo_Is_0_14_0()
    {
        Assert.Equal("1.0.0", ProductInfo.Version);
    }

    [Fact]
    public void DefaultLayout_Is_Module_013_6()
    {
        var layout = DefaultMfdLayoutDefinitionFactory.Create();
        Assert.Equal("013.6", layout.EffectiveMetadata["module"]);
        Assert.True(new MfdLayoutDefinitionValidator().Validate(layout).IsValid);
    }

    [Fact]
    public void Projector_TagsProjectedKeymap_As_013_6()
    {
        var projected = new MfdLayoutProjector().Project(DefaultMfdLayoutDefinitionFactory.Create());
        Assert.Equal("013.6", projected.EffectiveMetadata["module"]);
        Assert.Equal("MfdLayoutDefinition", projected.EffectiveMetadata["projectedFrom"]);
        Assert.Equal(MfdLayoutProjector.ProjectedProfileStableId, projected.ActiveProfileId.Value);
    }

    [Fact]
    public void Di_Registers_LayoutPipeline_And_RuntimeKeymap()
    {
        var services = new ServiceCollection();
        services.AddMfdPersistence();
        services.AddMfdCore();
        using var provider = services.BuildServiceProvider();

        Assert.NotNull(provider.GetRequiredService<IMfdLayoutService>());
        Assert.NotNull(provider.GetRequiredService<IMfdLayoutProjector>());
        Assert.NotNull(provider.GetRequiredService<IMfdLayoutPageCatalog>());
        Assert.NotNull(provider.GetRequiredService<IMfdLayoutKeymapMigrator>());
        Assert.NotNull(provider.GetRequiredService<IMfdLayoutDefinitionSource>());
        Assert.NotNull(provider.GetRequiredService<IMfdLayoutDefinitionPersistence>());
        Assert.NotNull(provider.GetRequiredService<IMfdLayoutLoadDiagnostics>());
        Assert.NotNull(provider.GetRequiredService<IMfdLayoutDefinitionStore>());
        Assert.NotNull(provider.GetRequiredService<IKeymapRuntimeService>());
        Assert.NotNull(provider.GetRequiredService<IKeymapRuntimeProfileManager>());
        Assert.NotNull(provider.GetRequiredService<IKeymapRuntimeCatalog>());
        Assert.NotNull(provider.GetRequiredService<IKeymapRuntimeInputBridge>());
        // Residual gateway — still registered, not product SoT.
        Assert.NotNull(provider.GetRequiredService<IKeymapAssignmentService>());
    }

    [Fact]
    public void TemporaryGateways_Frozen_At_Three_Active()
    {
        Assert.Equal(3, LayoutTemporaryGateways.Count);
        Assert.Equal(3, LayoutTemporaryGateways.All.Count);
        Assert.Empty(LayoutTemporaryGateways.Removed);
        Assert.Contains(
            LayoutTemporaryGateways.All,
            g => g.Contains("IKeymapAssignmentService", StringComparison.Ordinal));
        Assert.Contains(
            LayoutTemporaryGateways.All,
            g => g.Contains("MfdDefaultOsbBindings", StringComparison.Ordinal));
        Assert.Contains(
            LayoutTemporaryGateways.All,
            g => g.Contains("FunctionBindings", StringComparison.Ordinal));
    }

    [Fact]
    public void Diagnostics_MfdLayout_IsWired()
    {
        var services = new ServiceCollection();
        services.AddMfdCore();
        using var provider = services.BuildServiceProvider();
        var diagnostics = provider.GetRequiredService<IDiagnosticService>();
        var row = diagnostics.GetServiceStatuses().Single(s => s.Name == "MfdLayout");
        Assert.Contains("MfdLayout", row.Status, StringComparison.Ordinal);
        Assert.DoesNotContain("Not wired", row.Status, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Startup_AlignsRuntime_FromLayout_WhenKeymapStale()
    {
        using var dir = TempDir.Create();
        var layoutPath = Path.Combine(dir.Path, MfdLayoutDefinitionPaths.FileName);
        var keymapPath = Path.Combine(dir.Path, KeymapDefinitionPaths.FileName);

        // Persist a layout with WEATHER on DAY.
        var day = new PhysicalInputId(CarrierAceControlIds.Button(CarrierAceButton.Day));
        var layout = DefaultMfdLayoutDefinitionFactory.Create();
        layout = layout with
        {
            PageAssignments =
            [
                ..layout.PageAssignments.Where(p => !p.PhysicalInputId.Equals(day)),
                new MfdLayoutPageAssignment(
                    new MfdLayoutSlotId("layout-page-weather-day"),
                    day,
                    "page.weather",
                    MfdNavigationFunctionIds.PageWeather),
            ],
        };
        Assert.True(new MfdLayoutDefinitionValidator().Validate(layout).IsValid);
        await new FileMfdLayoutDefinitionStore(layoutPath).SaveAsync(layout);

        // Stale keymap artefact still points at embedded defaults (MAP on Left7, not weather on DAY).
        await new FileKeymapDefinitionStore(keymapPath).SaveAsync(DefaultKeymapDefinitionFactory.Create());

        using var harness = CreateHarness(layoutPath, keymapPath);
        Assert.Equal(MfdLayoutProjectionStatus.Succeeded, harness.Layout.Diagnostics.ProjectionStatus);
        Assert.Equal(
            MfdLayoutProjector.ProjectedProfileStableId,
            harness.Runtime.Definition.ActiveProfileId.Value);

        var resolved = harness.Catalog.Resolve(day, "page.home");
        Assert.True(resolved.IsResolved);
        Assert.Equal(MfdNavigationFunctionIds.PageWeather, resolved.FunctionId);

        // Artefact rewritten from layout projection.
        var reloaded = await new FileKeymapDefinitionStore(keymapPath).LoadAsync();
        Assert.Equal(KeymapDefinitionStoreLoadStatus.Loaded, reloaded.Status);
        Assert.Equal("MfdLayoutDefinition", reloaded.Definition!.EffectiveMetadata["projectedFrom"]);
    }

    [Fact]
    public async Task Startup_ReprojectsNewDedicatedControls_FromAnOldPersistedLayout()
    {
        using var dir = TempDir.Create();
        var layoutPath = Path.Combine(dir.Path, MfdLayoutDefinitionPaths.FileName);
        var keymapPath = Path.Combine(dir.Path, KeymapDefinitionPaths.FileName);
        var layout = DefaultMfdLayoutDefinitionFactory.Create();
        var day = new PhysicalInputId(CarrierAceControlIds.Button(CarrierAceButton.Day));
        layout = layout with { PageAssignments = [..layout.PageAssignments,
            new(new("legacy-day"), day, "page.weather", MfdNavigationFunctionIds.PageWeather)] };
        await new FileMfdLayoutDefinitionStore(layoutPath).SaveAsync(layout);
        var old = DefaultKeymapDefinitionFactory.Create();
        var oldProfile = old.RequireActiveProfile() with { Bindings = old.RequireActiveProfile().Bindings
            .Where(b => !MfdDisplayControlBindings.IsDedicated(b.PhysicalInputId)).ToArray() };
        await new FileKeymapDefinitionStore(keymapPath).SaveAsync(old with { Profiles = [oldProfile] });
        var services = new ServiceCollection();
        services.AddMfdPersistence(configurationFilePath: Path.Combine(dir.Path, "launcher-config.json"),
            builderDefinitionFilePath: Path.Combine(dir.Path, "builder-definition.json"),
            keymapDefinitionFilePath: keymapPath, mfdLayoutDefinitionFilePath: layoutPath);
        services.AddMfdCore();
        using var provider = services.BuildServiceProvider();
        // Match Launcher startup order: bridge resolves the legacy profile first.
        _ = provider.GetRequiredService<IMfdOsbNavigationBridge>();
        var catalog = provider.GetRequiredService<IKeymapRuntimeCatalog>();
        var night = new PhysicalInputId(CarrierAceControlIds.Button(CarrierAceButton.Ngt));
        Assert.False(catalog.Resolve(night, "page.map").IsResolved);
        var service = provider.GetRequiredService<IMfdLayoutService>();
        Assert.Equal(MfdLayoutProjectionStatus.Succeeded, service.Diagnostics.ProjectionStatus);
        Assert.Equal(MfdNavigationFunctionIds.NightMode, catalog.Resolve(night, "page.map").FunctionId);
        Assert.Equal(MfdNavigationFunctionIds.PageWeather, catalog.Resolve(day, "page.home").FunctionId);
        Assert.False(catalog.Resolve(day, "page.map").IsResolved);
    }

    [Fact]
    public async Task LayoutWins_OverDivergentKeymapArtefact()
    {
        using var dir = TempDir.Create();
        var layoutPath = Path.Combine(dir.Path, MfdLayoutDefinitionPaths.FileName);
        var keymapPath = Path.Combine(dir.Path, KeymapDefinitionPaths.FileName);

        var layout = DefaultMfdLayoutDefinitionFactory.Create();
        await new FileMfdLayoutDefinitionStore(layoutPath).SaveAsync(layout);

        // Divergent: empty-ish user keymap without MAP page binding.
        var divergent = DefaultKeymapDefinitionFactory.Create();
        var profile = divergent.RequireActiveProfile() with
        {
            Id = new KeymapProfileId(KeymapAssignmentService.UserProfileStableId),
            Name = "User",
            Bindings = divergent.RequireActiveProfile().Bindings
                .Where(b => b.FunctionId != MfdNavigationFunctionIds.PageMap)
                .Select(b => b with { Origin = KeymapBindingOrigin.UserProfile })
                .ToArray(),
        };
        divergent = divergent with
        {
            ActiveProfileId = profile.Id,
            Profiles = [divergent.Profiles[0], profile],
        };
        await new FileKeymapDefinitionStore(keymapPath).SaveAsync(divergent);

        using var harness = CreateHarness(layoutPath, keymapPath);
        var left7 = new PhysicalInputId(CarrierAceControlIds.Button(CarrierAceButton.Left7));
        var resolved = harness.Catalog.Resolve(left7, "page.home");
        Assert.True(resolved.IsResolved);
        Assert.Equal(MfdNavigationFunctionIds.PageMap, resolved.FunctionId);
    }

    [Fact]
    public void CoreLayout_HasNoUiOrHardwareSdkDependencies()
    {
        var refs = typeof(MfdLayoutService).Assembly
            .GetReferencedAssemblies()
            .Select(a => a.Name ?? string.Empty)
            .ToArray();

        Assert.DoesNotContain(refs, r => r.Equals("MFDConnect.UI", StringComparison.OrdinalIgnoreCase));
        Assert.DoesNotContain(refs, r => r.Equals("MFDConnect.SimConnect", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void UiAssembly_MayReferenceLayoutService_ButNotAssignmentService()
    {
        var uiRoot = Path.Combine(FindRepoRoot(), "src", "MFDConnect.UI");
        Assert.True(Directory.Exists(uiRoot));

        var layoutServiceFiles = new List<string>();
        foreach (var file in Directory.EnumerateFiles(uiRoot, "*.cs", SearchOption.AllDirectories))
        {
            var text = File.ReadAllText(file);
            Assert.DoesNotContain("IKeymapAssignmentService", text, StringComparison.Ordinal);

            if (text.Contains("IMfdLayoutService", StringComparison.Ordinal))
            {
                layoutServiceFiles.Add(file);
            }
        }

        // 014.0+ Layout Builder UI is allowed to consume IMfdLayoutService exclusively.
        Assert.Contains(
            layoutServiceFiles,
            f => f.Contains("MfdLayoutViewModel.cs", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void PersistencePaths_LayoutIsSource_KeymapIsArtefact()
    {
        Assert.Equal("mfd-layout-definition.json", MfdLayoutDefinitionPaths.FileName);
        Assert.Equal("keymap-definition.json", KeymapDefinitionPaths.FileName);
        Assert.EndsWith(
            Path.Combine("MFDConnect", MfdLayoutDefinitionPaths.FileName),
            MfdLayoutDefinitionPaths.DefaultFilePath,
            StringComparison.OrdinalIgnoreCase);
        Assert.EndsWith(
            Path.Combine("MFDConnect", KeymapDefinitionPaths.FileName),
            KeymapDefinitionPaths.DefaultFilePath,
            StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task ResetLayout_ReprojectsRuntimeKeymap()
    {
        using var harness = CreateHarness();
        var day = new PhysicalInputId(CarrierAceControlIds.Button(CarrierAceButton.Day));
        var assign = await harness.Layout.AssignPageToPhysicalInputAsync("page.weather", day);
        Assert.True(assign.Succeeded);

        var reset = await harness.Layout.ResetToDefaultAsync();
        Assert.True(reset.Succeeded);
        Assert.Equal(MfdLayoutProjectionStatus.Succeeded, reset.ProjectionStatus);
        Assert.Equal(
            DefaultMfdLayoutDefinitionFactory.DefinitionStableId,
            harness.Layout.Current.Id.Value);

        var left7 = new PhysicalInputId(CarrierAceControlIds.Button(CarrierAceButton.Left7));
        var resolved = harness.Catalog.Resolve(left7, "page.home");
        Assert.True(resolved.IsResolved);
        Assert.Equal(MfdNavigationFunctionIds.PageMap, resolved.FunctionId);
    }

    private static Harness CreateHarness(string? layoutPath = null, string? keymapPath = null)
    {
        var dir = TempDir.Create();
        layoutPath ??= Path.Combine(dir.Path, MfdLayoutDefinitionPaths.FileName);
        keymapPath ??= Path.Combine(dir.Path, KeymapDefinitionPaths.FileName);

        var services = new ServiceCollection();
        services.AddMfdPersistence(
            configurationFilePath: Path.Combine(dir.Path, "launcher-config.json"),
            builderDefinitionFilePath: Path.Combine(dir.Path, "builder-definition.json"),
            keymapDefinitionFilePath: keymapPath,
            mfdLayoutDefinitionFilePath: layoutPath);
        services.AddMfdCore();
        var provider = services.BuildServiceProvider();
        return new Harness(provider, dir);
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

    private sealed class Harness : IDisposable
    {
        private readonly ServiceProvider _provider;
        private readonly TempDir _dir;

        public Harness(ServiceProvider provider, TempDir dir)
        {
            _provider = provider;
            _dir = dir;
            Layout = provider.GetRequiredService<IMfdLayoutService>();
            Catalog = provider.GetRequiredService<IKeymapRuntimeCatalog>();
            Runtime = provider.GetRequiredService<IKeymapRuntimeService>();
        }

        public IMfdLayoutService Layout { get; }
        public IKeymapRuntimeCatalog Catalog { get; }
        public IKeymapRuntimeService Runtime { get; }

        public void Dispose()
        {
            _provider.Dispose();
            _dir.Dispose();
        }
    }

    private sealed class TempDir : IDisposable
    {
        private TempDir(string path) => Path = path;

        public string Path { get; }

        public static TempDir Create()
        {
            var path = System.IO.Path.Combine(
                System.IO.Path.GetTempPath(),
                "mfdconnect-layout-0136-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(path);
            return new TempDir(path);
        }

        public void Dispose()
        {
            try
            {
                if (Directory.Exists(Path))
                {
                    Directory.Delete(Path, recursive: true);
                }
            }
            catch
            {
                // best-effort cleanup
            }
        }
    }
}
