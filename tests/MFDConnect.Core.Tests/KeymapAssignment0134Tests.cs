using MFDConnect.Core.DependencyInjection;
using MFDConnect.Core.Fakes;
using MFDConnect.Core.Hardware;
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

/// <summary>013.4 — Function → physical assignment engine (learn-by-press · conflicts · persistence).</summary>
public sealed class KeymapAssignment0134Tests
{
    [Fact]
    public void ProductInfo_Is_0_13_5()
    {
        Assert.Equal("1.0.0", ProductInfo.Version);
    }

    [Fact]
    public void AddMfdCore_RegistersAssignmentService()
    {
        var services = new ServiceCollection();
        services.AddMfdCore();
        Assert.Contains(services, d => d.ServiceType == typeof(IKeymapAssignmentService));
        using var provider = services.BuildServiceProvider();
        var assignment = provider.GetRequiredService<IKeymapAssignmentService>();
        Assert.False(assignment.IsSessionActive);
        Assert.Equal(KeymapAssignmentCandidateStatus.None, assignment.Diagnostics.CandidateStatus);
    }

    [Fact]
    public void Diagnostics_KeymapAssignment_IsWired()
    {
        var services = new ServiceCollection();
        services.AddMfdCore();
        using var provider = services.BuildServiceProvider();
        var diagnostics = provider.GetRequiredService<IDiagnosticService>();
        var row = diagnostics.GetServiceStatuses().Single(s => s.Name == "KeymapAssignment");
        Assert.Contains("KeymapAssignment", row.Status, StringComparison.Ordinal);
        Assert.DoesNotContain("Not wired", row.Status, StringComparison.Ordinal);
    }

    [Fact]
    public void Api_IsOriented_FunctionToPhysical_NotInverse()
    {
        var type = typeof(IKeymapAssignmentService);
        Assert.NotNull(type.GetMethod(nameof(IKeymapAssignmentService.AssignFunctionToPhysicalInputAsync)));
        Assert.Null(type.GetMethod("AssignPhysicalInputToFunctionAsync"));
        Assert.Null(type.GetMethod("AssignPhysicalInputToFunction"));
        Assert.NotNull(type.GetMethod(nameof(IKeymapAssignmentService.BeginAssignment)));
    }

    [Fact]
    public void BeginAssignment_RequiresFunctionBeforeCapture()
    {
        using var harness = CreateHarness();
        var rejected = harness.Assignment.BeginAssignment(" ");
        Assert.Equal(KeymapAssignmentStatus.Rejected, rejected.Status);

        var started = harness.Assignment.BeginAssignment(MfdNavigationFunctionIds.PageFuel);
        Assert.Equal(KeymapAssignmentStatus.WaitingForInput, started.Status);
        Assert.True(harness.Assignment.IsSessionActive);
        Assert.Equal(MfdNavigationFunctionIds.PageFuel, harness.Assignment.Diagnostics.SelectedFunctionId);
        Assert.Null(harness.Assignment.Diagnostics.CapturedPhysicalInputId);
    }

    [Fact]
    public async Task AssignFunctionToPhysicalInput_Persists_AndReloadsRuntime()
    {
        using var harness = CreateHarness();
        var target = new PhysicalInputId(CarrierAceControlIds.Button(CarrierAceButton.Day));

        var result = await harness.Assignment.AssignFunctionToPhysicalInputAsync(
            MfdNavigationFunctionIds.PageFuel,
            target);

        Assert.True(result.Succeeded);
        Assert.True(result.UserProfileMaterialized);
        Assert.Equal(KeymapAssignmentService.UserProfileStableId, harness.Runtime.Definition.ActiveProfileId.Value);
        Assert.Equal(KeymapDefinitionStoreSaveStatus.Succeeded, result.SaveStatus);
        Assert.Equal(KeymapAssignmentPersistenceStatus.Succeeded, result.ReloadStatus);

        var resolved = harness.Catalog.Resolve(target);
        Assert.True(resolved.IsResolved);
        Assert.Equal(MfdNavigationFunctionIds.PageFuel, resolved.FunctionId);

        // Embedded factory untouched.
        var embedded = DefaultKeymapDefinitionFactory.Create();
        Assert.Equal(DefaultKeymapDefinitionFactory.ProfileStableId, embedded.ActiveProfileId.Value);
        Assert.DoesNotContain(
            embedded.RequireActiveProfile().Bindings,
            b => b.PhysicalInputId.Equals(target)
                 && b.FunctionId == MfdNavigationFunctionIds.PageFuel);
    }

