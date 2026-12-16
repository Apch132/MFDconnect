using MFDConnect.Core.Fakes;
using MFDConnect.Core.Hardware;
using MFDConnect.Shared.Models.Configuration;
using MFDConnect.Shared.Models.Hardware;

namespace MFDConnect.Core.Tests;

public sealed class HardwareContractTests
{
    private readonly HardwareDeviceClassifier _classifier = new();
    private readonly HardwareTargetResolver _resolver = new();
    private readonly FunctionBindingResolver _bindings = new();

    [Fact]
    public void FakeProvider_EnumeratesSimulatedMfdWithoutInventedVidPid()
    {
        var provider = new FakeHardwareProvider();
        var devices = provider.GetDevices();

        Assert.Equal(1, provider.DeviceCount);
        Assert.Equal(1, provider.MfdCandidateCount);
        var device = Assert.Single(devices);
        Assert.Equal("mfd-sim-1", device.Id);
        Assert.Null(device.Identity.VendorId);
        Assert.Null(device.Identity.ProductId);
        Assert.Equal(HardwareClassification.PhysicalMfd, device.Classification);
        Assert.NotEqual(HardwareClassification.Confirmed, device.Classification);
    }

    [Fact]
    public void Identity_Composite_FallsBackWithoutSerial()
    {
        var withSerial = new HardwareDeviceIdentity(
            "a", @"\\?\hid#vid", 0x1234, 0x5678, "SN1", "P", "M", null, null,
            HardwareIdentityConfidence.High);
        var withoutSerial = withSerial with { SerialNumber = null, Confidence = HardwareIdentityConfidence.Medium };

        Assert.StartsWith("vidpid-serial:", withSerial.PersistenceKey, StringComparison.Ordinal);
        Assert.StartsWith("path:", withoutSerial.PersistenceKey, StringComparison.Ordinal);
    }

    [Fact]
    public void Classifier_NeverEmitsConfirmed_WithoutMeasuredProof()
    {
        var device = FakeHardwareProvider.CreateSimulatedMfd("x", "WINCTRL CarrierAce MFD C", serial: "ABC");
        var result = _classifier.Classify(device);

        Assert.Equal(HardwareClassification.PhysicalMfd, result.Classification);
        Assert.True(result.IsMfdCandidate);
        Assert.NotEqual(HardwareClassification.Confirmed, result.Classification);
        Assert.Null(device.Identity.VendorId);
        Assert.Null(device.Identity.ProductId);
    }

    [Fact]
    public void Classifier_WinWingNameAlone_IsSimulationPeripheral_NotMfd()
    {
        var draft = FakeHardwareProvider.CreateGenericHid("ww", "WinWing MFD Panel") with
        {
            Name = "WinWing MFD Panel",
            Manufacturer = "WinWing",
            Identity = FakeHardwareProvider.CreateGenericHid("ww", "WinWing MFD Panel").Identity with
            {
                ProductName = "WinWing MFD Panel",
                Manufacturer = "WinWing",
            },
        };
        var result = _classifier.Classify(draft);

        Assert.Equal(HardwareClassification.SimulationPeripheral, result.Classification);
        Assert.False(result.IsMfdCandidate);
    }

    [Fact]
    public void Classifier_IrrelevantHid_IsNotCandidate()
    {
        var device = FakeHardwareProvider.CreateGenericHid("g1", "Random Pad");
        var result = _classifier.Classify(device);

        Assert.Equal(HardwareClassification.IrrelevantHid, result.Classification);
        Assert.False(result.IsMfdCandidate);
    }

    [Fact]
    public void Capabilities_TargetProfile_MatchesKnownPhysicalCounts()
    {
        var caps = HardwareCapabilities.TargetProfile;

        Assert.Equal(WinWingMfdHardwareExpectations.ButtonCount, caps.ButtonCount);
        Assert.Equal(WinWingMfdHardwareExpectations.AxisCount, caps.AxisCount);
        Assert.Equal(WinWingMfdHardwareExpectations.ThreePositionSwitchCount, caps.ThreePositionSwitchCount);
        Assert.Equal(HardwareCapabilityKnowledge.Partial, caps.Knowledge);
    }

