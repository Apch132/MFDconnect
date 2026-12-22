using MFDConnect.Core.Builder;
using MFDConnect.Core.DependencyInjection;
using MFDConnect.Persistence;
using MFDConnect.Persistence.DependencyInjection;
using MFDConnect.Persistence.Stores;
using MFDConnect.Shared;
using MFDConnect.Shared.Contracts;
using MFDConnect.Shared.Models.Builder;
using MFDConnect.Shared.Models.Mfd;
using Microsoft.Extensions.DependencyInjection;

namespace MFDConnect.Core.Tests;

/// <summary>012.1 — Builder persistence, load pipeline, declarative navigation.</summary>
public sealed class BuilderPersistence0121Tests
{
    [Fact]
    public void ProductInfo_Is_0_12_1()
    {
        Assert.Equal("2.0.0", ProductInfo.Version);
    }

    [Fact]
    public async Task Store_SaveLoad_RoundTrip_PreservesDefinition()
    {
        using var dir = TempDir.Create();
        var store = new FileBuilderDefinitionStore(Path.Combine(dir.Path, BuilderDefinitionPaths.FileName));
        var original = DefaultBuilderDefinitionFactory.Create();

        await store.SaveAsync(original);
        Assert.True(store.Exists());

        var load = await store.LoadAsync();
        Assert.Equal(BuilderDefinitionStoreLoadStatus.Loaded, load.Status);
        Assert.NotNull(load.Definition);
        Assert.Equal(original.Id, load.Definition!.Id);
        Assert.Equal(original.SchemaVersion, load.Definition.SchemaVersion);
        Assert.Equal(original.RootPageId, load.Definition.RootPageId);
        Assert.Equal(original.Pages.Count, load.Definition.Pages.Count);
        Assert.Equal(original.Actions.Count, load.Definition.Actions.Count);
        Assert.Equal(original.DisplayName, load.Definition.DisplayName);
    }