    [Fact]
    public async Task AssignFunctionToPhysicalInput_SurvivesRestart()
    {
        using var dir = TempDir.Create();
        var path = Path.Combine(dir.Path, KeymapDefinitionPaths.FileName);

        PhysicalInputId target;
        using (var harness = CreateHarness(path))
        {
            target = new PhysicalInputId(CarrierAceControlIds.Button(CarrierAceButton.Ngt));
            var result = await harness.Assignment.AssignFunctionToPhysicalInputAsync(
                MfdNavigationFunctionIds.PageChecklist,
                target);
            Assert.True(result.Succeeded);
        }

        using (var harness2 = CreateHarness(path))
        {
            var resolved = harness2.Catalog.Resolve(target);
            Assert.True(resolved.IsResolved);
            Assert.Equal(MfdNavigationFunctionIds.PageChecklist, resolved.FunctionId);
            Assert.Equal(KeymapAssignmentService.UserProfileStableId, harness2.Runtime.Definition.ActiveProfileId.Value);
        }
    }

    [Fact]
    public async Task Session_Begin_Capture_Confirm_Commit()
    {
        using var harness = CreateHarness();
        KeymapAssignmentEventArgs? started = null;
        KeymapAssignmentEventArgs? captured = null;
        KeymapAssignmentEventArgs? ready = null;
        KeymapAssignmentEventArgs? committed = null;
        harness.Assignment.AssignmentStarted += (_, e) => started = e;
        harness.Assignment.InputCaptured += (_, e) => captured = e;
        harness.Assignment.CandidateReady += (_, e) => ready = e;
        harness.Assignment.AssignmentCommitted += (_, e) => committed = e;

        var begin = harness.Assignment.BeginAssignment(MfdNavigationFunctionIds.PageWeather);
        Assert.Equal(KeymapAssignmentStatus.WaitingForInput, begin.Status);
        Assert.NotNull(started);

        var physical = new PhysicalInputId(CarrierAceControlIds.Button(CarrierAceButton.GainUp));
        var capture = harness.Assignment.CapturePhysicalInput(physical);
        Assert.Equal(KeymapAssignmentStatus.CandidateReady, capture.Status);
        Assert.NotNull(captured);
        Assert.NotNull(ready);
        Assert.NotNull(capture.Candidate);

        var confirm = await harness.Assignment.ConfirmAssignmentAsync();
        Assert.True(confirm.Succeeded);
        Assert.NotNull(committed);
        Assert.False(harness.Assignment.IsSessionActive);
        Assert.Equal(MfdNavigationFunctionIds.PageWeather, harness.Catalog.Resolve(physical).FunctionId);
    }

    [Fact]
    public void Session_Cancel_IncrementsCancelCount()
    {
        using var harness = CreateHarness();
        KeymapAssignmentEventArgs? cancelled = null;
        harness.Assignment.AssignmentCancelled += (_, e) => cancelled = e;

        harness.Assignment.BeginAssignment(MfdNavigationFunctionIds.PageMap);
        var cancel = harness.Assignment.CancelAssignment("user abort");
        Assert.Equal(KeymapAssignmentStatus.Cancelled, cancel.Status);
        Assert.NotNull(cancelled);
        Assert.Equal(1, harness.Assignment.Diagnostics.CancelCount);
        Assert.False(harness.Assignment.IsSessionActive);
    }