    [Fact]
    public void Capabilities_Divergence_IsSignaled()
    {
        var divergent = HardwareCapabilities.TargetProfile with
        {
            ButtonCount = 10,
            Knowledge = HardwareCapabilityKnowledge.Divergent,
            Notes = ["button-count-mismatch"],
        };

        Assert.Equal(HardwareCapabilityKnowledge.Divergent, divergent.Knowledge);
        Assert.NotEqual(WinWingMfdHardwareExpectations.ButtonCount, divergent.ButtonCount);
    }

    [Fact]
    public void Resolver_PersistedIdentity_Wins()
    {
        var devices = FakeHardwareProvider.BuildDefault();
        var target = new HardwareTargetConfiguration(
            HardwareTargetId.CreateNew(),
            "Saved MFD",
            "MFD",
            AssociationMode.Automatic,
            "mfd-sim-1");

        var resolved = _resolver.Resolve(target, devices, [target]);

        Assert.True(resolved.IsResolved);
        Assert.Equal(HardwareResolutionMethod.PersistedIdentity, resolved.Method);
        Assert.Equal("mfd-sim-1", resolved.ObservedDevice!.Id);
    }

    [Fact]
    public void Resolver_ManualAssociation_UsesPersistedId()
    {
        var devices = FakeHardwareProvider.BuildDefault();
        var target = new HardwareTargetConfiguration(
            HardwareTargetId.CreateNew(),
            "Manual",
            "MFD",
            AssociationMode.Manual,
            "mfd-sim-1");

        var resolved = _resolver.Resolve(target, devices, [target]);

        Assert.True(resolved.IsResolved);
        Assert.Equal(HardwareResolutionMethod.ManualAssociation, resolved.Method);
    }