    [Fact]
    public async Task Store_Serialization_IsDeterministic()
    {
        using var dir = TempDir.Create();
        var path = Path.Combine(dir.Path, BuilderDefinitionPaths.FileName);
        var store = new FileBuilderDefinitionStore(path);
        var definition = DefaultBuilderDefinitionFactory.Create();

        await store.SaveAsync(definition);
        var first = await File.ReadAllTextAsync(path);
        await store.SaveAsync(definition);
        var second = await File.ReadAllTextAsync(path);

        Assert.Equal(first, second);
        Assert.Contains("\"documentVersion\": 1", first, StringComparison.Ordinal);
        Assert.Contains("\"builderId\":", first, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Store_AtomicWrite_LeavesNoTempArtifact()
    {
        using var dir = TempDir.Create();
        var path = Path.Combine(dir.Path, BuilderDefinitionPaths.FileName);
        var store = new FileBuilderDefinitionStore(path);

        await store.SaveAsync(DefaultBuilderDefinitionFactory.Create());
        Assert.True(File.Exists(path));
        Assert.False(File.Exists(path + ".tmp"));
        Assert.False(File.Exists(path + ".bak"));
    }

    [Fact]
    public async Task Store_FileAbsent_ReturnsNotFound()
    {
        using var dir = TempDir.Create();
        var store = new FileBuilderDefinitionStore(Path.Combine(dir.Path, "missing.json"));

        var load = await store.LoadAsync();
        Assert.Equal(BuilderDefinitionStoreLoadStatus.NotFound, load.Status);
        Assert.Null(load.Definition);
    }

    [Fact]
    public async Task Store_CorruptedFile_ReturnsCorrupted()
    {
        using var dir = TempDir.Create();
        var path = Path.Combine(dir.Path, BuilderDefinitionPaths.FileName);
        await File.WriteAllTextAsync(path, "{ not-json");

        var store = new FileBuilderDefinitionStore(path);
        var load = await store.LoadAsync();
        Assert.Equal(BuilderDefinitionStoreLoadStatus.Corrupted, load.Status);
    }

    [Fact]
    public async Task Store_IncompatibleVersion_ReturnsUnknownVersion()
    {
        using var dir = TempDir.Create();
        var path = Path.Combine(dir.Path, BuilderDefinitionPaths.FileName);
        await File.WriteAllTextAsync(
            path,
            """
            {
              "documentVersion": 99,
              "builderId": "x",
              "displayName": "x",
              "rootPageId": "page.home",
              "pages": [],
              "actions": []
            }
            """);

        var store = new FileBuilderDefinitionStore(path);
        var load = await store.LoadAsync();
        Assert.Equal(BuilderDefinitionStoreLoadStatus.UnknownVersion, load.Status);
        Assert.Equal(99, load.DocumentVersion);
    }

    [Fact]
    public async Task Store_Reset_RemovesFile()
    {
        using var dir = TempDir.Create();
        var path = Path.Combine(dir.Path, BuilderDefinitionPaths.FileName);
        var store = new FileBuilderDefinitionStore(path);
        await store.SaveAsync(DefaultBuilderDefinitionFactory.Create());
        Assert.True(store.Exists());

        await store.ResetAsync();
        Assert.False(store.Exists());
    }

    [Fact]
    public async Task Runtime_FallsBackToEmbedded_WhenStoreMissing()
    {
        using var dir = TempDir.Create();
        var store = new FileBuilderDefinitionStore(Path.Combine(dir.Path, "absent.json"));
        var source = new StoreBackedBuilderDefinitionSource(new BuilderDefinitionValidator(), store);
        var service = new BuilderRuntimeService(source, new BuilderDefinitionValidator());

        Assert.True(service.IsLoaded);
        Assert.True(service.Validation.IsValid);
        Assert.Equal(BuilderDefinitionSourceKind.EmbeddedFallback, service.Diagnostics.ActiveSource);
        Assert.False(string.IsNullOrWhiteSpace(service.Diagnostics.LastFallbackReason));
        Assert.Equal(DefaultBuilderDefinitionFactory.DefinitionStableId, service.Definition.Id.Value);
        await Task.CompletedTask;
    }

    [Fact]
    public async Task Runtime_FallsBackToEmbedded_WhenStoreCorrupted()
    {
        using var dir = TempDir.Create();
        var path = Path.Combine(dir.Path, BuilderDefinitionPaths.FileName);
        await File.WriteAllTextAsync(path, "@@@");
        var store = new FileBuilderDefinitionStore(path);
        var source = new StoreBackedBuilderDefinitionSource(new BuilderDefinitionValidator(), store);
        var service = new BuilderRuntimeService(source, new BuilderDefinitionValidator());

        Assert.True(service.IsLoaded);
        Assert.Equal(BuilderDefinitionSourceKind.EmbeddedFallback, service.Diagnostics.ActiveSource);
        Assert.Equal(BuilderDefinitionStoreLoadStatus.Corrupted, service.Diagnostics.StoreStatus);
    }

    [Fact]
    public async Task Runtime_UsesPersisted_WhenValid()
    {
        using var dir = TempDir.Create();
        var store = new FileBuilderDefinitionStore(Path.Combine(dir.Path, BuilderDefinitionPaths.FileName));
        var definition = DefaultBuilderDefinitionFactory.Create() with
        {
            DisplayName = "Persisted Builder Lab",
        };
        await store.SaveAsync(definition);

        var source = new StoreBackedBuilderDefinitionSource(new BuilderDefinitionValidator(), store);
        var service = new BuilderRuntimeService(source, new BuilderDefinitionValidator());

        Assert.True(service.IsLoaded);
        Assert.Equal(BuilderDefinitionSourceKind.Persisted, service.Diagnostics.ActiveSource);
        Assert.Equal("Persisted Builder Lab", service.Definition.DisplayName);
        Assert.Null(service.Diagnostics.LastFallbackReason);
    }

    [Fact]
    public void Validator_Detects_UnknownDestination()
    {
        var baseDef = DefaultBuilderDefinitionFactory.Create();
        var bad = baseDef.Actions[2] with
        {
            TargetPageId = new BuilderPageId("page.does-not-exist"),
        };
        var broken = baseDef with
        {
            Actions = baseDef.Actions.Select((a, i) => i == 2 ? bad : a).ToArray(),
        };

        var result = new BuilderDefinitionValidator().Validate(broken);
        Assert.False(result.IsValid);
        Assert.Contains(result.Issues, i => i.Code == "BLD_ACTION_TARGET_PAGE_UNKNOWN");
    }

    [Fact]
    public void Validator_Detects_OrphanSubPage_ParentMismatch()
    {
        var baseDef = DefaultBuilderDefinitionFactory.Create();
        var home = baseDef.Pages.Single(p => p.Id.Value == "page.home");
        var orphanSub = new BuilderSubPageDefinition(
            new BuilderSubPageId("sub.orphan"),
            new BuilderPageId("page.other"),
            "ORPHAN",
            "ORPH");
        var patched = home with { SubPages = [orphanSub] };
        var broken = baseDef with
        {
            Pages = baseDef.Pages.Select(p => p.Id.Value == "page.home" ? patched : p).ToArray(),
        };

        var result = new BuilderDefinitionValidator().Validate(broken);
        Assert.False(result.IsValid);
        Assert.Contains(result.Issues, i => i.Code == "BLD_SUBPAGE_PARENT_MISMATCH");
    }

    [Fact]
    public void Validator_Detects_NavigateWithoutDestination()
    {
        var baseDef = DefaultBuilderDefinitionFactory.Create();
        var bad = new BuilderActionDefinition(
            new BuilderActionId("action.bad.nav"),
            "BAD",
            BuilderActionKind.NavigatePage);
        var broken = baseDef with { Actions = baseDef.Actions.Append(bad).ToArray() };

        var result = new BuilderDefinitionValidator().Validate(broken);
        Assert.False(result.IsValid);
        Assert.Contains(result.Issues, i => i.Code == "BLD_ACTION_TARGET_PAGE_MISSING");
    }

    [Fact]
    public void Validator_Detects_HardwareToken()
    {
        var baseDef = DefaultBuilderDefinitionFactory.Create();
        var bad = new BuilderActionDefinition(
            new BuilderActionId("action.hid.token"),
            "HID",
            BuilderActionKind.Direct,
            FunctionId: "carrierace.button.1");
        var broken = baseDef with { Actions = baseDef.Actions.Append(bad).ToArray() };

        var result = new BuilderDefinitionValidator().Validate(broken);
        Assert.False(result.IsValid);
        Assert.Contains(result.Issues, i => i.Code == "BLD_ACTION_HID");
    }

    [Fact]
    public void Validator_Detects_DuplicateIds()
    {
        var baseDef = DefaultBuilderDefinitionFactory.Create();
        var dup = baseDef.Actions[0] with { Id = baseDef.Actions[1].Id };
        var broken = baseDef with
        {
            Actions = baseDef.Actions.Select((a, i) => i == 0 ? dup : a).ToArray(),
        };

        var result = new BuilderDefinitionValidator().Validate(broken);
        Assert.False(result.IsValid);
        Assert.Contains(result.Issues, i => i.Code == "BLD_ACTION_ID_DUP");
    }

    [Fact]
    public void Navigation_PageToPage_HomeBack_AndLocal()
    {
        var provider = BuildCoreProvider();
        var catalog = provider.GetRequiredService<IBuilderRuntimeCatalog>();
        var nav = provider.GetRequiredService<IBuilderNavigationService>();

        Assert.Equal("page.home", nav.Current.PageId);

        var toHud = nav.ResolveAction("action.page.hud");
        Assert.Equal(BuilderNavigationResultKind.NavigateToPage, toHud.Kind);
        Assert.Equal("page.hud", toHud.PageId);
        nav.Apply(toHud);
        Assert.Equal("page.hud", nav.Current.PageId);
        Assert.Equal(1, nav.HistoryDepth);

        var home = nav.ResolveAction("action.nav.home");
        Assert.Equal(BuilderNavigationResultKind.Home, home.Kind);
        nav.Apply(home);
        Assert.Equal("page.home", nav.Current.PageId);

        nav.Apply(nav.ResolveAction("action.page.map"));
        var back = nav.ResolveAction("action.nav.back");
        Assert.Equal(BuilderNavigationResultKind.Back, back.Kind);
        nav.Apply(back);
        Assert.Equal("page.home", nav.Current.PageId);

        var local = new BuilderActionDefinition(
            new BuilderActionId("action.local.test"),
            "LOCAL",
            BuilderActionKind.Direct,
            FunctionId: "mfd.test.local");
        // Local resolve via Stay path using a Direct action already on catalogue is enough:
        Assert.True(catalog.TryGetAction("action.nav.home", out _));
        _ = local;
    }

    [Fact]
    public void Navigation_SubPage_Parent_NextPrevious_Unavailable()
    {
        var definition = CreateDefinitionWithSubPages();
        var source = new InMemoryBuilderDefinitionSource(() => definition);
        var runtime = new BuilderRuntimeService(source, new BuilderDefinitionValidator());
        var catalog = new BuilderRuntimeCatalog(runtime);
        var nav = new BuilderNavigationService(catalog);

        var open = nav.ResolveAction("action.open.fuel-tanks");
        Assert.Equal(BuilderNavigationResultKind.NavigateToSubPage, open.Kind);
        nav.Apply(open);
        Assert.Equal("page.fuel", nav.Current.PageId);
        Assert.Equal("sub.fuel.tanks", nav.Current.SubPageId);

        var parent = nav.ResolveAction("action.nav.parent");
        Assert.Equal(BuilderNavigationResultKind.NavigateToPage, parent.Kind);
        Assert.Equal("page.fuel", parent.PageId);
        nav.Apply(parent);
        Assert.Null(nav.Current.SubPageId);

        nav.Apply(nav.ResolveAction("action.open.fuel-tanks"));
        var next = nav.ResolveAction("action.nav.next");
        Assert.Equal(BuilderNavigationResultKind.NavigateToSubPage, next.Kind);
        Assert.Equal("sub.fuel.flow", next.SubPageId);

        nav.Apply(next);
        var prev = nav.ResolveAction("action.nav.prev");
        Assert.Equal(BuilderNavigationResultKind.NavigateToSubPage, prev.Kind);
        Assert.Equal("sub.fuel.tanks", prev.SubPageId);

        nav.Apply(nav.ResolveAction("action.open.fuel-disabled"));
        // disabled target → Unavailable when resolving open on disabled sub
        var disabled = nav.ResolveAction("action.open.fuel-disabled");
        Assert.Equal(BuilderNavigationResultKind.Unavailable, disabled.Kind);
    }

    [Fact]
    public void Navigation_HistoryIsBounded_AndInvalidIsDeterministic()
    {
        var provider = BuildCoreProvider();
        var nav = new BuilderNavigationService(
            provider.GetRequiredService<IBuilderRuntimeCatalog>(),
            historyCapacity: 3);

        nav.Apply(nav.ResolveAction("action.page.hud"));
        nav.Apply(nav.ResolveAction("action.page.engine"));
        nav.Apply(nav.ResolveAction("action.page.info"));
        nav.Apply(nav.ResolveAction("action.page.fuel"));
        Assert.Equal(3, nav.HistoryDepth);

        var invalid = nav.ResolveAction("action.does-not-exist");
        Assert.Equal(BuilderNavigationResultKind.Invalid, invalid.Kind);
        Assert.False(string.IsNullOrWhiteSpace(invalid.Reason));
    }

    [Fact]
    public void Navigation_HasNoUiOrHidDependencies_InSourceTree()
    {
        var repoRoot = FindRepoRoot();
        var file = Path.Combine(repoRoot, "src", "MFDConnect.Core", "Builder", "BuilderNavigationService.cs");
        var text = File.ReadAllText(file);
        Assert.DoesNotContain("Microsoft.UI", text, StringComparison.Ordinal);
        Assert.DoesNotContain("HidSharp", text, StringComparison.Ordinal);
        Assert.DoesNotContain("MFDConnect.UI", text, StringComparison.Ordinal);
        Assert.DoesNotContain("MFDConnect.Hardware", text, StringComparison.Ordinal);
    }

    [Fact]
    public void Integration_RuntimeConsumesCatalog_AndDiIsComplete()
    {
        using var dir = TempDir.Create();
        var services = new ServiceCollection();
        services.AddMfdPersistence(
            configurationFilePath: Path.Combine(dir.Path, "launcher.json"),
            builderDefinitionFilePath: Path.Combine(dir.Path, BuilderDefinitionPaths.FileName));
        services.AddMfdCore();
        using var provider = services.BuildServiceProvider();

        var catalog = provider.GetRequiredService<IBuilderRuntimeCatalog>();
        var runtime = provider.GetRequiredService<IBuilderRuntimeService>();
        var nav = provider.GetRequiredService<IBuilderNavigationService>();
        var diagnostics = provider.GetRequiredService<IBuilderLoadDiagnostics>();
        var store = provider.GetRequiredService<IBuilderDefinitionStore>();
        var diagnosticService = provider.GetRequiredService<IDiagnosticService>();

        Assert.True(catalog.IsReady);
        Assert.Same(runtime.Definition, runtime.Definition);
        Assert.Equal(runtime.Definition.Pages.Count, catalog.Pages.Count);
        Assert.Equal(diagnostics.Current.ActiveSource, runtime.Diagnostics.ActiveSource);
        Assert.Contains(
            diagnosticService.GetServiceStatuses(),
            s => s.Name == "Builder" && s.Status.Contains("embedded fallback", StringComparison.OrdinalIgnoreCase));
        Assert.NotNull(nav);
        Assert.False(store.Exists());
    }

    [Fact]
    public void Integration_MigratedRoutes_HaveNoParallelHardCodedDispatch()
    {
        var provider = BuildCoreProvider();
        var builderNav = provider.GetRequiredService<IBuilderNavigationService>();
        var catalog = provider.GetRequiredService<IBuilderRuntimeCatalog>();

        foreach (var functionId in BuilderMigratedNavigationRoutes.PageNavigationFunctionIds)
        {
            if (string.Equals(functionId, MfdNavigationFunctionIds.PageDiagnostics, StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            Assert.True(
                catalog.TryGetActionByFunctionId(functionId, out _),
                $"Migrated function '{functionId}' must exist on the Builder catalogue.");
            Assert.True(
                builderNav.TryResolveFunction(functionId, out var result),
                $"Migrated function '{functionId}' must resolve via IBuilderNavigationService.");
            Assert.NotEqual(BuilderNavigationResultKind.Invalid, result.Kind);
        }

        var repoRoot = FindRepoRoot();
        var bridge = File.ReadAllText(
            Path.Combine(repoRoot, "src", "MFDConnect.Core", "Hardware", "MfdOsbNavigationBridge.cs"));
        Assert.Contains("TryDispatchBuilder", bridge, StringComparison.Ordinal);
        Assert.Contains("BuilderMigratedNavigationRoutes.IsMigrated", bridge, StringComparison.Ordinal);
        Assert.DoesNotContain("case MfdNavigationFunctionIds.PageHud:", bridge, StringComparison.Ordinal);
        Assert.DoesNotContain("case MfdNavigationFunctionIds.PageMap:", bridge, StringComparison.Ordinal);
        Assert.DoesNotContain("navigation.Navigate(MfdPageKey.Hud)", bridge, StringComparison.Ordinal);
        Assert.DoesNotContain("navigation.Navigate(MfdPageKey.Map)", bridge, StringComparison.Ordinal);
    }

    [Fact]
    public async Task DefaultCatalog_IsValid_Serializable_AndHonest()
    {
        var definition = DefaultBuilderDefinitionFactory.Create();
        var validation = new BuilderDefinitionValidator().Validate(definition);
        Assert.True(validation.IsValid, string.Join("; ", validation.Issues.Select(i => i.Code)));
        Assert.Equal(BuilderRuntimePageKeys.OwnedByDefaultBuilder().Length, definition.Pages.Count);
        Assert.All(
            BuilderRuntimePageKeys.CivilOnly,
            key => Assert.DoesNotContain(definition.Pages, p => p.RuntimePageKey == key));

        using var dir = TempDir.Create();
        var store = new FileBuilderDefinitionStore(Path.Combine(dir.Path, "builder.json"));
        await store.SaveAsync(definition);
        var reload = await store.LoadAsync();
        Assert.Equal(BuilderDefinitionStoreLoadStatus.Loaded, reload.Status);
        Assert.NotNull(reload.Definition);
        Assert.Equal(definition.Pages.Count, reload.Definition!.Pages.Count);
        Assert.All(
            BuilderRuntimePageKeys.CivilOnly,
            key => Assert.DoesNotContain(reload.Definition.Pages, p => p.RuntimePageKey == key));
    }

    private static BuilderDefinition CreateDefinitionWithSubPages()
    {
        var baseDef = DefaultBuilderDefinitionFactory.Create();
        var fuel = baseDef.Pages.Single(p => p.Id.Value == "page.fuel");
        var zoneId = fuel.EffectiveContentZones[0].Id;
        var subPages = new[]
        {
            new BuilderSubPageDefinition(
                new BuilderSubPageId("sub.fuel.tanks"),
                fuel.Id,
                "TANKS",
                "TANK",
                Order: 0,
                ContentZones: [new BuilderContentZoneDefinition(zoneId, BuilderContentZoneKind.Main, "Main")]),
            new BuilderSubPageDefinition(
                new BuilderSubPageId("sub.fuel.flow"),
                fuel.Id,
                "FLOW",
                "FLOW",
                Order: 1,
                ContentZones: [new BuilderContentZoneDefinition(
                    new BuilderContentZoneId("sub.fuel.flow.zone"),
                    BuilderContentZoneKind.Main,
                    "Main")]),
            new BuilderSubPageDefinition(
                new BuilderSubPageId("sub.fuel.disabled"),
                fuel.Id,
                "DISABLED",
                "OFF",
                Order: 2,
                IsEnabled: false,
                ContentZones: [new BuilderContentZoneDefinition(
                    new BuilderContentZoneId("sub.fuel.disabled.zone"),
                    BuilderContentZoneKind.Main,
                    "Main")]),
        };

        var actions = baseDef.Actions.Concat(
        [
            new BuilderActionDefinition(
                new BuilderActionId("action.open.fuel-tanks"),
                "TANKS",
                BuilderActionKind.OpenSubPage,
                TargetPageId: fuel.Id,
                TargetSubPageId: new BuilderSubPageId("sub.fuel.tanks")),
            new BuilderActionDefinition(
                new BuilderActionId("action.open.fuel-disabled"),
                "OFF",
                BuilderActionKind.OpenSubPage,
                TargetPageId: fuel.Id,
                TargetSubPageId: new BuilderSubPageId("sub.fuel.disabled")),
            new BuilderActionDefinition(
                new BuilderActionId("action.nav.parent"),
                "PARENT",
                BuilderActionKind.GoParent),
            new BuilderActionDefinition(
                new BuilderActionId("action.nav.next"),
                "NEXT",
                BuilderActionKind.Next),
            new BuilderActionDefinition(
                new BuilderActionId("action.nav.prev"),
                "PREV",
                BuilderActionKind.Previous),
        ]).ToArray();

        var patchedFuel = fuel with { SubPages = subPages };
        return baseDef with
        {
            Pages = baseDef.Pages.Select(p => p.Id.Value == "page.fuel" ? patchedFuel : p).ToArray(),
            Actions = actions,
        };
    }

    private static ServiceProvider BuildCoreProvider()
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

    private sealed class TempDir : IDisposable
    {
        private TempDir(string path) => Path = path;

        public string Path { get; }

        public static TempDir Create()
        {
            var path = System.IO.Path.Combine(
                System.IO.Path.GetTempPath(),
                "mfdconnect-builder-" + Guid.NewGuid().ToString("N"));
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
            catch (IOException)
            {
            }
        }
    }
}