    [Fact]
    public async Task Session_Timeout_RaisesTimedOut()
    {
        using var harness = CreateHarness();
        var timedOut = new TaskCompletionSource<KeymapAssignmentEventArgs>(TaskCreationOptions.RunContinuationsAsynchronously);
        harness.Assignment.AssignmentTimedOut += (_, e) => timedOut.TrySetResult(e);

        harness.Assignment.BeginAssignment(
            MfdNavigationFunctionIds.PageHsi,
            timeout: TimeSpan.FromMilliseconds(50));

        var evt = await timedOut.Task.WaitAsync(TimeSpan.FromSeconds(5));
        Assert.Equal(KeymapAssignmentEventKind.AssignmentTimedOut, evt.Kind);
        Assert.Equal(1, harness.Assignment.Diagnostics.TimeoutCount);
        Assert.False(harness.Assignment.IsSessionActive);
    }

    [Fact]
    public void Session_Concurrent_IsRejected()
    {
        using var harness = CreateHarness();
        harness.Assignment.BeginAssignment(MfdNavigationFunctionIds.Home);
        var busy = harness.Assignment.BeginAssignment(MfdNavigationFunctionIds.Back);
        Assert.Equal(KeymapAssignmentStatus.SessionBusy, busy.Status);

        var replaced = harness.Assignment.BeginAssignment(
            MfdNavigationFunctionIds.Back,
            replaceExistingSession: true);
        Assert.Equal(KeymapAssignmentStatus.WaitingForInput, replaced.Status);
        Assert.Equal(MfdNavigationFunctionIds.Back, harness.Assignment.Diagnostics.SelectedFunctionId);
    }

    [Fact]
    public async Task Conflict_PhysicalInUse_IsReplaceable()
    {
        using var harness = CreateHarness();
        var home = new PhysicalInputId(CarrierAceControlIds.Button(CarrierAceButton.Top1));
        var result = await harness.Assignment.AssignFunctionToPhysicalInputAsync(
            MfdNavigationFunctionIds.PageFuel,
            home,
            strategy: KeymapAssignmentReplaceStrategy.ReplaceExistingBinding);

        Assert.True(result.Succeeded);
        Assert.Contains(result.EffectiveConflicts, c => c.Code == "KMP_ASSIGN_PHYSICAL_IN_USE");
        Assert.Contains(
            result.EffectiveConflicts,
            c => c.Severity == KeymapAssignmentConflictSeverity.Replaceable);
        Assert.Equal(MfdNavigationFunctionIds.PageFuel, harness.Catalog.Resolve(home).FunctionId);
    }

    [Fact]
    public async Task Conflict_FunctionAlreadyBound_IsWarning_AllowMultipleKeepsBoth()
    {
        using var harness = CreateHarness();
        var home = new PhysicalInputId(CarrierAceControlIds.Button(CarrierAceButton.Top1));
        var day = new PhysicalInputId(CarrierAceControlIds.Button(CarrierAceButton.Day));

        // Move Home onto DAY while keeping Top1 unbound of Home via AllowMultiple on a second assign...
        // First assign Home → Day with MoveFunction (removes Top1 Home).
        var move = await harness.Assignment.AssignFunctionToPhysicalInputAsync(
            MfdNavigationFunctionIds.Home,
            day,
            strategy: KeymapAssignmentReplaceStrategy.MoveFunction);
        Assert.True(move.Succeeded);

        // Re-bind Home on Top1 again — warning that function exists on Day if we use AllowMultiple
        // after assigning a different function first... Use PageFuel on Top1 then try Home on GainUp
        // while Home stays on Day.
        var gain = new PhysicalInputId(CarrierAceControlIds.Button(CarrierAceButton.GainUp));
        var second = await harness.Assignment.AssignFunctionToPhysicalInputAsync(
            MfdNavigationFunctionIds.Home,
            gain,
            strategy: KeymapAssignmentReplaceStrategy.AllowMultiple);

        Assert.True(second.Succeeded);
        Assert.Contains(second.EffectiveConflicts, c => c.Code == "KMP_ASSIGN_FUNCTION_ALREADY_BOUND");
        Assert.Equal(MfdNavigationFunctionIds.Home, harness.Catalog.Resolve(day).FunctionId);
        Assert.Equal(MfdNavigationFunctionIds.Home, harness.Catalog.Resolve(gain).FunctionId);
    }

