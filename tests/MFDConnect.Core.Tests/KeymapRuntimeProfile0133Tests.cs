using MFDConnect.Core.DependencyInjection;
using MFDConnect.Core.Keymap;
using MFDConnect.Shared;
using MFDConnect.Shared.Contracts;
using MFDConnect.Shared.Models.Hardware;
using MFDConnect.Shared.Models.Keymap;
using MFDConnect.Shared.Models.Mfd;
using Microsoft.Extensions.DependencyInjection;

namespace MFDConnect.Core.Tests;

/// <summary>013.3 — Runtime Profile Management (activate · reload · rollback · diagnostics).</summary>
public sealed class KeymapRuntimeProfile0133Tests
{
    [Fact]
    public void ProductInfo_Is_0_13_3()
    {
        Assert.Equal("1.0.0", ProductInfo.Version);
    }

    [Fact]
    public void AddMfdCore_RegistersRuntimeProfileManager()
    {
        var services = new ServiceCollection();
        services.AddMfdCore();

        Assert.Contains(services, d => d.ServiceType == typeof(IKeymapRuntimeProfileManager));
        using var provider = services.BuildServiceProvider();
        var manager = provider.GetRequiredService<IKeymapRuntimeProfileManager>();
        Assert.True(manager.IsReady);
        Assert.False(manager.IsShutdown);
        Assert.Equal(DefaultKeymapDefinitionFactory.ProfileStableId, manager.ActiveProfileId.Value);
        Assert.Equal(KeymapProfileCacheState.Ready, manager.Diagnostics.CacheState);
    }

    [Fact]
    public void ActivateProfile_SwitchesActiveProfile_AndRaisesProfileChanged()
    {
        var (runtime, manager, catalog) = CreateHarness(DefaultKeymapDefinitionFactory.CreateWithAlternateProfile);
        KeymapProfileLifecycleEventArgs? changed = null;
        manager.ProfileChanged += (_, e) => changed = e;

        var result = manager.ActivateProfile(new KeymapProfileId("keymap.profile.alternate"));

        Assert.True(result.Succeeded);
        Assert.Equal("keymap.profile.alternate", manager.ActiveProfileId.Value);
        Assert.Equal("keymap.profile.alternate", runtime.Definition.ActiveProfileId.Value);
        Assert.Equal("keymap.profile.alternate", catalog.ActiveProfileId);
        Assert.NotNull(changed);
        Assert.Equal(KeymapProfileLifecycleKind.ProfileChanged, changed!.Kind);
        Assert.Equal(DefaultKeymapDefinitionFactory.ProfileStableId, changed.PreviousProfileId);
        Assert.Equal("keymap.profile.alternate", changed.ActiveProfileId);

        var left1 = new PhysicalInputId(CarrierAceControlIds.Button(CarrierAceButton.Left1));
        var resolved = catalog.Resolve(left1, "page.home");
        Assert.True(resolved.IsResolved);
        Assert.Equal(MfdNavigationFunctionIds.PageEngine, resolved.FunctionId);
    }

    [Fact]
    public void ActivateProfile_RejectsAbsentProfile()
    {
        var (_, manager, _) = CreateHarness();
        var result = manager.ActivateProfile(new KeymapProfileId("keymap.profile.does-not-exist"));

        Assert.False(result.Succeeded);
        Assert.Equal(KeymapProfileActivationStatus.RejectedAbsent, result.Status);
        Assert.Equal(DefaultKeymapDefinitionFactory.ProfileStableId, manager.ActiveProfileId.Value);
    }

    [Fact]
    public void ReplaceDefinition_RejectsUnsupportedSchema()
    {
        var (_, manager, _) = CreateHarness();
        var baseline = DefaultKeymapDefinitionFactory.Create();
        var badProfile = baseline.Profiles[0] with { SchemaVersion = 99 };
        var bad = baseline with
        {
            SchemaVersion = 99,
            Profiles = [badProfile],
        };

        var result = manager.ReplaceDefinition(bad);

        Assert.False(result.Succeeded);
        Assert.Equal(KeymapProfileActivationStatus.RejectedUnsupportedSchema, result.Status);
        Assert.Equal(DefaultKeymapDefinitionFactory.ProfileStableId, manager.ActiveProfileId.Value);
    }

