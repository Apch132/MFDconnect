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

/// <summary>013.5 — MFD layout model as configuration source + Keymap Runtime projection.</summary>
public sealed class MfdLayout0135Tests
{
    [Fact]
    public void ProductInfo_Is_0_13_5()
    {
        Assert.Equal("1.0.0", ProductInfo.Version);
    }

    [Fact]
    public void AddMfdCore_RegistersLayoutServices()
    {
        var services = new ServiceCollection();
        services.AddMfdCore();
        Assert.Contains(services, d => d.ServiceType == typeof(IMfdLayoutService));
        Assert.Contains(services, d => d.ServiceType == typeof(IMfdLayoutProjector));
        Assert.Contains(services, d => d.ServiceType == typeof(IMfdLayoutPageCatalog));
        Assert.Contains(services, d => d.ServiceType == typeof(IMfdLayoutKeymapMigrator));
        using var provider = services.BuildServiceProvider();
        var layout = provider.GetRequiredService<IMfdLayoutService>();
        Assert.Equal(49, layout.Current.PhysicalInputs.Count);
        Assert.False(layout.IsSessionActive);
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
    public void DefaultLayout_HasFrozenPhysicalCatalogue_AndZones()
    {
        var layout = DefaultMfdLayoutDefinitionFactory.Create();
        Assert.Equal(49, layout.PhysicalInputs.Count);
        Assert.Equal(2, layout.NavigationSlots.Count);
        Assert.Equal(16, layout.PageAssignments.Count);
        Assert.Empty(layout.FunctionAssignments);
        Assert.True(layout.EffectiveZones.Count >= 5);
        Assert.Contains(layout.EffectiveZones, z => z.Kind == MfdLayoutZoneKind.Primary);
        Assert.Contains(layout.EffectiveZones, z => z.Kind == MfdLayoutZoneKind.Secondary);
        Assert.Contains(layout.EffectiveZones, z => z.Kind == MfdLayoutZoneKind.Navigation);
    }

    [Fact]
    public void Catalog_FiltersFunctionsByPage_NeverGlobalDump()
    {
        var catalog = new DefaultMfdLayoutPageCatalog();
        var map = catalog.GetFunctionsForPage("page.map");
        Assert.NotEmpty(map);
        Assert.All(map, f => Assert.StartsWith("mfd.map.", f.FunctionId, StringComparison.OrdinalIgnoreCase));
        Assert.DoesNotContain(map, f => f.FunctionId == MfdNavigationFunctionIds.FuelOverview);

        var engine = catalog.GetFunctionsForPage("page.engine");
        Assert.Equal(new[] { "ENG1", "ENG2", "ENG3", "ENG4", "SYS" }, engine.Select(e => e.DisplayName));

        Assert.False(catalog.IsFunctionAllowed("page.map", MfdNavigationFunctionIds.FuelOverview));
        Assert.True(catalog.IsFunctionAllowed("page.map", MfdNavigationFunctionIds.MapFollow));
    }

    [Fact]
    public void Validator_DetectsDuplicatePages_ForbiddenFunction_InvalidLocation()
    {
        var baseline = DefaultMfdLayoutDefinitionFactory.Create();
        var validator = new MfdLayoutDefinitionValidator();

        var duplicate = baseline with
        {
            PageAssignments =
            [
                ..baseline.PageAssignments,
                new MfdLayoutPageAssignment(
                    new MfdLayoutSlotId("dup"),
                    baseline.PageAssignments[0].PhysicalInputId,
                    "page.weather",
                    MfdNavigationFunctionIds.PageWeather),
            ],
        };
        var dupResult = validator.Validate(duplicate);
        Assert.False(dupResult.IsValid);
        Assert.Contains(dupResult.Issues, i => i.Code == "MFD_LAYOUT_PAGE_DUPLICATE_PHYSICAL");

        var forbidden = baseline with
        {
            FunctionAssignments =
            [
                new MfdLayoutFunctionAssignment(
                    new MfdLayoutSlotId("bad-fn"),
                    new PhysicalInputId(CarrierAceControlIds.Button(CarrierAceButton.Bottom1)),
                    "page.map",
                    MfdNavigationFunctionIds.FuelOverview),
            ],
        };
        var forbiddenResult = validator.Validate(forbidden);
        Assert.False(forbiddenResult.IsValid);
        Assert.Contains(forbiddenResult.Issues, i => i.Code == "MFD_LAYOUT_FUNCTION_FORBIDDEN");

        var invalid = baseline with
        {
            PageAssignments =
            [
                ..baseline.PageAssignments,
                new MfdLayoutPageAssignment(
                    new MfdLayoutSlotId("ghost"),
                    new PhysicalInputId("carrierace.button.does-not-exist"),
                    "page.map",
                    MfdNavigationFunctionIds.PageMap),
            ],
        };
        var invalidResult = validator.Validate(invalid);
        Assert.False(invalidResult.IsValid);
        Assert.Contains(invalidResult.Issues, i => i.Code == "MFD_LAYOUT_LOCATION_INVALID");
    }

    [Fact]
    public void Projector_LayoutToKeymap_PreservesDefaultBindings()
    {
        var layout = DefaultMfdLayoutDefinitionFactory.Create();
        var projected = new MfdLayoutProjector().Project(layout);

        Assert.Equal(MfdLayoutProjector.ProjectedProfileStableId, projected.ActiveProfileId.Value);
        Assert.Equal(layout.AssignmentCount + 11, projected.RequireActiveProfile().Bindings.Count);

        var left7 = new PhysicalInputId(CarrierAceControlIds.Button(CarrierAceButton.Left7));
        var mapBinding = projected.RequireActiveProfile().Bindings
            .Single(b => b.PhysicalInputId.Equals(left7));
        Assert.Equal(MfdNavigationFunctionIds.PageMap, mapBinding.FunctionId);
        Assert.Equal(MfdLayoutProjector.HomeOnlyPageContextId, mapBinding.Context.PageId);
        Assert.False(mapBinding.Context.IsGlobal);
        Assert.Equal(KeymapBindingOrigin.UserProfile, mapBinding.Origin);
    }

    [Fact]
    public void Projector_FunctionAssignment_UsesPageContext()
    {
        var layout = DefaultMfdLayoutDefinitionFactory.Create();
        var bottom1 = new PhysicalInputId(CarrierAceControlIds.Button(CarrierAceButton.Bottom1));
        layout = layout with
        {
            FunctionAssignments =
            [
                new MfdLayoutFunctionAssignment(
                    new MfdLayoutSlotId("fn-map-follow"),
                    bottom1,
                    "page.map",
                    MfdNavigationFunctionIds.MapFollow),
            ],
        };

        var projected = new MfdLayoutProjector().Project(layout);
        var binding = projected.RequireActiveProfile().Bindings
            .Single(b => b.FunctionId == MfdNavigationFunctionIds.MapFollow);
        Assert.Equal("page.map", binding.Context.PageId);
        Assert.False(binding.Context.IsGlobal);
    }

    [Fact]
    public void Migrator_Converts0134KeymapWithoutLosingAssignments()
    {
        var keymap = DefaultKeymapDefinitionFactory.Create();
        // Materialize a user-like profile with an extra contextual binding.
        var bottom1 = new PhysicalInputId(CarrierAceControlIds.Button(CarrierAceButton.Bottom1));
        var userBindings = keymap.RequireActiveProfile().Bindings
            .Select(b => b with { Id = KeymapBindingId.CreateNew() })
            .Append(new KeymapBinding(
                new KeymapBindingId("user-map-follow"),
                bottom1,
                PhysicalInputKind.OsbBottom,
                MfdNavigationFunctionIds.MapFollow,
                new KeymapBindingContext("page.map"),
                Origin: KeymapBindingOrigin.UserProfile))
            .ToList();

        var userProfile = keymap.RequireActiveProfile() with
        {
            Id = new KeymapProfileId(KeymapAssignmentService.UserProfileStableId),
            Name = "User",
            Bindings = userBindings,
        };
        var userKeymap = keymap with
        {
            ActiveProfileId = userProfile.Id,
            Profiles = [keymap.Profiles[0], userProfile],
        };

        var migration = new MfdLayoutKeymapMigrator().Migrate(userKeymap);
        Assert.True(migration.Succeeded);
        Assert.NotNull(migration.Layout);
        Assert.True(migration.PagesMigrated >= 13);
        Assert.Equal(2, migration.NavigationMigrated);
        Assert.Contains(
            migration.Layout!.FunctionAssignments,
            f => f.FunctionId == MfdNavigationFunctionIds.MapFollow && f.PageId == "page.map");

        var validation = new MfdLayoutDefinitionValidator().Validate(migration.Layout);
        Assert.True(validation.IsValid);
    }

    [Fact]
    public async Task Layout_Persists_AndReloads_AcrossRestart()
    {
        using var dir = TempDir.Create();
        var layoutPath = Path.Combine(dir.Path, MfdLayoutDefinitionPaths.FileName);
        var keymapPath = Path.Combine(dir.Path, KeymapDefinitionPaths.FileName);
        var target = new PhysicalInputId(CarrierAceControlIds.Button(CarrierAceButton.Top5));

        using (var harness = CreateHarness(layoutPath, keymapPath))
        {
            var result = await harness.Layout.AssignPageToPhysicalInputAsync("page.weather", target);
            Assert.True(result.Succeeded);
            Assert.Equal(MfdLayoutStoreSaveStatus.Succeeded, result.SaveStatus);
            Assert.Equal(MfdLayoutProjectionStatus.Succeeded, result.ProjectionStatus);
            Assert.True(File.Exists(layoutPath));
        }

        using (var harness2 = CreateHarness(layoutPath, keymapPath))
        {
            Assert.Contains(
                harness2.Layout.Current.PageAssignments,
                p => p.PageId == "page.weather" && p.PhysicalInputId.Equals(target));

            var resolved = harness2.Catalog.Resolve(target, activePageId: "page.home");
            Assert.True(resolved.IsResolved);
            Assert.Equal(MfdNavigationFunctionIds.PageWeather, resolved.FunctionId);
        }
    }

    [Fact]
    public async Task LearnByPress_SelectsLocation_FunctionAlreadyKnown()
    {
        using var harness = CreateHarness();
        var begin = harness.Layout.BeginLocationCapture(
            MfdLayoutCaptureTargetKind.Function,
            pageId: "page.map",
            functionId: MfdNavigationFunctionIds.MapFollow);
        Assert.Equal(MfdLayoutOperationStatus.WaitingForInput, begin.Status);
        Assert.True(harness.Layout.IsSessionActive);
        Assert.Equal(MfdNavigationFunctionIds.MapFollow, harness.Layout.Diagnostics.SelectedFunctionId);

        var physical = new PhysicalInputId(CarrierAceControlIds.Button(CarrierAceButton.Bottom2));
        var capture = harness.Layout.CapturePhysicalInput(physical);
        Assert.Equal(MfdLayoutOperationStatus.CandidateReady, capture.Status);

        var confirm = await harness.Layout.ConfirmCaptureAsync();
        Assert.True(confirm.Succeeded);
        Assert.False(harness.Layout.IsSessionActive);
        Assert.Contains(
            harness.Layout.Current.FunctionAssignments,
            f => f.FunctionId == MfdNavigationFunctionIds.MapFollow
                 && f.PhysicalInputId.Equals(physical));
    }

    [Fact]
    public async Task Apply_ProjectsKeymap_AndRuntimeResolves()
    {
        using var harness = CreateHarness();
        var day = new PhysicalInputId(CarrierAceControlIds.Button(CarrierAceButton.Day));
        var assign = await harness.Layout.AssignPageToPhysicalInputAsync("page.map", day);
        Assert.True(assign.Succeeded);

        var resolved = harness.Catalog.Resolve(day, activePageId: "page.home");
        Assert.True(resolved.IsResolved);
        Assert.Equal(MfdNavigationFunctionIds.PageMap, resolved.FunctionId);
        Assert.Equal(
            MfdLayoutProjector.ProjectedProfileStableId,
            harness.Runtime.Definition.ActiveProfileId.Value);
    }

    [Fact]
    public async Task Rejects_FunctionOutsidePage()
    {
        using var harness = CreateHarness();
        var result = await harness.Layout.AssignFunctionToPhysicalInputAsync(
            "page.map",
            MfdNavigationFunctionIds.FuelOverview,
            new PhysicalInputId(CarrierAceControlIds.Button(CarrierAceButton.Bottom3)));
        Assert.Equal(MfdLayoutOperationStatus.Rejected, result.Status);
        Assert.Contains("not allowed", result.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Architecture_LayoutModelsLiveInShared_NotCore()
    {
        var sharedLayout = Path.Combine(
            FindRepoRoot(),
            "src",
            "MFDConnect.Shared",
            "Models",
            "Layout");
        Assert.True(Directory.Exists(sharedLayout));
        Assert.True(File.Exists(Path.Combine(sharedLayout, "MfdLayoutDefinition.cs")));

        var coreLayout = Path.Combine(FindRepoRoot(), "src", "MFDConnect.Core", "Layout");
        foreach (var file in Directory.EnumerateFiles(coreLayout, "*.cs"))
        {
            var text = File.ReadAllText(file);
            Assert.DoesNotContain("Windows.Win32", text, StringComparison.Ordinal);
            Assert.DoesNotContain("WinUI", text, StringComparison.Ordinal);
        }
    }

    [Fact]
    public async Task MigrateFromKeymap_PersistsLayout_AndReloadsRuntime()
    {
        using var harness = CreateHarness();
        var keymap = DefaultKeymapDefinitionFactory.Create();
        var userBindings = keymap.RequireActiveProfile().Bindings
            .Select(b => b with { Id = KeymapBindingId.CreateNew() })
            .ToList();
        var userProfile = keymap.RequireActiveProfile() with
        {
            Id = new KeymapProfileId(KeymapAssignmentService.UserProfileStableId),
            Name = "User",
            Bindings = userBindings,
        };
        var userKeymap = keymap with
        {
            ActiveProfileId = userProfile.Id,
            Profiles = [keymap.Profiles[0], userProfile],
        };

        var result = await harness.Layout.MigrateFromKeymapAsync(userKeymap);
        Assert.True(result.Succeeded);
        Assert.True(result.MigrationApplied);
        Assert.NotNull(result.Layout);
        Assert.True(result.Layout!.PageAssignments.Count >= 13);

        var left7 = new PhysicalInputId(CarrierAceControlIds.Button(CarrierAceButton.Left7));
        var resolved = harness.Catalog.Resolve(left7, activePageId: "page.home");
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
                "mfdconnect-layout-0135-" + Guid.NewGuid().ToString("N"));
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