    [Fact]
    public async Task Conflict_RejectStrategy_RefusesReplaceable()
    {
        using var harness = CreateHarness();
        var home = new PhysicalInputId(CarrierAceControlIds.Button(CarrierAceButton.Top1));
        var result = await harness.Assignment.AssignFunctionToPhysicalInputAsync(
            MfdNavigationFunctionIds.PageFuel,
            home,
            strategy: KeymapAssignmentReplaceStrategy.Reject);

        Assert.Equal(KeymapAssignmentStatus.Rejected, result.Status);
        Assert.Equal(MfdNavigationFunctionIds.Home, harness.Catalog.Resolve(home).FunctionId);
    }

    [Fact]
    public async Task Conflict_InputKindIncompatible_IsBlocking()
    {
        using var harness = CreateHarness();
        var axis = new PhysicalInputId(CarrierAceControlIds.UnknownSliderField);
        var result = await harness.Assignment.AssignFunctionToPhysicalInputAsync(
            MfdNavigationFunctionIds.PageFuel,
            axis);

        Assert.Equal(KeymapAssignmentStatus.Rejected, result.Status);
        Assert.Contains(result.EffectiveConflicts, c => c.Code == "KMP_ASSIGN_INPUT_KIND_INCOMPATIBLE");
        Assert.Contains(
            result.EffectiveConflicts,
            c => c.Severity == KeymapAssignmentConflictSeverity.Blocking);
    }

    [Fact]
    public async Task Conflict_AxisCompatible_Succeeds()
    {
        using var harness = CreateHarness();
        var axis = new PhysicalInputId(CarrierAceControlIds.UnknownSliderField);
        var result = await harness.Assignment.AssignFunctionToPhysicalInputAsync(
            MfdNavigationFunctionIds.AxisBrightness,
            axis);

        Assert.True(result.Succeeded);
        Assert.Equal(MfdNavigationFunctionIds.AxisBrightness, harness.Catalog.Resolve(axis).FunctionId);
    }

    [Fact]
    public async Task Conflict_ContextInvalid_IsBlocking()
    {
        using var harness = CreateHarness();
        var day = new PhysicalInputId(CarrierAceControlIds.Button(CarrierAceButton.Day));
        var result = await harness.Assignment.AssignFunctionToPhysicalInputAsync(
            MfdNavigationFunctionIds.PageFuel,
            day,
            context: new KeymapBindingContext(PageId: null, SubPageId: "x"));

        Assert.Equal(KeymapAssignmentStatus.Rejected, result.Status);
        Assert.Contains(result.EffectiveConflicts, c => c.Code == "KMP_ASSIGN_CONTEXT_INVALID");
    }

    [Fact]
    public async Task Conflict_ReservedBinding_IsBlocking()
    {
        using var harness = CreateHarness();
        var day = new PhysicalInputId(CarrierAceControlIds.Button(CarrierAceButton.Day));
        var reserved = new KeymapBinding(
            Id: new KeymapBindingId("reserved-day"),
            PhysicalInputId: day,
            InputKind: PhysicalInputKind.MainButton,
            FunctionId: MfdNavigationFunctionIds.PageHud,
            Context: KeymapBindingContext.Global,
            Origin: KeymapBindingOrigin.Default,
            Parameters: new Dictionary<string, string> { ["reserved"] = "true" });

        var profile = harness.Runtime.ActiveProfile;
        // DAY now has a dedicated default binding. Replace the fixture's binding
        // instead of introducing a duplicate and failing before the conflict test.
        var bindings = profile.Bindings.Where(b => b.PhysicalInputId != day).Append(reserved).ToList();
        var definition = harness.Runtime.Definition with
        {
            Profiles =
            [
                profile with { Bindings = bindings },
            ],
        };
        Assert.True(harness.Profiles.ReplaceDefinition(definition).Succeeded);

        var result = await harness.Assignment.AssignFunctionToPhysicalInputAsync(
            MfdNavigationFunctionIds.PageFuel,
            day);

        Assert.Equal(KeymapAssignmentStatus.Rejected, result.Status);
        Assert.Contains(result.EffectiveConflicts, c => c.Code == "KMP_ASSIGN_BINDING_RESERVED");
    }