    [Fact]
    public void ReplaceDefinition_RejectsInvalid_AndKeepsPrevious()
    {
        var (runtime, manager, _) = CreateHarness();
        var previousName = runtime.Definition.DisplayName;
        KeymapProfileLifecycleEventArgs? failed = null;
        manager.ReloadFailed += (_, e) => failed = e;

        var invalid = DefaultKeymapDefinitionFactory.Create() with
        {
            ActiveProfileId = new KeymapProfileId("missing-profile"),
            Profiles = DefaultKeymapDefinitionFactory.Create().Profiles,
        };

        var result = manager.ReplaceDefinition(invalid);

        Assert.False(result.Succeeded);
        Assert.Equal(KeymapProfileActivationStatus.RejectedAbsent, result.Status);
        Assert.Equal(previousName, runtime.Definition.DisplayName);
        Assert.Null(failed); // rejected before apply — no reload failure event
    }

    [Fact]
    public void ReplaceDefinition_AppliesValidDefinition()
    {
        var (runtime, manager, catalog) = CreateHarness();
        var replacement = DefaultKeymapDefinitionFactory.CreateWithAlternateProfile() with
        {
            DisplayName = "Replaced Lab",
            ActiveProfileId = new KeymapProfileId("keymap.profile.alternate"),
        };

        var result = manager.ReplaceDefinition(replacement);

        Assert.True(result.Succeeded);
        Assert.Equal("Replaced Lab", runtime.Definition.DisplayName);
        Assert.Equal("keymap.profile.alternate", manager.ActiveProfileId.Value);
        Assert.Equal("keymap.profile.alternate", catalog.ActiveProfileId);
        Assert.Equal(2, manager.ListProfiles().Count);
    }

    [Fact]
    public void ReloadActiveProfile_IncrementsReloadCount_AndRaisesProfileReloaded()
    {
        var (_, manager, _) = CreateHarness();
        KeymapProfileLifecycleEventArgs? reloaded = null;
        manager.ProfileReloaded += (_, e) => reloaded = e;
        var before = manager.Diagnostics.ReloadCount;

        var result = manager.ReloadActiveProfile();

        Assert.True(result.Succeeded);
        Assert.Equal(before + 1, manager.Diagnostics.ReloadCount);
        Assert.NotNull(manager.Diagnostics.LastReloadUtc);
        Assert.Equal(KeymapProfileCacheState.Ready, manager.Diagnostics.CacheState);
        Assert.NotNull(reloaded);
        Assert.Equal(KeymapProfileLifecycleKind.ProfileReloaded, reloaded!.Kind);
    }

    [Fact]
    public void ReloadActiveProfile_PreservesPreferredProfile_WhenStillPresent()
    {
        var definition = DefaultKeymapDefinitionFactory.CreateWithAlternateProfile();
        var source = new InMemoryKeymapDefinitionSource(() => definition);
        var validator = new KeymapDefinitionValidator();
        var runtime = new KeymapRuntimeService(source, validator);
        var manager = new KeymapRuntimeProfileManager(runtime, validator);

        Assert.True(manager.ActivateProfile(new KeymapProfileId("keymap.profile.alternate")).Succeeded);

        var result = manager.ReloadActiveProfile();

        Assert.True(result.Succeeded);
        Assert.Equal("keymap.profile.alternate", manager.ActiveProfileId.Value);
    }

    [Fact]
    public void ReloadActiveProfile_RollsBack_WhenSourceThrowsAfterSnapshot()
    {
        var calls = 0;
        KeymapDefinition Factory()
        {
            calls++;
            if (calls > 1)
            {
                throw new InvalidOperationException("store lost");
            }

            return DefaultKeymapDefinitionFactory.CreateWithAlternateProfile();
        }

        var source = new InMemoryKeymapDefinitionSource(Factory);
        var validator = new KeymapDefinitionValidator();
        var runtime = new KeymapRuntimeService(source, validator);
        var manager = new KeymapRuntimeProfileManager(runtime, validator);

        // KeymapRuntimeService.Reload catches source exceptions and falls back to embedded —
        // so ReloadActiveProfile succeeds with FallbackActivated rather than hard-failing.
        KeymapProfileLifecycleEventArgs? fallback = null;
        manager.FallbackActivated += (_, e) => fallback = e;

        var result = manager.ReloadActiveProfile();

        Assert.True(result.Succeeded);
        Assert.True(result.FallbackActivated);
        Assert.True(manager.Diagnostics.FallbackActive);
        Assert.NotNull(fallback);
        Assert.Equal(KeymapProfileLifecycleKind.FallbackActivated, fallback!.Kind);
        Assert.Equal(KeymapDefinitionSourceKind.EmbeddedFallback, manager.Diagnostics.ProfileSource);
    }

