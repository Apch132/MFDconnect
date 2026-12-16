using System.Text.Json;
using MFDConnect.Core.DependencyInjection;
using MFDConnect.Core.Keymap;
using MFDConnect.Shared;
using MFDConnect.Shared.Contracts;
using MFDConnect.Shared.Models.Hardware;
using MFDConnect.Shared.Models.Keymap;
using MFDConnect.Shared.Models.Mfd;
using Microsoft.Extensions.DependencyInjection;

namespace MFDConnect.Core.Tests;

/// <summary>013.0 — Keymap Builder V1 architecture foundation.</summary>
public sealed class KeymapArchitecture0130Tests
{
    [Fact]
    public void ProductInfo_Is_0_13_0()
    {
        Assert.Equal("1.0.0", ProductInfo.Version);
    }

    [Fact]
    public void DefaultDefinition_Validates_Clean()
    {
        var definition = DefaultKeymapDefinitionFactory.Create();
        var result = new KeymapDefinitionValidator().Validate(definition);

        Assert.True(result.IsValid, string.Join("; ", result.Issues.Select(i => $"{i.Code}:{i.Message}")));
        Assert.Equal(0, result.ErrorCount);
        Assert.Equal(DefaultKeymapDefinitionFactory.DefinitionStableId, definition.Id.Value);
        Assert.Equal(DefaultKeymapDefinitionFactory.ProfileStableId, definition.ActiveProfileId.Value);
        Assert.Equal(KeymapDefinition.CurrentSchemaVersion, definition.SchemaVersion);
    }