    [Fact]
    public async Task LearnByPress_BusCapture_Button_ConsumesAndDisarmsBridge()
    {
        using var harness = CreateHarness();
        harness.Bridge.Arm();
        Assert.True(harness.Bridge.IsArmed);

        harness.Assignment.BeginAssignment(MfdNavigationFunctionIds.PageEnvironment);
        Assert.False(harness.Bridge.IsArmed);

        var physical = new PhysicalInputId(CarrierAceControlIds.Button(CarrierAceButton.SymUp));
        harness.Bus.Publish(FakeCarrierAceHidEventFactory.Press(physical, harness.DeviceId));

        Assert.Equal(KeymapAssignmentStatus.CandidateReady, harness.Assignment.Diagnostics.LastAssignmentResult);
        Assert.Equal(physical, harness.Assignment.Diagnostics.CapturedPhysicalInputId);

        // Release must not double-capture.
        harness.Bus.Publish(FakeCarrierAceHidEventFactory.Release(physical, harness.DeviceId));
        Assert.Equal(physical, harness.Assignment.ActiveSession!.CapturedPhysicalInputId);

        var confirm = await harness.Assignment.ConfirmAssignmentAsync();
        Assert.True(confirm.Succeeded);
        Assert.True(harness.Bridge.IsArmed); // restored after session
    }

    [Fact]
    public void LearnByPress_AntiDoubleCapture()
    {
        using var harness = CreateHarness();
        harness.Assignment.BeginAssignment(MfdNavigationFunctionIds.PageRadios);
        var a = new PhysicalInputId(CarrierAceControlIds.Button(CarrierAceButton.ContUp));
        var b = new PhysicalInputId(CarrierAceControlIds.Button(CarrierAceButton.ContDown));
        Assert.Equal(KeymapAssignmentStatus.CandidateReady, harness.Assignment.CapturePhysicalInput(a).Status);
        var second = harness.Assignment.CapturePhysicalInput(b);
        Assert.Equal(KeymapAssignmentStatus.Rejected, second.Status);
        Assert.Equal(a, harness.Assignment.Diagnostics.CapturedPhysicalInputId);
    }

    [Fact]
    public void LearnByPress_SwitchCompatible_Captures()
    {
        using var harness = CreateHarness();
        harness.Assignment.BeginAssignment(MfdNavigationFunctionIds.SwitchMode);
        var sw = new PhysicalInputId(CarrierAceControlIds.SideSwitch);
        harness.Bus.Publish(FakeCarrierAceHidEventFactory.Switch(SwitchLogicalPosition.Position2, harness.DeviceId));
        Assert.Equal(sw, harness.Assignment.Diagnostics.CapturedPhysicalInputId);
        Assert.False(harness.Assignment.ActiveSession!.Candidate!.HasBlockingConflicts);
    }

    [Fact]
    public void LearnByPress_AxisIncompatible_YieldsBlockingCandidate()
    {
        using var harness = CreateHarness();
        harness.Assignment.BeginAssignment(MfdNavigationFunctionIds.PageFuel);
        harness.Bus.Publish(FakeCarrierAceHidEventFactory.Axis(100, 0.2, harness.DeviceId));
        Assert.NotNull(harness.Assignment.ActiveSession?.Candidate);
        Assert.True(harness.Assignment.ActiveSession!.Candidate!.HasBlockingConflicts);
    }