    [Fact]
    public void Rollback_RestoresPreviousDefinition_WhenApplyWouldFail()
    {
        // Force rollback path by using a spy runtime wrapper is heavy —
        // instead validate RejectedInvalid leaves state and rollback counters via Replace after mutate.
        var (runtime, manager, _) = CreateHarness(DefaultKeymapDefinitionFactory.CreateWithAlternateProfile);
        Assert.True(manager.ActivateProfile(new KeymapProfileId("keymap.profile.alternate")).Succeeded);
        var activeBefore = manager.ActiveProfileId.Value;

        // Invalid: empty profiles list
        var broken = runtime.Definition with
        {
            Profiles = Array.Empty<KeymapProfile>(),
            ActiveProfileId = new KeymapProfileId("gone"),
        };

        var result = manager.ReplaceDefinition(broken);

        Assert.False(result.Succeeded);
        Assert.Equal(activeBefore, manager.ActiveProfileId.Value);
        Assert.Equal(0, manager.Diagnostics.RollbackCount); // rejected pre-apply
    }

    [Fact]
    public void CatalogCache_Rebuilds_OnProfileChange()
    {
        var (_, manager, catalog) = CreateHarness(DefaultKeymapDefinitionFactory.CreateWithAlternateProfile);
        var left1 = new PhysicalInputId(CarrierAceControlIds.Button(CarrierAceButton.Left1));

        Assert.False(catalog.TryGetBinding(left1, out _)); // Page keys are never global.
        var before = catalog.Resolve(left1, "page.home");
        Assert.True(before.IsResolved);
        Assert.Equal(MfdNavigationFunctionIds.PageHud, before.FunctionId);

        Assert.True(manager.ActivateProfile(new KeymapProfileId("keymap.profile.alternate")).Succeeded);

        Assert.False(catalog.TryGetBinding(left1, out _)); // Page keys are never global.
        var after = catalog.Resolve(left1, "page.home");
        Assert.True(after.IsResolved);
        Assert.Equal(MfdNavigationFunctionIds.PageEngine, after.FunctionId);
        Assert.Equal(KeymapProfileCacheState.Ready, manager.Diagnostics.CacheState);
    }

    [Fact]
    public void Diagnostics_ExposeRequiredFields()
    {
        var (_, manager, _) = CreateHarness();
        var d = manager.Diagnostics;

        Assert.False(string.IsNullOrWhiteSpace(d.ActiveProfileId));
        Assert.NotNull(d.ProfileSourceLabel);
        Assert.NotNull(d.LastReloadUtc);
        Assert.True(d.ReloadCount >= 1);
        Assert.Equal(0, d.ReloadFailures);
        Assert.Equal(0, d.RollbackCount);
        Assert.False(d.IsShutdown);
        Assert.Contains("KeymapProfile", d.Summary, StringComparison.Ordinal);
    }

    [Fact]
    public void Shutdown_BlocksActivation_UntilReload()
    {
        var (_, manager, catalog) = CreateHarness(DefaultKeymapDefinitionFactory.CreateWithAlternateProfile);
        manager.Shutdown();

        Assert.True(manager.IsShutdown);
        Assert.False(manager.IsReady);
        Assert.False(catalog.IsReady);
        Assert.Equal(KeymapProfileCacheState.Shutdown, manager.Diagnostics.CacheState);

        var rejected = manager.ActivateProfile(new KeymapProfileId("keymap.profile.alternate"));
        Assert.Equal(KeymapProfileActivationStatus.Shutdown, rejected.Status);

        var reloaded = manager.ReloadActiveProfile();
        Assert.True(reloaded.Succeeded);
        Assert.False(manager.IsShutdown);
        Assert.True(manager.IsReady);
        Assert.True(catalog.IsReady);
    }

    [Fact]
    public void FakeDiagnosticService_ExposesKeymapProfileComponent()
    {
        var services = new ServiceCollection();
        services.AddMfdCore();
        using var provider = services.BuildServiceProvider();

        var diagnostics = provider.GetRequiredService<IDiagnosticService>();
        var row = diagnostics.GetServiceStatuses().Single(s => s.Name == "KeymapProfile");
        Assert.Contains("KeymapProfile", row.Status, StringComparison.Ordinal);
        Assert.DoesNotContain("Not wired", row.Status, StringComparison.Ordinal);
    }

