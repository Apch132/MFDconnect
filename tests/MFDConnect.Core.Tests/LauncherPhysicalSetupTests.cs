using MFDConnect.Core.Configuration;
using MFDConnect.Core.Display;
using MFDConnect.Core.Fakes;
using MFDConnect.Core.Session;
using MFDConnect.Core.Telemetry;
using MFDConnect.Shared;
using MFDConnect.Shared.Models.Configuration;
using MFDConnect.Shared.Models.Display;
using MFDConnect.Shared.Models.Hardware;
using MFDConnect.Shared.Models.Session;

namespace MFDConnect.Core.Tests;

public sealed class LauncherPhysicalSetupTests
{
    [Fact]
    public void UniqueProbableD1_AutoAssociatesPrimaryInstance()
    {
        var configuration = new InMemoryLauncherConfigurationService();
        var displays = new FakeDisplayProvider();
        var hardware = new FakeHardwareProvider();
        var setup = new LauncherPhysicalSetupService(configuration, displays, hardware);

        var result = setup.Apply(persist: false);

        Assert.True(result.DisplayAssociated);
        Assert.True(result.HardwareAssociated);
        Assert.True(result.IsLaunchable);
        Assert.True(configuration.Validation.IsLaunchable);

        var instance = configuration.Current.Instances.Single();
        Assert.Equal("MFD 1", instance.DisplayName);
        Assert.NotNull(instance.DisplayTargetId);
        Assert.NotNull(instance.HardwareTargetId);
        Assert.Single(configuration.Current.DisplayTargets);
        Assert.Single(configuration.Current.HardwareTargets);
    }