    [Fact]
    public void LearnByPress_UnsubscribesAfterCancel()
    {
        using var harness = CreateHarness();
        harness.Assignment.BeginAssignment(MfdNavigationFunctionIds.PageAutopilot);
        harness.Assignment.CancelAssignment();
        harness.Bus.Publish(FakeCarrierAceHidEventFactory.Press(CarrierAceButton.Day, harness.DeviceId));
        Assert.Null(harness.Assignment.Diagnostics.CapturedPhysicalInputId);
        Assert.False(harness.Assignment.IsSessionActive);
    }

    [Fact]
    public async Task Unassign_RemovesBinding()
    {
        using var harness = CreateHarness();
        var day = new PhysicalInputId(CarrierAceControlIds.Button(CarrierAceButton.Day));
        await harness.Assignment.AssignFunctionToPhysicalInputAsync(MfdNavigationFunctionIds.PageFuel, day);
        var unassign = await harness.Assignment.UnassignFunctionFromPhysicalInputAsync(
            MfdNavigationFunctionIds.PageFuel,
            day);
        Assert.True(unassign.Succeeded);
        Assert.False(harness.Catalog.Resolve(day).IsResolved);
    }

    [Fact]
    public async Task RestoreDefaultBinding_RestoresEmbeddedMapping()
    {
        using var harness = CreateHarness();
        var home = new PhysicalInputId(CarrierAceControlIds.Button(CarrierAceButton.Top1));
        await harness.Assignment.AssignFunctionToPhysicalInputAsync(
            MfdNavigationFunctionIds.PageFuel,
            home);
        Assert.Equal(MfdNavigationFunctionIds.PageFuel, harness.Catalog.Resolve(home).FunctionId);

        var restore = await harness.Assignment.RestoreDefaultBindingAsync(home);
        Assert.True(restore.Succeeded);
        Assert.Equal(MfdNavigationFunctionIds.Home, harness.Catalog.Resolve(home).FunctionId);
    }

    [Fact]
    public async Task RestoreDefaultProfile_ResetsStore()
    {
        using var harness = CreateHarness();
        var day = new PhysicalInputId(CarrierAceControlIds.Button(CarrierAceButton.Day));
        await harness.Assignment.AssignFunctionToPhysicalInputAsync(MfdNavigationFunctionIds.PageFuel, day);
        Assert.True(harness.Store.Exists());

        var restore = await harness.Assignment.RestoreDefaultProfileAsync();
        Assert.True(restore.Succeeded);
        Assert.Equal(DefaultKeymapDefinitionFactory.ProfileStableId, harness.Runtime.Definition.ActiveProfileId.Value);
        Assert.Equal(MfdNavigationFunctionIds.DayMode, harness.Catalog.Resolve(day).FunctionId);
    }

    [Fact]
    public async Task ResetSingleFunction_RestoresDefaultSlots()
    {
        using var harness = CreateHarness();
        var home = new PhysicalInputId(CarrierAceControlIds.Button(CarrierAceButton.Top1));
        var day = new PhysicalInputId(CarrierAceControlIds.Button(CarrierAceButton.Day));
        await harness.Assignment.AssignFunctionToPhysicalInputAsync(
            MfdNavigationFunctionIds.Home,
            day,
            strategy: KeymapAssignmentReplaceStrategy.MoveFunction);

        var reset = await harness.Assignment.ResetSingleFunctionAsync(MfdNavigationFunctionIds.Home);
        Assert.True(reset.Succeeded);
        Assert.Equal(MfdNavigationFunctionIds.Home, harness.Catalog.Resolve(home).FunctionId);
    }

    [Fact]
    public async Task Rollback_WhenSaveFails()
    {
        using var harness = CreateHarness();
        harness.Persistence.FailNextSave = true;
        var day = new PhysicalInputId(CarrierAceControlIds.Button(CarrierAceButton.Day));
        var result = await harness.Assignment.AssignFunctionToPhysicalInputAsync(
            MfdNavigationFunctionIds.PageFuel,
            day);

        Assert.Equal(KeymapAssignmentStatus.Failed, result.Status);
        Assert.Equal(KeymapDefinitionStoreSaveStatus.Failed, result.SaveStatus);
        Assert.Equal(MfdNavigationFunctionIds.DayMode, harness.Catalog.Resolve(day).FunctionId);
    }