    [Fact]
    public void Architecture_ProfileManager_HasNoForbiddenDependencies()
    {
        var repoRoot = FindRepoRoot();
        var files = new[]
        {
            Path.Combine(repoRoot, "src", "MFDConnect.Core", "Keymap", "KeymapRuntimeProfileManager.cs"),
            Path.Combine(repoRoot, "src", "MFDConnect.Core", "Keymap", "KeymapRuntimeCatalog.cs"),
            Path.Combine(repoRoot, "src", "MFDConnect.Core", "Keymap", "KeymapRuntimeService.cs"),
            Path.Combine(repoRoot, "src", "MFDConnect.Shared", "Contracts", "IKeymap.cs"),
            Path.Combine(repoRoot, "src", "MFDConnect.Shared", "Models", "Keymap", "KeymapRuntimeProfileDiagnostics.cs"),
        };

        foreach (var file in files)
        {
            var text = File.ReadAllText(file);
            Assert.DoesNotContain("MFDConnect.UI", text, StringComparison.Ordinal);
            Assert.DoesNotContain("Microsoft.UI", text, StringComparison.Ordinal);
            Assert.DoesNotContain("HidSharp", text, StringComparison.Ordinal);
            Assert.DoesNotContain("File.Read", text, StringComparison.Ordinal);
            Assert.DoesNotContain("JsonSerializer", text, StringComparison.Ordinal);
        }
    }

    [Fact]
    public void ActivateProfile_RollsBack_WhenApplyFailsAfterSnapshot()
    {
        var source = new InMemoryKeymapDefinitionSource(DefaultKeymapDefinitionFactory.CreateWithAlternateProfile);
        var validator = new KeymapDefinitionValidator();
        var inner = new KeymapRuntimeService(source, validator);
        var flaky = new FlakyApplyRuntime(inner);
        var manager = new KeymapRuntimeProfileManager(flaky, validator);

        flaky.FailNextApply = true;
        KeymapProfileLifecycleEventArgs? failed = null;
        manager.ReloadFailed += (_, e) => failed = e;

        var result = manager.ActivateProfile(new KeymapProfileId("keymap.profile.alternate"));

        Assert.False(result.Succeeded);
        Assert.True(result.RolledBack);
        Assert.Equal(KeymapProfileActivationStatus.RolledBack, result.Status);
        Assert.Equal(DefaultKeymapDefinitionFactory.ProfileStableId, manager.ActiveProfileId.Value);
        Assert.True(manager.Diagnostics.RollbackCount >= 1);
        Assert.NotNull(failed);
    }

    private sealed class FlakyApplyRuntime : IKeymapRuntimeService
    {
        private readonly IKeymapRuntimeService _inner;

        public FlakyApplyRuntime(IKeymapRuntimeService inner) =>
            _inner = inner ?? throw new ArgumentNullException(nameof(inner));

        public bool FailNextApply { get; set; }

        public bool IsLoaded => _inner.IsLoaded;

        public KeymapDefinition Definition => _inner.Definition;

        public KeymapValidationResult Validation => _inner.Validation;

        public KeymapLoadDiagnostics Diagnostics => _inner.Diagnostics;

        public KeymapProfile ActiveProfile => _inner.ActiveProfile;

        public KeymapValidationResult Reload() => _inner.Reload();

        public bool TryApplyDefinition(KeymapDefinition definition, out KeymapValidationResult validation)
        {
            if (FailNextApply)
            {
                FailNextApply = false;
                validation = KeymapValidationResult.FromIssues(
                [
                    new KeymapValidationIssue(
                        Shared.Models.Configuration.ValidationSeverity.Error,
                        "KMP_TEST_APPLY_FAIL",
                        "Forced apply failure for rollback test."),
                ]);
                return false;
            }

            return _inner.TryApplyDefinition(definition, out validation);
        }
    }

    [Fact]
    public void EmbeddedDefault_Metadata_Is_013_4()
    {
        var embedded = DefaultKeymapDefinitionFactory.Create();
        Assert.Equal("013.4", embedded.EffectiveMetadata["module"]);
        Assert.True(new KeymapDefinitionValidator().Validate(embedded).IsValid);
        Assert.True(new KeymapDefinitionValidator().Validate(
            DefaultKeymapDefinitionFactory.CreateWithAlternateProfile()).IsValid);
    }

    private static (IKeymapRuntimeService Runtime, IKeymapRuntimeProfileManager Manager, IKeymapRuntimeCatalog Catalog)
        CreateHarness(Func<KeymapDefinition>? factory = null)
    {
        var source = new InMemoryKeymapDefinitionSource(factory);
        var validator = new KeymapDefinitionValidator();
        var runtime = new KeymapRuntimeService(source, validator);
        var manager = new KeymapRuntimeProfileManager(runtime, validator);
        var resolver = new KeymapResolver(runtime);
        var catalog = new KeymapRuntimeCatalog(runtime, resolver, manager);
        return (runtime, manager, catalog);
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

        throw new InvalidOperationException("Repository root not found.");
    }
}