    [Fact]
    public void PhysicalInputIds_AreStable_IndependentOfHidOrderAndUiLabels()
    {
        var catalog = CarrierAcePhysicalInputCatalog.Create();
        Assert.Equal(44 + 3 + 1 + 1, catalog.Count); // 44 buttons + BRT×3 + switch + axis

        var top1 = new PhysicalInputId(CarrierAceControlIds.Button(CarrierAceButton.Top1));
        Assert.Equal("carrierace.button.top1", top1.Value);
        Assert.True(CarrierAcePhysicalInputCatalog.TryGet(top1, out var descriptor));
        Assert.Equal(PhysicalInputKind.OsbTop, descriptor.Kind);
        Assert.Equal(1, descriptor.BezelIndex);

        // Equality ignores case — persistence / HID casing must not break identity.
        Assert.Equal(top1, new PhysicalInputId("CARRIERACE.BUTTON.TOP1"));

        // IDs must not look like UI labels or commercial names.
        Assert.DoesNotContain(catalog, d => d.Id.Value.Contains(' ', StringComparison.Ordinal));
        Assert.DoesNotContain(catalog, d => d.Id.Value.Contains("WinWing", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void PhysicalInputId_SerializesAndRoundTrips()
    {
        var id = new PhysicalInputId(CarrierAceControlIds.SideSwitch);
        var json = JsonSerializer.Serialize(id);
        var restored = JsonSerializer.Deserialize<PhysicalInputId>(json);
        Assert.Equal(id, restored);
        Assert.Equal(CarrierAceControlIds.SideSwitch, restored.Value);
    }

    [Fact]
    public void KeymapBinding_SerializesAndRoundTrips()
    {
        var binding = new KeymapBinding(
            Id: new KeymapBindingId("bind.roundtrip"),
            PhysicalInputId: new PhysicalInputId(CarrierAceControlIds.Button(CarrierAceButton.Left1)),
            InputKind: PhysicalInputKind.OsbLeft,
            FunctionId: MfdNavigationFunctionIds.PageHud,
            Context: KeymapBindingContext.Global,
            Priority: 2,
            Origin: KeymapBindingOrigin.UserProfile);

        var json = JsonSerializer.Serialize(binding);
        var restored = JsonSerializer.Deserialize<KeymapBinding>(json);
        Assert.NotNull(restored);
        Assert.Equal(binding.Id, restored!.Id);
        Assert.Equal(binding.PhysicalInputId, restored.PhysicalInputId);
        Assert.Equal(binding.FunctionId, restored.FunctionId);
        Assert.Equal(binding.Priority, restored.Priority);
        Assert.Equal(KeymapBindingOrigin.UserProfile, restored.Origin);
    }

    [Fact]
    public void Validator_Detects_DuplicatePhysicalInputIds()
    {
        var baseDef = DefaultKeymapDefinitionFactory.Create();
        var dup = baseDef.PhysicalInputs[0];
        var broken = baseDef with
        {
            PhysicalInputs = baseDef.PhysicalInputs.Append(dup).ToArray(),
        };

        var result = new KeymapDefinitionValidator().Validate(broken);
        Assert.False(result.IsValid);
        Assert.Contains(result.Issues, i => i.Code == "KMP_PHYSICAL_ID_DUP");
    }

    [Fact]
    public void Validator_Detects_DuplicateBindings_InSameContext()
    {
        var baseDef = DefaultKeymapDefinitionFactory.Create();
        var profile = baseDef.RequireActiveProfile();
        var first = profile.Bindings[0];
        var dup = first with { Id = new KeymapBindingId("keymap-dup") };
        var brokenProfile = profile with { Bindings = profile.Bindings.Append(dup).ToArray() };
        var broken = baseDef with { Profiles = [brokenProfile] };

        var result = new KeymapDefinitionValidator().Validate(broken);
        Assert.False(result.IsValid);
        Assert.Contains(result.Issues, i => i.Code == "KMP_BINDING_DUP");
    }

    [Fact]
    public void Validator_Detects_UnknownFunctionId()
    {
        var baseDef = DefaultKeymapDefinitionFactory.Create();
        var profile = baseDef.RequireActiveProfile();
        var bad = profile.Bindings[0] with { FunctionId = "mfd.page.does-not-exist" };
        var brokenProfile = profile with
        {
            Bindings = profile.Bindings.Select((b, i) => i == 0 ? bad : b).ToArray(),
        };
        var broken = baseDef with { Profiles = [brokenProfile] };

        var result = new KeymapDefinitionValidator().Validate(broken);
        Assert.False(result.IsValid);
        Assert.Contains(result.Issues, i => i.Code == "KMP_FUNCTION_UNKNOWN");
    }

    [Fact]
    public void Validator_Detects_InvalidPageContext()
    {
        var baseDef = DefaultKeymapDefinitionFactory.Create();
        var profile = baseDef.RequireActiveProfile();
        var bad = profile.Bindings[0] with
        {
            Context = new KeymapBindingContext(PageId: "  ", SubPageId: "sub.x"),
        };
        var brokenProfile = profile with
        {
            Bindings = profile.Bindings.Select((b, i) => i == 0 ? bad : b).ToArray(),
        };
        var broken = baseDef with { Profiles = [brokenProfile] };

        var result = new KeymapDefinitionValidator().Validate(broken);
        Assert.False(result.IsValid);
        Assert.Contains(result.Issues, i => i.Code == "KMP_CONTEXT_INVALID");
    }

    [Fact]
    public void Validator_Detects_AxisBoundToPageFunction()
    {
        var baseDef = DefaultKeymapDefinitionFactory.Create();
        var profile = baseDef.RequireActiveProfile();
        var axisId = new PhysicalInputId(CarrierAceControlIds.UnknownSliderField);
        var bad = new KeymapBinding(
            Id: new KeymapBindingId("keymap-bad-axis"),
            PhysicalInputId: axisId,
            InputKind: PhysicalInputKind.Axis,
            FunctionId: MfdNavigationFunctionIds.PageMap,
            Context: KeymapBindingContext.Global);
        var brokenProfile = profile with { Bindings = profile.Bindings.Append(bad).ToArray() };
        var broken = baseDef with { Profiles = [brokenProfile] };

        var result = new KeymapDefinitionValidator().Validate(broken);
        Assert.False(result.IsValid);
        Assert.Contains(result.Issues, i => i.Code == "KMP_INPUT_KIND_INCOMPATIBLE");
    }

    [Fact]
    public void Validator_Detects_UnsupportedSchemaVersion()
    {
        var baseDef = DefaultKeymapDefinitionFactory.Create();
        var broken = baseDef with { SchemaVersion = 99 };
        var result = new KeymapDefinitionValidator().Validate(broken);
        Assert.False(result.IsValid);
        Assert.Contains(result.Issues, i => i.Code == "KMP_SCHEMA_UNSUPPORTED");
    }

    [Fact]
    public void Validator_Detects_ProfileWithoutId()
    {
        var baseDef = DefaultKeymapDefinitionFactory.Create();
        var profile = baseDef.RequireActiveProfile() with { Id = new KeymapProfileId("") };
        var broken = baseDef with
        {
            Profiles = [profile],
            ActiveProfileId = profile.Id,
        };

        var result = new KeymapDefinitionValidator().Validate(broken);
        Assert.False(result.IsValid);
        Assert.Contains(result.Issues, i => i.Code == "KMP_PROFILE_ID_MISSING");
    }

    [Fact]
    public void Resolver_Resolves_DefaultHomeBinding()
    {
        var definition = DefaultKeymapDefinitionFactory.Create();
        var resolver = new KeymapResolver();
        var physicalId = new PhysicalInputId(CarrierAceControlIds.Button(CarrierAceButton.Top1));

        var result = resolver.Resolve(definition, physicalId, activePageId: "page.home");

        Assert.True(result.IsResolved);
        Assert.Equal(MfdNavigationFunctionIds.Home, result.FunctionId);
        Assert.Equal(KeymapBindingOrigin.Default, result.Origin);
        Assert.Equal(KeymapResolutionStatus.Resolved, result.Status);
    }

    [Fact]
    public void Resolver_ReturnsUnbound_ForUnmappedInput()
    {
        var definition = DefaultKeymapDefinitionFactory.Create();
        var resolver = new KeymapResolver();
        var physicalId = new PhysicalInputId(CarrierAceControlIds.SideSwitch);

        var result = resolver.Resolve(definition, physicalId);
        Assert.Equal(KeymapResolutionStatus.Unbound, result.Status);
        Assert.False(result.IsResolved);
    }

    [Fact]
    public void Resolver_PrefersContextualBinding_OverGlobal()
    {
        var baseDef = DefaultKeymapDefinitionFactory.Create();
        var profile = baseDef.RequireActiveProfile();
        var physicalId = new PhysicalInputId(CarrierAceControlIds.Button(CarrierAceButton.Left1));
        var contextual = new KeymapBinding(
            Id: new KeymapBindingId("keymap-contextual-left1"),
            PhysicalInputId: physicalId,
            InputKind: PhysicalInputKind.OsbLeft,
            FunctionId: MfdNavigationFunctionIds.PageMap,
            Context: new KeymapBindingContext(PageId: "page.home"),
            Priority: 10,
            Origin: KeymapBindingOrigin.UserProfile);
        var enriched = baseDef with
        {
            Profiles = [profile with { Bindings = profile.Bindings.Append(contextual).ToArray() }],
        };

        var resolver = new KeymapResolver();
        var onHome = resolver.Resolve(enriched, physicalId, activePageId: "page.home");
        var elsewhere = resolver.Resolve(enriched, physicalId, activePageId: "page.map");

        Assert.Equal(MfdNavigationFunctionIds.PageMap, onHome.FunctionId);
        Assert.False(elsewhere.IsResolved);
        Assert.Equal(KeymapResolutionStatus.Unbound, elsewhere.Status);
    }

    [Fact]
    public void Resolver_DoesNotInvokePagesOrUi()
    {
        // Contract: resolution returns FunctionId only — no page/UI types in the result model.
        var resultType = typeof(KeymapResolutionResult);
        Assert.Null(resultType.GetProperty("PageId"));
        Assert.Null(resultType.GetProperty("TargetPageId"));
        Assert.Null(resultType.GetProperty("ViewModel"));
        Assert.NotNull(resultType.GetProperty("FunctionId"));
    }

    [Fact]
    public void DefaultBindings_UseExistingBuilderFunctionIds()
    {
        var definition = DefaultKeymapDefinitionFactory.Create();
        var known = DefaultKeymapDefinitionFactory.KnownFunctionIds;
        foreach (var binding in definition.RequireActiveProfile().Bindings)
        {
            Assert.Contains(binding.FunctionId, known);
            Assert.StartsWith("mfd.", binding.FunctionId, StringComparison.OrdinalIgnoreCase);
        }
    }

    [Fact]
    public void RuntimeService_LoadsAndExposes_DefaultDefinition()
    {
        var service = CreateService();
        Assert.True(service.IsLoaded);
        Assert.True(service.Validation.IsValid);
        Assert.Equal(DefaultKeymapDefinitionFactory.ProfileStableId, service.ActiveProfile.Id.Value);
        Assert.Equal(18 + 11, service.ActiveProfile.Bindings.Count);
        Assert.Equal(KeymapValidationStatus.Valid, service.Diagnostics.ValidationStatus);
        Assert.Equal(DefaultKeymapDefinitionFactory.ProfileStableId, service.Diagnostics.ActiveProfileId);
    }

    [Fact]
    public void RuntimeCatalog_ProjectsOnlyFunctionIds()
    {
        var provider = BuildProvider();
        var catalog = provider.GetRequiredService<IKeymapRuntimeCatalog>();
        var runtime = provider.GetRequiredService<IKeymapRuntimeService>();

        Assert.True(catalog.IsReady);
        Assert.Equal(runtime.ActiveProfile.Id.Value, catalog.ActiveProfileId);
        Assert.Equal(runtime.ActiveProfile.Bindings.Count, catalog.Bindings.Count);

        var top1 = new PhysicalInputId(CarrierAceControlIds.Button(CarrierAceButton.Top1));
        Assert.True(catalog.TryGetBinding(top1, out var homeBinding));
        Assert.Equal(MfdNavigationFunctionIds.Home, homeBinding.FunctionId);

        var left1 = new PhysicalInputId(CarrierAceControlIds.Button(CarrierAceButton.Left1));
        var resolved = catalog.Resolve(left1, activePageId: "page.home");
        Assert.True(resolved.IsResolved);
        Assert.Equal(MfdNavigationFunctionIds.PageHud, resolved.FunctionId);
    }

    [Fact]
    public void AddMfdCore_RegistersKeymapSingletons()
    {
        var provider = BuildProvider();

        Assert.Same(
            provider.GetRequiredService<IKeymapRuntimeService>(),
            provider.GetRequiredService<IKeymapRuntimeService>());
        Assert.Same(
            provider.GetRequiredService<IKeymapRuntimeCatalog>(),
            provider.GetRequiredService<IKeymapRuntimeCatalog>());
        Assert.Same(
            provider.GetRequiredService<IKeymapDefinitionValidator>(),
            provider.GetRequiredService<IKeymapDefinitionValidator>());
        Assert.Same(
            provider.GetRequiredService<IKeymapResolver>(),
            provider.GetRequiredService<IKeymapResolver>());
    }

    [Fact]
    public void Keymap_HasNoForbiddenLayerDependencies_InSourceTree()
    {
        var repoRoot = FindRepoRoot();
        var keymapDir = Path.Combine(repoRoot, "src", "MFDConnect.Core", "Keymap");
        Assert.True(Directory.Exists(keymapDir));

        foreach (var file in Directory.EnumerateFiles(keymapDir, "*.cs"))
        {
            var text = File.ReadAllText(file);
            Assert.DoesNotContain("MFDConnect.UI", text, StringComparison.Ordinal);
            Assert.DoesNotContain("MFDConnect.SimConnect", text, StringComparison.Ordinal);
            Assert.DoesNotContain("MFDConnect.Hardware", text, StringComparison.Ordinal);
            Assert.DoesNotContain("Microsoft.UI", text, StringComparison.Ordinal);
            Assert.DoesNotContain("HidSharp", text, StringComparison.Ordinal);
        }

        var sharedKeymap = Path.Combine(repoRoot, "src", "MFDConnect.Shared", "Models", "Keymap");
        Assert.True(Directory.Exists(sharedKeymap));
        foreach (var file in Directory.EnumerateFiles(sharedKeymap, "*.cs"))
        {
            var text = File.ReadAllText(file);
            Assert.DoesNotContain("MFDConnect.Core", text, StringComparison.Ordinal);
            Assert.DoesNotContain("MFDConnect.UI", text, StringComparison.Ordinal);
            Assert.DoesNotContain("MFDConnect.Hardware", text, StringComparison.Ordinal);
            Assert.DoesNotContain("Microsoft.UI", text, StringComparison.Ordinal);
            Assert.DoesNotContain("HidSharp", text, StringComparison.Ordinal);
        }
    }

    private static IKeymapRuntimeService CreateService()
    {
        var source = new InMemoryKeymapDefinitionSource();
        var validator = new KeymapDefinitionValidator();
        return new KeymapRuntimeService(source, validator);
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