    [Fact]
    public async Task Rollback_WhenReloadFails()
    {
        using var harness = CreateHarness();
        harness.FlakyRuntime.FailNextApply = true;
        var day = new PhysicalInputId(CarrierAceControlIds.Button(CarrierAceButton.Day));
        var result = await harness.Assignment.AssignFunctionToPhysicalInputAsync(
            MfdNavigationFunctionIds.PageFuel,
            day);

        Assert.Equal(KeymapAssignmentStatus.RolledBack, result.Status);
        Assert.True(result.RolledBack);
        Assert.True(harness.Assignment.Diagnostics.RollbackTriggered);
        Assert.Equal(MfdNavigationFunctionIds.DayMode, harness.Catalog.Resolve(day).FunctionId);
    }

    [Fact]
    public void Architecture_AssignmentEngine_HasNoForbiddenDependencies()
    {
        var repoRoot = FindRepoRoot();
        var files = new[]
        {
            Path.Combine(repoRoot, "src", "MFDConnect.Core", "Keymap", "KeymapAssignmentService.cs"),
            Path.Combine(repoRoot, "src", "MFDConnect.Shared", "Contracts", "IKeymapAssignmentService.cs"),
            Path.Combine(repoRoot, "src", "MFDConnect.Shared", "Models", "Keymap", "KeymapAssignmentCandidate.cs"),
            Path.Combine(repoRoot, "src", "MFDConnect.Shared", "Models", "Keymap", "KeymapAssignmentDiagnostics.cs"),
        };

        foreach (var file in files)
        {
            var text = File.ReadAllText(file);
            Assert.DoesNotContain("MFDConnect.UI", text, StringComparison.Ordinal);
            Assert.DoesNotContain("Microsoft.UI", text, StringComparison.Ordinal);
            Assert.DoesNotContain("HidSharp", text, StringComparison.Ordinal);
            Assert.DoesNotContain("File.Write", text, StringComparison.Ordinal);
            Assert.DoesNotContain("JsonSerializer", text, StringComparison.Ordinal);
        }
    }

    [Fact]
    public void EmbeddedDefault_Metadata_Is_013_4()
    {
        var embedded = DefaultKeymapDefinitionFactory.Create();
        Assert.Equal("013.4", embedded.EffectiveMetadata["module"]);
        Assert.True(DefaultKeymapDefinitionFactory.KnownFunctionIds.Contains(MfdNavigationFunctionIds.AxisBrightness));
        Assert.True(new KeymapDefinitionValidator().Validate(embedded).IsValid);
    }