    [Fact]
    public void DefaultFactory_ExposesRealMfdInstance()
    {
        var cfg = LauncherConfigurationFactory.CreateDefault();
        Assert.Equal(LauncherConfigurationFactory.PrimaryInstanceId, cfg.Instances.Single().Id);
        Assert.Equal("MFD 1", cfg.Instances.Single().DisplayName);
        Assert.DoesNotContain(cfg.Instances, i => i.DisplayName.Contains("Demo", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void AutoAssociate_IsIdempotent_NoDuplicates()
    {
        var configuration = new InMemoryLauncherConfigurationService();
        var displays = new FakeDisplayProvider();
        var hardware = new FakeHardwareProvider();
        var setup = new LauncherPhysicalSetupService(configuration, displays, hardware);

        setup.Apply(persist: false);
        setup.Apply(persist: false);
        setup.Apply(persist: false);

        Assert.Single(configuration.Current.DisplayTargets);
        Assert.Single(configuration.Current.HardwareTargets);
        Assert.True(configuration.Validation.IsLaunchable);
    }

    [Fact]
    public void ManualAssociate_Repeated_DoesNotDuplicateByExternalId()
    {
        var configuration = new InMemoryLauncherConfigurationService();
        var displays = new FakeDisplayProvider();
        var d1 = displays.GetDisplays().Single(d => d.Classification == D1Classification.Probable);
        var instanceId = configuration.Current.Instances.Single().Id;

        for (var i = 0; i < 4; i++)
        {
            var targetId = configuration.UpsertDisplayTarget(new DisplayTargetConfiguration(
                DisplayTargetId.CreateNew(),
                d1.FriendlyName ?? d1.Name,
                AssociationMode.Manual,
                d1.Id,
                d1.WindowsDisplayNumber,
                d1.BoundsWidth,
                d1.BoundsHeight,
                D1CalibrationConfiguration.Nominal));
            Assert.True(configuration.AssociateDisplay(instanceId, targetId));
        }

        Assert.Single(configuration.Current.DisplayTargets);
        Assert.Equal(d1.Id, configuration.Current.DisplayTargets.Single().ExternalId);
    }

    [Fact]
    public void Disassociate_And_RemoveTarget_ClearBindings()
    {
        var configuration = new InMemoryLauncherConfigurationService();
        var setup = new LauncherPhysicalSetupService(configuration, new FakeDisplayProvider(), new FakeHardwareProvider());
        setup.Apply(persist: false);

        var instanceId = configuration.Current.Instances.Single().Id;
        var targetId = configuration.Current.Instances.Single().DisplayTargetId!.Value;

        Assert.True(configuration.AssociateDisplay(instanceId, null));
        Assert.Null(configuration.Current.Instances.Single().DisplayTargetId);
        Assert.False(configuration.Validation.IsLaunchable);

        Assert.True(configuration.RemoveDisplayTarget(targetId));
        Assert.Empty(configuration.Current.DisplayTargets);
    }

    [Fact]
    public void ReplaceAssociation_SwitchesTargetWithoutDuplicate()
    {
        var configuration = new InMemoryLauncherConfigurationService();
        var instanceId = configuration.Current.Instances.Single().Id;

        var first = configuration.UpsertDisplayTarget(new DisplayTargetConfiguration(
            DisplayTargetId.CreateNew(), "A", AssociationMode.Manual, "ext-a", 1, 1920, 1080, D1CalibrationConfiguration.Nominal));
        Assert.True(configuration.AssociateDisplay(instanceId, first));

        var second = configuration.UpsertDisplayTarget(new DisplayTargetConfiguration(
            DisplayTargetId.CreateNew(), "B", AssociationMode.Manual, "ext-b", 2, 768, 1024, D1CalibrationConfiguration.Nominal));
        Assert.True(configuration.AssociateDisplay(instanceId, second));

        Assert.Equal(2, configuration.Current.DisplayTargets.Count);
        Assert.Equal(second, configuration.Current.Instances.Single().DisplayTargetId);

        // Replacing back to A via upsert keeps a single A target.
        var again = configuration.UpsertDisplayTarget(new DisplayTargetConfiguration(
            DisplayTargetId.CreateNew(), "A2", AssociationMode.Manual, "ext-a", 1, 1920, 1080, D1CalibrationConfiguration.Nominal));
        Assert.Equal(first, again);
        Assert.True(configuration.AssociateDisplay(instanceId, again));
        Assert.Equal(2, configuration.Current.DisplayTargets.Count);
    }

    [Fact]
    public void Normalize_RemovesHistoricalDisplayDuplicates()
    {
        var profile = LauncherConfigurationFactory.CreateDarkTacticalProfile();
        var keep = DisplayTargetId.CreateNew();
        var dup1 = DisplayTargetId.CreateNew();
        var dup2 = DisplayTargetId.CreateNew();
        var instanceId = LauncherConfigurationFactory.LegacyDemoInstanceId;

        var polluted = new LauncherConfiguration(
            ConfigurationId.CreateNew(),
            LauncherConfiguration.CurrentSchemaVersion,
            "Default",
            profile.Id,
            [profile],
            [
                new MfdInstanceConfiguration(
                    instanceId,
                    LauncherConfigurationNormalizer.LegacyDemoDisplayName,
                    0,
                    true,
                    keep,
                    null,
                    D1CalibrationConfiguration.Nominal,
                    new InitialDestinationConfiguration(DestinationKind.Page, "home", "Home"),
                    null),
            ],
            [
                new DisplayTargetConfiguration(dup1, "Display 16", AssociationMode.Manual, @"\\.\DISPLAY16", 16, 768, 1024, D1CalibrationConfiguration.Nominal),
                new DisplayTargetConfiguration(dup2, "Display 16", AssociationMode.Manual, @"\\.\DISPLAY16", 16, 768, 1024, D1CalibrationConfiguration.Nominal),
                new DisplayTargetConfiguration(keep, "Display 16", AssociationMode.Manual, @"\\.\DISPLAY16", 16, 768, 1024, D1CalibrationConfiguration.Nominal),
            ],
            [],
            []);

        var result = LauncherConfigurationNormalizer.Normalize(polluted);

        Assert.Equal(2, result.RemovedDisplayDuplicates);
        Assert.True(result.RenamedLegacyDemo);
        Assert.Single(result.Configuration.DisplayTargets);
        Assert.Equal(keep, result.Configuration.DisplayTargets.Single().Id);
        Assert.Equal(keep, result.Configuration.Instances.Single().DisplayTargetId);
        Assert.Equal("MFD 1", result.Configuration.Instances.Single().DisplayName);
    }

    [Fact]
    public void ManualAssociation_HasPriority_OverAutoReplace()
    {
        var configuration = new InMemoryLauncherConfigurationService();
        var displays = new FakeDisplayProvider();
        var hardware = new FakeHardwareProvider();
        var instanceId = configuration.Current.Instances.Single().Id;

        // Bind manually to the primary (generic) desktop monitor.
        var primary = displays.GetDisplays().Single(d => d.IsPrimary);
        var manualId = configuration.UpsertDisplayTarget(new DisplayTargetConfiguration(
            DisplayTargetId.CreateNew(),
            primary.Name,
            AssociationMode.Manual,
            primary.Id,
            primary.WindowsDisplayNumber,
            primary.BoundsWidth,
            primary.BoundsHeight,
            D1CalibrationConfiguration.Nominal));
        Assert.True(configuration.AssociateDisplay(instanceId, manualId));

        var setup = new LauncherPhysicalSetupService(configuration, displays, hardware);
        setup.Apply(persist: false);

        Assert.Equal(manualId, configuration.Current.Instances.Single().DisplayTargetId);
        Assert.Equal(AssociationMode.Manual, configuration.Current.DisplayTargets.Single(t => t.Id == manualId).AssociationMode);
    }

    [Fact]
    public void AmbiguousMultipleD1_DoesNotAutoAssociateDisplay()
    {
        var configuration = new InMemoryLauncherConfigurationService();
        var displays = new FakeDisplayProvider();
        var twin = FakeDisplayProvider.Create(
            "d1-b",
            "D1 Twin",
            @"\\.\DISPLAY9",
            9,
            100,
            0,
            D1Geometry.PhysicalWidth,
            D1Geometry.PhysicalHeight,
            isPrimary: false,
            D1Classification.Probable,
            reason: "twin",
            isMfdCandidate: true);
        displays.SetDisplays(displays.GetDisplays().Append(twin).ToList());

        var setup = new LauncherPhysicalSetupService(configuration, displays, new FakeHardwareProvider());
        var result = setup.Apply(persist: false);

        Assert.False(result.DisplayAssociated);
        Assert.Null(configuration.Current.Instances.Single().DisplayTargetId);
        Assert.Contains("Multiple D1", result.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void GenericOnly_DoesNotAutoAssociateDisplay()
    {
        var configuration = new InMemoryLauncherConfigurationService();
        var displays = new FakeDisplayProvider();
        var desk = FakeDisplayProvider.Create(
            "desk",
            "Desktop",
            @"\\.\DISPLAY1",
            1,
            0,
            0,
            1920,
            1080,
            isPrimary: true,
            D1Classification.Generic,
            reason: "generic",
            isMfdCandidate: false);
        displays.SetDisplays([desk]);

        var setup = new LauncherPhysicalSetupService(configuration, displays, new FakeHardwareProvider());
        var result = setup.Apply(persist: false);

        Assert.False(result.DisplayAssociated);
        Assert.Null(configuration.Current.Instances.Single().DisplayTargetId);
    }

    [Fact]
    public void Launchable_RecalculatesImmediately_AfterAssociation()
    {
        var configuration = new InMemoryLauncherConfigurationService();
        Assert.False(configuration.Validation.IsLaunchable);

        var setup = new LauncherPhysicalSetupService(configuration, new FakeDisplayProvider(), new FakeHardwareProvider());
        setup.Apply(persist: false);

        Assert.True(configuration.Validation.IsLaunchable);
    }

    [Fact]
    public async Task Start_Allowed_AfterValidPhysicalSetup()
    {
        var configuration = new InMemoryLauncherConfigurationService();
        var displays = new FakeDisplayProvider();
        var setup = new LauncherPhysicalSetupService(configuration, displays, new FakeHardwareProvider());
        setup.Apply(persist: false);

        var session = new LauncherSessionOrchestrator(
            configuration,
            displays,
            new SessionStartValidator(),
            new SessionPlanner(displays, new DisplayTargetResolver()),
            new TelemetrySessionSharedResourceFactory(new FakeTelemetryProvider()),
            new FakeMfdRuntimeInstanceFactory());

        var result = await session.StartAsync();
        Assert.True(result.Succeeded);
        Assert.Equal(SessionState.Running, session.State);
        Assert.NotNull(session.CurrentSession);
        Assert.True(session.CurrentSession!.RuntimeInstanceCount >= 1);
    }

    [Fact]
    public void OneDisplayTarget_CannotBindTwoInstances()
    {
        var configuration = new InMemoryLauncherConfigurationService(LauncherConfigurationFactory.CreateEmpty());
        var a = configuration.AddInstance("A");
        var b = configuration.AddInstance("B");
        var target = configuration.UpsertDisplayTarget(new DisplayTargetConfiguration(
            DisplayTargetId.CreateNew(), "D1", AssociationMode.Manual, "ext", 2, 768, 1024, D1CalibrationConfiguration.Nominal));

        Assert.True(configuration.AssociateDisplay(a, target));
        Assert.True(configuration.AssociateDisplay(b, target));

        Assert.Null(configuration.Current.Instances.Single(i => i.Id == a).DisplayTargetId);
        Assert.Equal(target, configuration.Current.Instances.Single(i => i.Id == b).DisplayTargetId);
    }

    [Fact]
    public void MultipleHidInterfaces_SameVidPid_AutoAssociateOnce()
    {
        var configuration = new InMemoryLauncherConfigurationService();
        var hardware = new FakeHardwareProvider();
        var now = DateTimeOffset.UtcNow;
        var mi0 = CreateCarrierAceInterface("hid:4098:BEE0:MI_00", "MI_00", inputLen: 14, now);
        var mi1 = CreateCarrierAceInterface("hid:4098:BEE0:MI_01", "MI_01", inputLen: 8, now);
        hardware.SimulateTopologyChange([mi0, mi1]);

        var setup = new LauncherPhysicalSetupService(configuration, new FakeDisplayProvider(), hardware);
        var result = setup.Apply(persist: false);

        Assert.True(result.HardwareAssociated);
        Assert.True(result.IsLaunchable);
        Assert.Single(configuration.Current.HardwareTargets);
        Assert.Equal(mi0.Id, configuration.Current.HardwareTargets.Single().ExternalId);
        Assert.Contains("Collapsed", result.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void MultiplePhysicalMfdUnits_RefuseHardwareAutoAssociation()
    {
        var configuration = new InMemoryLauncherConfigurationService();
        var hardware = new FakeHardwareProvider();
        var now = DateTimeOffset.UtcNow;
        var a = CreateCarrierAceInterface("hid:4098:BEE0:unit-a", "MI_00", 14, now, productId: 0xBEE0);
        var b = CreateCarrierAceInterface("hid:4098:BEE1:unit-b", "MI_00", 14, now, productId: 0xBEE1);
        hardware.SimulateTopologyChange([a, b]);

        var setup = new LauncherPhysicalSetupService(configuration, new FakeDisplayProvider(), hardware);
        var result = setup.Apply(persist: false);

        Assert.False(result.HardwareAssociated);
        Assert.Null(configuration.Current.Instances.Single().HardwareTargetId);
        Assert.Contains("Multiple MFD hardware units", result.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void GenericHidOnly_DoesNotAutoAssociateHardware()
    {
        var configuration = new InMemoryLauncherConfigurationService();
        var hardware = new FakeHardwareProvider();
        hardware.SimulateTopologyChange([FakeHardwareProvider.CreateGenericHid("generic-1", "Keyboard")]);

        var setup = new LauncherPhysicalSetupService(configuration, new FakeDisplayProvider(), hardware);
        var result = setup.Apply(persist: false);

        Assert.False(result.HardwareAssociated);
        Assert.Null(configuration.Current.Instances.Single().HardwareTargetId);
    }

    [Fact]
    public void ManualHardwareAssociation_HasPriority()
    {
        var configuration = new InMemoryLauncherConfigurationService();
        var hardware = new FakeHardwareProvider();
        var instanceId = configuration.Current.Instances.Single().Id;
        var generic = FakeHardwareProvider.CreateGenericHid("manual-hw", "Stick");
        var manualId = configuration.UpsertHardwareTarget(new HardwareTargetConfiguration(
            HardwareTargetId.CreateNew(),
            generic.Name,
            generic.Kind,
            AssociationMode.Manual,
            generic.Id));
        Assert.True(configuration.AssociateHardware(instanceId, manualId));

        var setup = new LauncherPhysicalSetupService(configuration, new FakeDisplayProvider(), hardware);
        setup.Apply(persist: false);

        Assert.Equal(manualId, configuration.Current.Instances.Single().HardwareTargetId);
        Assert.Equal(AssociationMode.Manual, configuration.Current.HardwareTargets.Single(t => t.Id == manualId).AssociationMode);
    }

    [Fact]
    public void HardwareAutoAssociate_IsIdempotent_AndRemovable()
    {
        var configuration = new InMemoryLauncherConfigurationService();
        var setup = new LauncherPhysicalSetupService(configuration, new FakeDisplayProvider(), new FakeHardwareProvider());
        setup.Apply(persist: false);
        setup.Apply(persist: false);

        Assert.Single(configuration.Current.HardwareTargets);
        var instanceId = configuration.Current.Instances.Single().Id;
        var targetId = configuration.Current.Instances.Single().HardwareTargetId!.Value;

        Assert.True(configuration.AssociateHardware(instanceId, null));
        Assert.Null(configuration.Current.Instances.Single().HardwareTargetId);
        Assert.True(configuration.RemoveHardwareTarget(targetId));
        Assert.Empty(configuration.Current.HardwareTargets);
    }

    [Fact]
    public void DisplaysDiscovery_DoesNotRecreateDisabledMfdOrStealItsTargets()
    {
        var configuration = new InMemoryLauncherConfigurationService();
        var setup = new LauncherPhysicalSetupService(configuration, new FakeDisplayProvider(), new FakeHardwareProvider());
        setup.Apply(persist: false);
        var original = configuration.Current.Instances.Single();
        Assert.True(configuration.SetInstanceEnabled(original.Id, false));
        var other = configuration.AddInstance("MFD 2");
        setup.Apply(persist: false);
        setup.EnsureDetectedInstances();
        Assert.Equal(2, configuration.Current.Instances.Count);
        var disabled = configuration.Current.Instances.Single(i => i.Id == original.Id);
        Assert.False(disabled.IsEnabled);
        Assert.Equal(original.HardwareTargetId, disabled.HardwareTargetId);
        Assert.Equal(original.DisplayTargetId, disabled.DisplayTargetId);
        Assert.Null(configuration.Current.Instances.Single(i => i.Id == other).HardwareTargetId);
        Assert.Null(configuration.Current.Instances.Single(i => i.Id == other).DisplayTargetId);
        Assert.True(configuration.SetInstanceEnabled(original.Id, true));
        setup.EnsureDetectedInstances();
        Assert.Equal(2, configuration.Current.Instances.Count);
    }

    [Fact]
    public void DisplaysDiscovery_IdentifiedUnits_GetOneInstanceEach_WithoutDisplayGuess()
    {
        var configuration = new InMemoryLauncherConfigurationService(LauncherConfigurationFactory.CreateEmpty());
        var hardware = new FakeHardwareProvider();
        var now = DateTimeOffset.UtcNow;
        hardware.SimulateTopologyChange([
            CreateCarrierAceInterface("hid:4098:BEE0:MI_00", "MI_00", 14, now),
            CreateCarrierAceInterface("hid:4098:BEE0:MI_01", "MI_01", 8, now),
            CreateCarrierAceInterface("hid:4098:BEE1:MI_00", "MI_00", 14, now, productId: 0xBEE1)]);
        var setup = new LauncherPhysicalSetupService(configuration, new FakeDisplayProvider(), hardware);
        setup.EnsureDetectedInstances();
        setup.EnsureDetectedInstances();
        Assert.Equal(2, configuration.Current.Instances.Count);
        Assert.Equal(2, configuration.Current.HardwareTargets.Count);
        Assert.All(configuration.Current.Instances, i =>
        {
            Assert.NotNull(i.HardwareTargetId);
            Assert.Null(i.DisplayTargetId);
        });
    }

    private static ObservedHardwareDevice CreateCarrierAceInterface(
        string logicalId,
        string interfaceId,
        int inputLen,
        DateTimeOffset now,
        ushort productId = 0xBEE0)
    {
        var identity = new HardwareDeviceIdentity(
            LogicalId: logicalId,
            SystemPath: $@"\\?\HID#VID_4098&PID_{productId:X4}&{interfaceId}#{logicalId}",
            VendorId: 0x4098,
            ProductId: productId,
            SerialNumber: null,
            ProductName: "WINCTRL CarrierAce MFD C",
            Manufacturer: "Winwing",
            InterfaceId: interfaceId,
            CollectionInfo: $"usage:0001/0004",
            Confidence: HardwareIdentityConfidence.Medium,
            UsagePage: 0x0001,
            Usage: 0x0004,
            InputReportLength: inputLen,
            OutputReportLength: 14,
            FeatureReportLength: null,
            ReleaseNumber: null);

        return new ObservedHardwareDevice(
            Identity: identity,
            Name: identity.ProductName!,
            Manufacturer: identity.Manufacturer,
            Kind: "MFD",
            Classification: HardwareClassification.PhysicalMfd,
            ClassificationReason: "CarrierAce MFD C profile (VID+PID).",
            IsMfdCandidate: true,
            IsPresent: true,
            ConnectionStatus: HardwareConnectionStatus.Present,
            Capabilities: new HardwareCapabilities(
                null, null, null,
                SupportsInputReports: inputLen > 0,
                SupportsOutputReports: true,
                Knowledge: HardwareCapabilityKnowledge.Partial,
                Notes: ["test"]),
            Status: "Present · Physical MFD",
            ReadError: null,
            FirstObservedUtc: now,
            LastObservedUtc: now);
    }
}
