using System.Text;
using MFDConnect.Core.DependencyInjection;
using MFDConnect.Core.Keymap;
using MFDConnect.Persistence;
using MFDConnect.Persistence.DependencyInjection;
using MFDConnect.Persistence.Stores;
using MFDConnect.Shared;
using MFDConnect.Shared.Contracts;
using MFDConnect.Shared.Models.Hardware;
using MFDConnect.Shared.Models.Keymap;
using MFDConnect.Shared.Models.Mfd;
using Microsoft.Extensions.DependencyInjection;

namespace MFDConnect.Core.Tests;

/// <summary>013.1 — Keymap JSON persistence, recovery, reset, diagnostics.</summary>
public sealed class KeymapPersistence0131Tests
{
    [Fact]
    public void ProductInfo_Is_0_13_1()
    {
        Assert.Equal("2.0.0", ProductInfo.Version);
    }

    [Fact]
    public void KeymapDefinitionPaths_Default_IsUnderLocalAppData()
    {
        var expected = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "MFDConnect",
            KeymapDefinitionPaths.FileName);

        Assert.Equal(expected, KeymapDefinitionPaths.DefaultFilePath);
        Assert.Equal("keymap-definition.json", KeymapDefinitionPaths.FileName);
    }

    [Fact]
    public async Task Store_FileAbsent_ReturnsNotFound()
    {
        using var dir = TempDir.Create();
        var store = new FileKeymapDefinitionStore(Path.Combine(dir.Path, "missing.json"));

        var load = await store.LoadAsync();
        Assert.Equal(KeymapDefinitionStoreLoadStatus.NotFound, load.Status);
        Assert.Null(load.Definition);
        Assert.False(store.Exists());
    }

    [Fact]
    public async Task Store_Save_CreatesDirectory_AndRoundTrips()
    {
        using var dir = TempDir.Create();
        var nested = Path.Combine(dir.Path, "nested", "store");
        var path = Path.Combine(nested, KeymapDefinitionPaths.FileName);
        var store = new FileKeymapDefinitionStore(path);
        var original = DefaultKeymapDefinitionFactory.Create() with
        {
            DisplayName = "Persisted Keymap Lab",
        };

        var save = await store.SaveAsync(original);
        Assert.True(save.Succeeded);
        Assert.True(Directory.Exists(nested));
        Assert.True(store.Exists());

        var load = await store.LoadAsync();
        Assert.Equal(KeymapDefinitionStoreLoadStatus.Loaded, load.Status);
        Assert.NotNull(load.Definition);
        Assert.Equal(original.Id, load.Definition!.Id);
        Assert.Equal(original.DisplayName, load.Definition.DisplayName);
        Assert.Equal(original.ActiveProfileId, load.Definition.ActiveProfileId);
        Assert.Equal(original.PhysicalInputs.Count, load.Definition.PhysicalInputs.Count);
        Assert.Equal(
            original.RequireActiveProfile().Bindings.Count,
            load.Definition.RequireActiveProfile().Bindings.Count);

        // Physical ids preserved verbatim — never renumbered from list position.
        var top1 = new PhysicalInputId(CarrierAceControlIds.Button(CarrierAceButton.Top1));
        Assert.Contains(load.Definition.PhysicalInputs, p => p.Id.Equals(top1));
        Assert.Equal("carrierace.button.top1", top1.Value);
    }

    [Fact]
    public async Task Store_Serialization_IsDeterministic_AndUtf8()
    {
        using var dir = TempDir.Create();
        var path = Path.Combine(dir.Path, KeymapDefinitionPaths.FileName);
        var store = new FileKeymapDefinitionStore(path);
        var definition = DefaultKeymapDefinitionFactory.Create();

        await store.SaveAsync(definition);
        var first = StripWrittenAt(await File.ReadAllTextAsync(path));
        await store.SaveAsync(definition);
        var second = StripWrittenAt(await File.ReadAllTextAsync(path));

        Assert.Equal(first, second);
        Assert.Contains("\"schemaVersion\": 1", first, StringComparison.Ordinal);
        Assert.Contains("\"definitionId\":", first, StringComparison.Ordinal);
        Assert.Contains("\"activeProfileId\":", first, StringComparison.Ordinal);
        Assert.Contains("\"physicalInputId\":", first, StringComparison.Ordinal);
        Assert.DoesNotContain("\uFEFF", first, StringComparison.Ordinal);

        var bytes = await File.ReadAllBytesAsync(path);
        Assert.False(bytes.Length >= 3 && bytes[0] == 0xEF && bytes[1] == 0xBB && bytes[2] == 0xBF);
        _ = Encoding.UTF8.GetString(bytes);
    }

    [Fact]
    public async Task Store_AtomicWrite_LeavesNoTempArtifact()
    {
        using var dir = TempDir.Create();
        var path = Path.Combine(dir.Path, KeymapDefinitionPaths.FileName);
        var store = new FileKeymapDefinitionStore(path);

        await store.SaveAsync(DefaultKeymapDefinitionFactory.Create());
        Assert.True(File.Exists(path));
        Assert.False(File.Exists(path + ".tmp"));
        Assert.False(File.Exists(path + ".bak"));
    }

    [Fact]
    public async Task Store_Rejects_UnsupportedSchemaVersion()
    {
        using var dir = TempDir.Create();
        var path = Path.Combine(dir.Path, KeymapDefinitionPaths.FileName);
        await File.WriteAllTextAsync(
            path,
            """
            {
              "schemaVersion": 99,
              "definitionId": "x",
              "displayName": "x",
              "activeProfileId": "p",
              "profiles": [],
              "physicalInputs": []
            }
            """);

        var store = new FileKeymapDefinitionStore(path);
        var load = await store.LoadAsync();
        Assert.Equal(KeymapDefinitionStoreLoadStatus.UnknownVersion, load.Status);
        Assert.Equal(99, load.DocumentVersion);
        Assert.True(File.Exists(path), "Unsupported versions must be preserved for future migration.");
    }

    [Fact]
    public async Task Store_CorruptedJson_ArchivesAndReturnsCorrupted()
    {
        using var dir = TempDir.Create();
        var path = Path.Combine(dir.Path, KeymapDefinitionPaths.FileName);
        await File.WriteAllTextAsync(path, "{ not-json");

        var store = new FileKeymapDefinitionStore(path);
        var load = await store.LoadAsync();

        Assert.Equal(KeymapDefinitionStoreLoadStatus.Corrupted, load.Status);
        Assert.True(load.RecoveryTriggered);
        Assert.False(string.IsNullOrWhiteSpace(load.BackupPath));
        Assert.True(File.Exists(load.BackupPath!));
        Assert.False(File.Exists(path), "Primary corrupt file should be moved aside to avoid recovery loops.");

        var second = await store.LoadAsync();
        Assert.Equal(KeymapDefinitionStoreLoadStatus.NotFound, second.Status);
        Assert.False(second.RecoveryTriggered);
    }

    [Fact]
    public async Task Store_TruncatedJson_ArchivesAndReturnsCorrupted()
    {
        using var dir = TempDir.Create();
        var path = Path.Combine(dir.Path, KeymapDefinitionPaths.FileName);
        await File.WriteAllTextAsync(path, """{"schemaVersion":1,"definitionId":"x" """);

        var store = new FileKeymapDefinitionStore(path);
        var load = await store.LoadAsync();
        Assert.Equal(KeymapDefinitionStoreLoadStatus.Corrupted, load.Status);
        Assert.True(load.RecoveryTriggered);
        Assert.True(File.Exists(load.BackupPath!));
    }

    [Fact]
    public async Task Store_UnknownEnumValue_ReturnsInvalid_WithRecovery()
    {
        using var dir = TempDir.Create();
        var path = Path.Combine(dir.Path, KeymapDefinitionPaths.FileName);
        var embedded = DefaultKeymapDefinitionFactory.Create();
        var store = new FileKeymapDefinitionStore(path);
        await store.SaveAsync(embedded);

        var json = await File.ReadAllTextAsync(path);
        json = json.Replace("\"OsbTop\"", "\"NotARealKind\"", StringComparison.Ordinal);
        await File.WriteAllTextAsync(path, json);

        var load = await store.LoadAsync();
        Assert.Equal(KeymapDefinitionStoreLoadStatus.Invalid, load.Status);
        Assert.True(load.RecoveryTriggered);
        Assert.Contains("unknown kind", load.Message!, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Persistence_Save_RejectsInvalidDefinition()
    {
        using var dir = TempDir.Create();
        var store = new FileKeymapDefinitionStore(Path.Combine(dir.Path, KeymapDefinitionPaths.FileName));
        var validator = new KeymapDefinitionValidator();
        var persistence = new KeymapDefinitionPersistenceService(validator, store);

        var broken = DefaultKeymapDefinitionFactory.Create() with { SchemaVersion = 99 };
        var result = await persistence.SaveAsync(broken);

        Assert.Equal(KeymapDefinitionStoreSaveStatus.RejectedInvalid, result.Status);
        Assert.False(store.Exists());
        Assert.Equal(KeymapDefinitionStoreSaveStatus.RejectedInvalid, persistence.Diagnostics.SaveStatus);
    }

    [Fact]
    public async Task Persistence_Reset_RestoresEmbeddedDefault()
    {
        using var dir = TempDir.Create();
        var path = Path.Combine(dir.Path, KeymapDefinitionPaths.FileName);
        var store = new FileKeymapDefinitionStore(path);
        var custom = DefaultKeymapDefinitionFactory.Create() with
        {
            DisplayName = "User Keymap",
            ActiveProfileId = new KeymapProfileId("keymap.profile.custom"),
            Profiles =
            [
                DefaultKeymapDefinitionFactory.Create().RequireActiveProfile() with
                {
                    Id = new KeymapProfileId("keymap.profile.custom"),
                    Name = "Custom",
                },
            ],
        };
        await store.SaveAsync(custom);

        var persistence = new KeymapDefinitionPersistenceService(new KeymapDefinitionValidator(), store);
        var reset = await persistence.ResetAsync();

        Assert.True(reset.Succeeded);
        Assert.NotNull(reset.Definition);
        Assert.Equal(DefaultKeymapDefinitionFactory.DefinitionStableId, reset.Definition!.Id.Value);
        Assert.Equal(DefaultKeymapDefinitionFactory.ProfileStableId, reset.Definition.ActiveProfileId.Value);
        Assert.False(string.IsNullOrWhiteSpace(reset.BackupPath));
        Assert.True(File.Exists(reset.BackupPath!));

        var reload = await store.LoadAsync();
        Assert.Equal(KeymapDefinitionStoreLoadStatus.Loaded, reload.Status);
        Assert.Equal(DefaultKeymapDefinitionFactory.ProfileStableId, reload.Definition!.ActiveProfileId.Value);
        Assert.Equal(KeymapDefinitionStoreResetStatus.Succeeded, persistence.Diagnostics.ResetStatus);
    }

    [Fact]
    public async Task Runtime_FallsBackToEmbedded_WhenStoreMissing()
    {
        using var dir = TempDir.Create();
        var store = new FileKeymapDefinitionStore(Path.Combine(dir.Path, "absent.json"));
        var source = new StoreBackedKeymapDefinitionSource(new KeymapDefinitionValidator(), store);
        var service = new KeymapRuntimeService(source, new KeymapDefinitionValidator());

        Assert.True(service.IsLoaded);
        Assert.True(service.Validation.IsValid);
        Assert.Equal(KeymapDefinitionSourceKind.EmbeddedFallback, service.Diagnostics.ActiveSource);
        Assert.Equal("EmbeddedDefault", service.Diagnostics.ActiveSourceLabel);
        Assert.False(string.IsNullOrWhiteSpace(service.Diagnostics.LastFallbackReason));
        Assert.Equal(DefaultKeymapDefinitionFactory.DefinitionStableId, service.Definition.Id.Value);
        Assert.Equal(store.FilePath, service.Diagnostics.StorePath);
        await Task.CompletedTask;
    }

    [Fact]
    public async Task Runtime_UsesRecoverySource_WhenStoreCorrupted()
    {
        using var dir = TempDir.Create();
        var path = Path.Combine(dir.Path, KeymapDefinitionPaths.FileName);
        await File.WriteAllTextAsync(path, "@@@");
        var store = new FileKeymapDefinitionStore(path);
        var source = new StoreBackedKeymapDefinitionSource(new KeymapDefinitionValidator(), store);
        var service = new KeymapRuntimeService(source, new KeymapDefinitionValidator());

        Assert.True(service.IsLoaded);
        Assert.Equal(KeymapDefinitionSourceKind.Recovery, service.Diagnostics.ActiveSource);
        Assert.Equal("Recovery", service.Diagnostics.ActiveSourceLabel);
        Assert.Equal(KeymapDefinitionStoreLoadStatus.Corrupted, service.Diagnostics.StoreStatus);
        Assert.True(service.Diagnostics.RecoveryTriggered);
        Assert.False(string.IsNullOrWhiteSpace(service.Diagnostics.RecoveryReason));
        Assert.False(string.IsNullOrWhiteSpace(service.Diagnostics.BackupPath));
        Assert.Equal(DefaultKeymapDefinitionFactory.DefinitionStableId, service.Definition.Id.Value);
    }

    [Fact]
    public async Task Runtime_UsesPersisted_WhenValid()
    {
        using var dir = TempDir.Create();
        var store = new FileKeymapDefinitionStore(Path.Combine(dir.Path, KeymapDefinitionPaths.FileName));
        var definition = DefaultKeymapDefinitionFactory.Create() with
        {
            DisplayName = "Persisted Keymap Lab",
        };
        await store.SaveAsync(definition);

        var source = new StoreBackedKeymapDefinitionSource(new KeymapDefinitionValidator(), store);
        var service = new KeymapRuntimeService(source, new KeymapDefinitionValidator());

        Assert.True(service.IsLoaded);
        Assert.Equal(KeymapDefinitionSourceKind.Persisted, service.Diagnostics.ActiveSource);
        Assert.Equal("UserStore", service.Diagnostics.ActiveSourceLabel);
        Assert.Equal("Persisted Keymap Lab", service.Definition.DisplayName);
        Assert.Null(service.Diagnostics.LastFallbackReason);
        Assert.False(service.Diagnostics.RecoveryTriggered);
    }

    [Fact]
    public async Task Runtime_DoesNotReadJsonFileDirectly()
    {
        var repoRoot = FindRepoRoot();
        var runtimeFile = Path.Combine(repoRoot, "src", "MFDConnect.Core", "Keymap", "KeymapRuntimeService.cs");
        var text = await File.ReadAllTextAsync(runtimeFile);

        Assert.DoesNotContain("File.Read", text, StringComparison.Ordinal);
        Assert.DoesNotContain("File.Write", text, StringComparison.Ordinal);
        Assert.DoesNotContain("keymap-definition.json", text, StringComparison.Ordinal);
        Assert.DoesNotContain("JsonSerializer", text, StringComparison.Ordinal);
    }

    [Fact]
    public void EmbeddedDefault_IsValid_AndIndependentOfUserStore()
    {
        var embedded = DefaultKeymapDefinitionFactory.Create();
        var validation = new KeymapDefinitionValidator().Validate(embedded);
        Assert.True(validation.IsValid, string.Join("; ", validation.Issues.Select(i => i.Code)));
        Assert.Equal("013.4", embedded.EffectiveMetadata["module"]);
        Assert.Equal(CarrierAcePhysicalInputCatalog.Create().Count, embedded.PhysicalInputs.Count);

        // Mutating a saved copy must not change a freshly created embedded catalogue.
        var mutated = embedded with { DisplayName = "mutated" };
        Assert.NotEqual(mutated.DisplayName, DefaultKeymapDefinitionFactory.Create().DisplayName);
    }

    [Fact]
    public void PhysicalIds_AreNotDerivedFromListPosition()
    {
        var catalog = CarrierAcePhysicalInputCatalog.Create();
        for (var i = 0; i < catalog.Count; i++)
        {
            Assert.NotEqual(i.ToString(), catalog[i].Id.Value);
            Assert.DoesNotContain($"[{i}]", catalog[i].Id.Value, StringComparison.Ordinal);
        }

        Assert.Equal(
            "carrierace.button.top1",
            catalog.Single(c => c.BezelIndex == 1 && c.Kind == PhysicalInputKind.OsbTop).Id.Value);
    }

    [Fact]
    public void Architecture_KeymapHasNoUiOrHidSdkDependencies()
    {
        var repoRoot = FindRepoRoot();
        foreach (var relative in new[]
                 {
                     Path.Combine("src", "MFDConnect.Core", "Keymap"),
                     Path.Combine("src", "MFDConnect.Persistence", "Stores", "FileKeymapDefinitionStore.cs"),
                     Path.Combine("src", "MFDConnect.Persistence", "Serialization", "KeymapDefinitionDocument.cs"),
                     Path.Combine("src", "MFDConnect.Persistence", "Serialization", "KeymapDefinitionDocumentMapper.cs"),
                 })
        {
            var full = Path.Combine(repoRoot, relative);
            if (Directory.Exists(full))
            {
                foreach (var file in Directory.EnumerateFiles(full, "*.cs"))
                {
                    AssertNoForbiddenDeps(file);
                }
            }
            else
            {
                AssertNoForbiddenDeps(full);
            }
        }
    }

    [Fact]
    public void Integration_DiWiresStoreSourceAndPersistence()
    {
        using var dir = TempDir.Create();
        var services = new ServiceCollection();
        services.AddMfdPersistence(
            configurationFilePath: Path.Combine(dir.Path, "launcher.json"),
            builderDefinitionFilePath: Path.Combine(dir.Path, BuilderDefinitionPaths.FileName),
            keymapDefinitionFilePath: Path.Combine(dir.Path, KeymapDefinitionPaths.FileName));
        services.AddMfdCore();
        using var provider = services.BuildServiceProvider();

        var store = provider.GetRequiredService<IKeymapDefinitionStore>();
        var source = provider.GetRequiredService<IKeymapDefinitionSource>();
        var persistence = provider.GetRequiredService<IKeymapDefinitionPersistence>();
        var runtime = provider.GetRequiredService<IKeymapRuntimeService>();
        var catalog = provider.GetRequiredService<IKeymapRuntimeCatalog>();

        Assert.IsType<FileKeymapDefinitionStore>(store);
        Assert.IsType<StoreBackedKeymapDefinitionSource>(source);
        Assert.Same(source, provider.GetRequiredService<StoreBackedKeymapDefinitionSource>());
        Assert.True(runtime.IsLoaded);
        Assert.True(catalog.IsReady);
        Assert.Equal(KeymapDefinitionSourceKind.EmbeddedFallback, runtime.Diagnostics.ActiveSource);
        Assert.False(store.Exists());
        Assert.NotNull(persistence);
    }

    [Fact]
    public async Task Integration_SaveThenRuntimeReload_UsesUserStore()
    {
        using var dir = TempDir.Create();
        var keymapPath = Path.Combine(dir.Path, KeymapDefinitionPaths.FileName);
        var services = new ServiceCollection();
        services.AddMfdPersistence(
            configurationFilePath: Path.Combine(dir.Path, "launcher.json"),
            builderDefinitionFilePath: Path.Combine(dir.Path, BuilderDefinitionPaths.FileName),
            keymapDefinitionFilePath: keymapPath);
        services.AddMfdCore();
        using var provider = services.BuildServiceProvider();

        var persistence = provider.GetRequiredService<IKeymapDefinitionPersistence>();
        var runtime = provider.GetRequiredService<IKeymapRuntimeService>();
        var custom = DefaultKeymapDefinitionFactory.Create() with { DisplayName = "DI Persisted" };

        var save = await persistence.SaveAsync(custom);
        Assert.True(save.Succeeded);

        var validation = runtime.Reload();
        Assert.True(validation.IsValid);
        Assert.Equal(KeymapDefinitionSourceKind.Persisted, runtime.Diagnostics.ActiveSource);
        Assert.Equal("DI Persisted", runtime.Definition.DisplayName);
    }

    private static string StripWrittenAt(string json)
    {
        // writtenAtUtc is intentionally refreshed on each save; structure must stay stable.
        return System.Text.RegularExpressions.Regex.Replace(
            json,
            "\\s*\"writtenAtUtc\":\\s*\"[^\"]+\",?",
            string.Empty);
    }

    private static void AssertNoForbiddenDeps(string file)
    {
        var text = File.ReadAllText(file);
        Assert.DoesNotContain("MFDConnect.UI", text, StringComparison.Ordinal);
        Assert.DoesNotContain("Microsoft.UI", text, StringComparison.Ordinal);
        Assert.DoesNotContain("HidSharp", text, StringComparison.Ordinal);
        Assert.DoesNotContain("MFDConnect.Hardware", text, StringComparison.Ordinal);
        Assert.DoesNotContain("MFDConnect.SimConnect", text, StringComparison.Ordinal);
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
                "mfdconnect-keymap-" + Guid.NewGuid().ToString("N"));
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