    private static AssignmentHarness CreateHarness(string? storePath = null)
    {
        var dir = storePath is null ? TempDir.Create() : null;
        var path = storePath ?? Path.Combine(dir!.Path, KeymapDefinitionPaths.FileName);
        var store = new FileKeymapDefinitionStore(path);
        var validator = new KeymapDefinitionValidator();
        var source = new StoreBackedKeymapDefinitionSource(validator, store);
        var persistenceInner = new KeymapDefinitionPersistenceService(validator, store, source);
        var persistence = new ControllablePersistence(persistenceInner);
        var innerRuntime = new KeymapRuntimeService(source, validator);
        var flakyRuntime = new FlakyApplyRuntime(innerRuntime);
        var profiles = new KeymapRuntimeProfileManager(flakyRuntime, validator);
        var resolver = new KeymapResolver(flakyRuntime);
        var catalog = new KeymapRuntimeCatalog(flakyRuntime, resolver, profiles);
        var bus = new HardwareInputBus();
        var adapter = new PhysicalInputAdapter();
        var bridge = new StubRuntimeInputBridge();
        var assignment = new KeymapAssignmentService(
            flakyRuntime,
            profiles,
            persistence,
            validator,
            adapter,
            bus,
            bridge);

        return new AssignmentHarness(dir, store, flakyRuntime, profiles, catalog, bus, bridge, assignment, persistence);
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

    private sealed class AssignmentHarness : IDisposable
    {
        private readonly TempDir? _dir;

        public AssignmentHarness(
            TempDir? dir,
            IKeymapDefinitionStore store,
            FlakyApplyRuntime runtime,
            IKeymapRuntimeProfileManager profiles,
            IKeymapRuntimeCatalog catalog,
            IHardwareInputBus bus,
            IKeymapRuntimeInputBridge bridge,
            IKeymapAssignmentService assignment,
            ControllablePersistence persistence)
        {
            _dir = dir;
            Store = store;
            FlakyRuntime = runtime;
            Runtime = runtime;
            Profiles = profiles;
            Catalog = catalog;
            Bus = bus;
            Bridge = bridge;
            Assignment = assignment;
            Persistence = persistence;
            DeviceId = FakeCarrierAceHidEventFactory.DefaultDeviceId;
        }

        public IKeymapDefinitionStore Store { get; }
        public FlakyApplyRuntime FlakyRuntime { get; }
        public IKeymapRuntimeService Runtime { get; }
        public IKeymapRuntimeProfileManager Profiles { get; }
        public IKeymapRuntimeCatalog Catalog { get; }
        public IHardwareInputBus Bus { get; }
        public IKeymapRuntimeInputBridge Bridge { get; }
        public IKeymapAssignmentService Assignment { get; }
        public ControllablePersistence Persistence { get; }
        public string DeviceId { get; }

        public void Dispose()
        {
            (Assignment as IDisposable)?.Dispose();
            _dir?.Dispose();
        }
    }

    private sealed class StubRuntimeInputBridge : IKeymapRuntimeInputBridge
    {
        public bool IsArmed { get; private set; } = true;

        public KeymapRuntimeBridgeDiagnostics Diagnostics { get; private set; } =
            KeymapRuntimeBridgeDiagnostics.Empty with { IsArmed = true };

        public event EventHandler? DiagnosticsChanged;

        public void Arm()
        {
            IsArmed = true;
            Diagnostics = Diagnostics with { IsArmed = true };
            DiagnosticsChanged?.Invoke(this, EventArgs.Empty);
        }

        public void Disarm()
        {
            IsArmed = false;
            Diagnostics = Diagnostics with { IsArmed = false };
            DiagnosticsChanged?.Invoke(this, EventArgs.Empty);
        }

        public void Handle(HardwareInputEvent inputEvent)
        {
            // Assignment tests never dispatch through the stub.
        }
    }

    private sealed class ControllablePersistence : IKeymapDefinitionPersistence
    {
        private readonly IKeymapDefinitionPersistence _inner;

        public ControllablePersistence(IKeymapDefinitionPersistence inner) =>
            _inner = inner ?? throw new ArgumentNullException(nameof(inner));

        public bool FailNextSave { get; set; }

        public KeymapLoadDiagnostics Diagnostics => _inner.Diagnostics;

        public Task<KeymapDefinitionStoreSaveResult> SaveAsync(
            KeymapDefinition definition,
            CancellationToken cancellationToken = default)
        {
            if (FailNextSave)
            {
                FailNextSave = false;
                return Task.FromResult(KeymapDefinitionStoreSaveResult.Failed("Forced save failure."));
            }

            return _inner.SaveAsync(definition, cancellationToken);
        }

        public Task<KeymapDefinitionStoreResetResult> ResetAsync(CancellationToken cancellationToken = default) =>
            _inner.ResetAsync(cancellationToken);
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

    private sealed class TempDir : IDisposable
    {
        private TempDir(string path) => Path = path;

        public string Path { get; }

        public static TempDir Create()
        {
            var path = System.IO.Path.Combine(
                System.IO.Path.GetTempPath(),
                "mfdconnect-keymap-0134-" + Guid.NewGuid().ToString("N"));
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