    [Fact]
    public void Resolver_AmbiguousPhysicalMfd_IsUnresolved()
    {
        var devices = new[]
        {
            FakeHardwareProvider.CreateSimulatedMfd("mfd-a", "WINCTRL CarrierAce MFD C A", null),
            FakeHardwareProvider.CreateSimulatedMfd("mfd-b", "WINCTRL CarrierAce MFD C B", null),
        };
        var target = new HardwareTargetConfiguration(
            HardwareTargetId.CreateNew(),
            "Auto",
            "MFD",
            AssociationMode.Automatic,
            ExternalId: null);

        var resolved = _resolver.Resolve(target, devices, [target]);

        Assert.False(resolved.IsResolved);
        Assert.Equal(HardwareResolutionMethod.Unresolved, resolved.Method);
        Assert.Contains(resolved.Warnings, w => w.Contains("Multiple physical MFD", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void Resolver_DuplicateAssignment_IsRejected()
    {
        var devices = FakeHardwareProvider.BuildDefault();
        var a = new HardwareTargetConfiguration(
            HardwareTargetId.CreateNew(), "A", "MFD", AssociationMode.Automatic, "mfd-sim-1");
        var b = new HardwareTargetConfiguration(
            HardwareTargetId.CreateNew(), "B", "MFD", AssociationMode.Automatic, "mfd-sim-1");
        var stub = new LauncherConfiguration(
            ConfigurationId.CreateNew(),
            LauncherConfiguration.CurrentSchemaVersion,
            "test",
            UxProfileId.CreateNew(),
            [],
            [],
            [],
            [a, b],
            []);

        var results = _resolver.ResolveAll(stub, devices);

        Assert.All(results, r => Assert.False(r.IsResolved));
        Assert.Contains(results, r => r.Warnings.Any(w => w.Contains("same hardware", StringComparison.OrdinalIgnoreCase)));
    }

    [Fact]
    public void UniqueProbable_ResolvesAutomatically()
    {
        var devices = FakeHardwareProvider.BuildDefault();
        var target = new HardwareTargetConfiguration(
            HardwareTargetId.CreateNew(),
            "Auto",
            "MFD",
            AssociationMode.Automatic,
            ExternalId: null);

        var resolved = _resolver.Resolve(target, devices, [target]);

        Assert.True(resolved.IsResolved);
        Assert.Equal(HardwareResolutionMethod.UniqueProbable, resolved.Method);
    }

    [Fact]
    public void Events_PressRelease_AreTyped()
    {
        var press = new ButtonPressedEvent("d1", "btn.01", DateTimeOffset.UtcNow, 1, "test", 1);
        var release = new ButtonReleasedEvent("d1", "btn.01", DateTimeOffset.UtcNow, 2, "test", 1);

        Assert.IsAssignableFrom<HardwareInputEvent>(press);
        Assert.IsAssignableFrom<HardwareInputEvent>(release);
        Assert.Equal("btn.01", press.ControlId);
    }

    [Fact]
    public void Axis_Normalize_ZeroToOne_WithInvertAndDeadZone()
    {
        var calibration = new AxisCalibration(0, 100, DeadZone: 0.05, Invert: true, AxisNormalizedRange.ZeroToOne);

        Assert.Equal(0.0, AxisNormalizer.Normalize(100, calibration), 3);
        Assert.Equal(1.0, AxisNormalizer.Normalize(0, calibration), 3);
        Assert.Equal(0.5, AxisNormalizer.Normalize(50, calibration), 3);
        Assert.True(AxisNormalizer.IsWithinJitter(0.50, 0.501, 0.01));
    }

    [Fact]
    public void Switch_FromTwoButtons_AndAxisBands()
    {
        Assert.Equal(SwitchLogicalPosition.Position1, ThreePositionSwitchInterpreter.FromTwoButtons(true, false));
        Assert.Equal(SwitchLogicalPosition.Position3, ThreePositionSwitchInterpreter.FromTwoButtons(false, true));
        Assert.Equal(SwitchLogicalPosition.Position2, ThreePositionSwitchInterpreter.FromTwoButtons(false, false));
        Assert.Equal(SwitchLogicalPosition.Unknown, ThreePositionSwitchInterpreter.FromTwoButtons(true, true));

        Assert.Equal(SwitchLogicalPosition.Position1, ThreePositionSwitchInterpreter.FromNormalizedAxis(0.1));
        Assert.Equal(SwitchLogicalPosition.Position2, ThreePositionSwitchInterpreter.FromNormalizedAxis(0.5));
        Assert.Equal(SwitchLogicalPosition.Position3, ThreePositionSwitchInterpreter.FromNormalizedAxis(0.9));
    }

    [Fact]
    public void Snapshot_RepresentsState_NotTransition()
    {
        var snapshot = new HardwareSnapshot(
            "d1",
            DateTimeOffset.UtcNow,
            HardwareConnectionStatus.Present,
            HardwareCapabilities.TargetProfile,
            [new PhysicalButton("btn.01", "d1", 1, PhysicalButtonGroup.Unknown, null, true)],
            [new PhysicalAxis("axis.01", "d1", 0, 50, 0, 100, 0.5, false, 0)],
            [new PhysicalSwitch("sw.01", "d1", 0, SwitchLogicalPosition.Position2, "center")],
            null);

        Assert.Single(snapshot.Buttons);
        Assert.Single(snapshot.Axes);
        Assert.Single(snapshot.Switches);
        Assert.True(snapshot.Buttons[0].IsPressed);
    }

    [Fact]
    public void HotPlug_PendingFlag_ClearedOnRefresh()
    {
        var provider = new FakeHardwareProvider();
        provider.SimulateTopologyChange([]);
        Assert.True(provider.HasPendingHardwareChange);

        provider.Refresh();
        Assert.False(provider.HasPendingHardwareChange);
        Assert.Equal(1, provider.DeviceCount);
    }

    [Fact]
    public void BindingResolver_MapsPress_AndRejectsConflictOrMissing()
    {
        var press = new ButtonPressedEvent("d1", "osb.01", DateTimeOffset.UtcNow, 1, "test", null);
        var ok = _bindings.Resolve(
            press,
            [new FunctionBindingConfiguration(FunctionBindingId.CreateNew(), "nav.toggle", "osb.01")],
            instanceId: "inst-1");

        Assert.True(ok.IsValid);
        Assert.Equal("nav.toggle", ok.FunctionId);
        Assert.Equal(FunctionTriggerKind.Press, ok.Trigger);

        var missing = _bindings.Resolve(press, [], null);
        Assert.False(missing.IsValid);

        var conflict = _bindings.Resolve(
            press,
            [
                new FunctionBindingConfiguration(FunctionBindingId.CreateNew(), "a", "osb.01"),
                new FunctionBindingConfiguration(FunctionBindingId.CreateNew(), "b", "osb.01"),
            ],
            null);
        Assert.False(conflict.IsValid);
        Assert.Contains("Conflict", conflict.RejectionReason, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void BindingResolver_MapsEncoderStep()
    {
        var step = new EncoderSteppedEvent(
            "d1",
            CarrierAceControlIds.BrightnessEncoderCw,
            DateTimeOffset.UtcNow,
            1,
            "test",
            EncoderDirection.Clockwise,
            RawHidIndex: 50);

        var ok = _bindings.Resolve(
            step,
            [new FunctionBindingConfiguration(
                FunctionBindingId.CreateNew(),
                "display.brightness.up",
                CarrierAceControlIds.BrightnessEncoderCw)],
            instanceId: "inst-1");

        Assert.True(ok.IsValid);
        Assert.Equal(FunctionTriggerKind.EncoderStep, ok.Trigger);
        Assert.Equal("display.brightness.up", ok.FunctionId);
    }

    [Fact]
    public void BoundedBuffer_DropsOldest()
    {
        var buffer = new BoundedHardwareEventBuffer(capacity: 2);
        buffer.Add(new DeviceConnectedEvent("d1", DateTimeOffset.UtcNow, 1, "t"));
        buffer.Add(new DeviceConnectedEvent("d1", DateTimeOffset.UtcNow, 2, "t"));
        buffer.Add(new DeviceConnectedEvent("d1", DateTimeOffset.UtcNow, 3, "t"));

        Assert.Equal(2, buffer.Count);
        Assert.Equal(2, buffer.Snapshot()[0].SequenceNumber);
        Assert.Equal(3, buffer.Snapshot()[1].SequenceNumber);
    }

    [Fact]
    public void HardwareProject_ReferencesSharedAndHidSharp_Only()
    {
        var repoRoot = FindRepoRoot();
        var csproj = Path.Combine(repoRoot, "src", "MFDConnect.Hardware", "MFDConnect.Hardware.csproj");
        var text = File.ReadAllText(csproj);

        Assert.Contains("MFDConnect.Shared", text, StringComparison.Ordinal);
        Assert.Contains("HidSharp", text, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("MFDConnect.UI", text, StringComparison.Ordinal);
        Assert.DoesNotContain("MFDConnect.SimConnect", text, StringComparison.Ordinal);
        Assert.DoesNotContain("HidLibrary", text, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("WebView2", text, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void HardwareAssemblySources_DoNotCallNativeHidApisDirectly()
    {
        var repoRoot = FindRepoRoot();
        var hardwareDir = Path.Combine(repoRoot, "src", "MFDConnect.Hardware");
        var sources = Directory.GetFiles(hardwareDir, "*.cs", SearchOption.AllDirectories)
            .Where(p => !p.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}", StringComparison.OrdinalIgnoreCase)
                && !p.Contains($"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}", StringComparison.OrdinalIgnoreCase))
            .ToArray();

        Assert.Contains(sources, p => p.EndsWith("AssemblyInfo.cs", StringComparison.OrdinalIgnoreCase));
        Assert.Contains(sources, p => p.EndsWith("HidHardwareProvider.cs", StringComparison.OrdinalIgnoreCase));
        foreach (var source in sources)
        {
            var text = File.ReadAllText(source);
            Assert.DoesNotContain("CreateFile", text, StringComparison.Ordinal);
            Assert.DoesNotContain("HidD_", text, StringComparison.Ordinal);
            Assert.DoesNotContain("WinUsb_", text, StringComparison.Ordinal);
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
