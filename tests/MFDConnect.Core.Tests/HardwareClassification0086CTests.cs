using MFDConnect.Core.Configuration;
using MFDConnect.Core.Fakes;
using MFDConnect.Core.Hardware;
using MFDConnect.Shared.Models.Configuration;
using MFDConnect.Shared.Models.Hardware;

namespace MFDConnect.Core.Tests;

/// <summary>008.6C — PhysicalMfd vs SimulationPeripheral vs IrrelevantHid.</summary>
public sealed class HardwareClassification0086CTests
{
    private readonly HardwareDeviceClassifier _classifier = new();

    [Fact]
    public void CarrierAce_VidPid_IsPhysicalMfd()
    {
        var device = FakeHardwareProvider.CreateCarrierAce("ca-1");
        var result = _classifier.Classify(device);

        Assert.Equal(HardwareClassification.PhysicalMfd, result.Classification);
        Assert.True(result.IsMfdCandidate);
        Assert.NotEqual(HardwareClassification.Confirmed, result.Classification);
    }

    [Theory]
    [InlineData("Orion Throttle Base II", 0xBE01)]
    [InlineData("Orion Joystick Base Metal 2", 0xBE02)]
    [InlineData("Orion Combat Rudder Pedals Metal", 0xBE03)]
    public void OrionPeripherals_AreSimulationPeripheral(string name, int productId)
    {
        var device = FakeHardwareProvider.CreateSimulationPeripheral("sim", name, (ushort)productId);
        var result = _classifier.Classify(device);

        Assert.Equal(HardwareClassification.SimulationPeripheral, result.Classification);
        Assert.False(result.IsMfdCandidate);
    }

    [Fact]
    public void ManufacturerWinWingAlone_IsNotPhysicalMfd()
    {
        var device = Draft("ww-only", "Generic Pad", "WinWing", vid: null, pid: null);
        var result = _classifier.Classify(device);

        Assert.Equal(HardwareClassification.SimulationPeripheral, result.Classification);
        Assert.False(result.IsMfdCandidate);
    }

    [Fact]
    public void WinctrlPrefixAlone_IsNotPhysicalMfd()
    {
        var device = Draft("wc-only", "WINCTRL Device", "Unknown", vid: null, pid: null);
        var result = _classifier.Classify(device);

        Assert.Equal(HardwareClassification.SimulationPeripheral, result.Classification);
        Assert.False(result.IsMfdCandidate);
    }

    [Fact]
    public void VendorId4098Alone_IsNotPhysicalMfd()
    {
        var device = Draft("vid-only", "Unknown Device", "Unknown", vid: 0x4098, pid: 0x0001);
        var result = _classifier.Classify(device);

        Assert.Equal(HardwareClassification.SimulationPeripheral, result.Classification);
        Assert.False(result.IsMfdCandidate);
    }

    [Fact]
    public void CarrierAce_MultiInterfaces_CollapseToOneMfdCandidate()
    {
        var now = DateTimeOffset.UtcNow;
        var interfaces = new[]
        {
            FakeHardwareProvider.CreateCarrierAce("ca-mi0", interfaceId: "MI_00", inputLen: 14, utc: now),
            FakeHardwareProvider.CreateCarrierAce("ca-mi1", interfaceId: "MI_01", inputLen: 64, utc: now),
            FakeHardwareProvider.CreateCarrierAce("ca-mi2", interfaceId: "MI_02", inputLen: 8, utc: now),
        };

        var selection = HardwareAutoAssociationSelector.SelectUniqueMfdCandidate(interfaces);
        Assert.Equal(1, selection.PhysicalUnitCount);
        Assert.Equal(3, selection.InterfaceCount);
        Assert.NotNull(selection.Device);
        Assert.Equal(14, selection.Device!.Identity.InputReportLength);

        var projection = HardwarePresentationProjector.Project(interfaces);
        Assert.Single(projection.PhysicalMfds);
        Assert.Empty(projection.SimulationPeripherals);
    }

    [Fact]
    public void Throttle_MultiInterfaces_ProduceZeroMfdCandidates()
    {
        var interfaces = new[]
        {
            FakeHardwareProvider.CreateSimulationPeripheral("th-0", "Orion Throttle Base II", 0xBE01, "MI_00"),
            FakeHardwareProvider.CreateSimulationPeripheral("th-1", "Orion Throttle Base II", 0xBE01, "MI_01"),
        };

        Assert.All(interfaces, d => Assert.False(d.IsMfdCandidate));
        var selection = HardwareAutoAssociationSelector.SelectUniqueMfdCandidate(interfaces);
        Assert.Null(selection.Device);
        Assert.Equal(0, selection.PhysicalUnitCount);

        var projection = HardwarePresentationProjector.Project(interfaces);
        Assert.Empty(projection.PhysicalMfds);
        Assert.Single(projection.SimulationPeripherals);
    }

    [Fact]
    public void GenericHid_IsIrrelevantAndMaskedInProjection()
    {
        var devices = new[]
        {
            FakeHardwareProvider.CreateCarrierAce("ca"),
            FakeHardwareProvider.CreateSimulationPeripheral("th", "Orion Throttle Base II", 0xBE01),
            FakeHardwareProvider.CreateGenericHid("kb", "USB Keyboard"),
            FakeHardwareProvider.CreateGenericHid("ms", "USB Mouse"),
        };

        Assert.Equal(HardwareClassification.IrrelevantHid, _classifier.Classify(devices[2]).Classification);

        var projection = HardwarePresentationProjector.Project(devices);
        Assert.Single(projection.PhysicalMfds);
        Assert.Single(projection.SimulationPeripherals);
        Assert.Equal(2, projection.IgnoredHidCount);
        Assert.Contains("masqué", projection.IgnoredSummary, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void MixedDesignerTopology_AutoAssociatesUniqueCarrierAce()
    {
        var hardware = new FakeHardwareProvider();
        hardware.SimulateTopologyChange(
        [
            FakeHardwareProvider.CreateCarrierAce("ca-mi0", interfaceId: "MI_00", inputLen: 14),
            FakeHardwareProvider.CreateCarrierAce("ca-mi1", interfaceId: "MI_01", inputLen: 64),
            FakeHardwareProvider.CreateSimulationPeripheral("th", "Orion Throttle Base II", 0xBE01),
            FakeHardwareProvider.CreateSimulationPeripheral("js", "Orion Joystick Base Metal 2", 0xBE02),
            FakeHardwareProvider.CreateSimulationPeripheral("rd", "Orion Combat Rudder Pedals Metal", 0xBE03),
            FakeHardwareProvider.CreateGenericHid("kb", "Keyboard"),
        ]);

        var displays = new FakeDisplayProvider();
        var configuration = new InMemoryLauncherConfigurationService();
        var setup = new LauncherPhysicalSetupService(configuration, displays, hardware);

        var result = setup.Apply(persist: true);

        Assert.True(result.HardwareAssociated);
        Assert.Single(configuration.Current.HardwareTargets);
        Assert.NotNull(configuration.Current.Instances.Single().HardwareTargetId);
        Assert.Equal(2, hardware.MfdCandidateCount); // two CarrierAce interfaces still candidates at provider level
        Assert.Equal(1, HardwareAutoAssociationSelector.SelectUniqueMfdCandidate(hardware.GetDevices()).PhysicalUnitCount);

        var projection = HardwarePresentationProjector.Project(hardware.GetDevices());
        Assert.Single(projection.PhysicalMfds);
        Assert.Equal(3, projection.SimulationPeripherals.Count);
        Assert.Equal(1, projection.IgnoredHidCount);
    }

    [Fact]
    public void MultiplePhysicalMfds_HonestAmbiguity()
    {
        var a = FakeHardwareProvider.CreateCarrierAce("ca-a");
        a = a with
        {
            Identity = a.Identity with { SerialNumber = "SN-A", LogicalId = "ca-a", SystemPath = @"\\?\HID#A" },
        };
        var b = FakeHardwareProvider.CreateCarrierAce("ca-b");
        b = b with
        {
            Identity = b.Identity with { SerialNumber = "SN-B", LogicalId = "ca-b", SystemPath = @"\\?\HID#B" },
        };

        var hardware = new FakeHardwareProvider();
        hardware.SimulateTopologyChange([a, b]);

        var selection = HardwareAutoAssociationSelector.SelectUniqueMfdCandidate(hardware.GetDevices());
        Assert.Null(selection.Device);
        Assert.Equal(2, selection.PhysicalUnitCount);
        Assert.Contains("Multiple", selection.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void ManualAssociation_TakesPriorityOverAuto()
    {
        var hardware = new FakeHardwareProvider();
        var manual = FakeHardwareProvider.CreateCarrierAce("manual-ca");
        hardware.SimulateTopologyChange([manual, FakeHardwareProvider.CreateSimulationPeripheral("th", "Orion Throttle", 0xBE01)]);

        var displays = new FakeDisplayProvider();
        var configuration = new InMemoryLauncherConfigurationService();
        var targetId = configuration.UpsertHardwareTarget(new HardwareTargetConfiguration(
            HardwareTargetId.CreateNew(),
            manual.Name,
            "MFD",
            AssociationMode.Manual,
            manual.Id));
        configuration.AssociateHardware(configuration.Current.Instances.Single().Id, targetId);
        configuration.Save();

        var setup = new LauncherPhysicalSetupService(configuration, displays, hardware);
        setup.Apply(persist: true);

        Assert.Equal(AssociationMode.Manual, configuration.Current.HardwareTargets.Single().AssociationMode);
        Assert.Equal(targetId, configuration.Current.Instances.Single().HardwareTargetId);
    }

    [Fact]
    public void Refresh_DevicesChanged_IdempotentAutoAssoc()
    {
        var hardware = new FakeHardwareProvider();
        hardware.SimulateTopologyChange(
        [
            FakeHardwareProvider.CreateCarrierAce("ca"),
            FakeHardwareProvider.CreateSimulationPeripheral("th", "Orion Throttle Base II", 0xBE01),
        ]);

        var displays = new FakeDisplayProvider();
        var configuration = new InMemoryLauncherConfigurationService();
        var setup = new LauncherPhysicalSetupService(configuration, displays, hardware);

        setup.Apply(persist: true);
        var firstTarget = configuration.Current.HardwareTargets.Single().Id;
        setup.Apply(persist: true);
        Assert.Single(configuration.Current.HardwareTargets);
        Assert.Equal(firstTarget, configuration.Current.HardwareTargets.Single().Id);
    }

    private static ObservedHardwareDevice Draft(
        string logicalId,
        string name,
        string manufacturer,
        ushort? vid,
        ushort? pid)
    {
        var stamp = DateTimeOffset.UtcNow;
        var identity = new HardwareDeviceIdentity(
            LogicalId: logicalId,
            SystemPath: $"sim://{logicalId}",
            VendorId: vid,
            ProductId: pid,
            SerialNumber: null,
            ProductName: name,
            Manufacturer: manufacturer,
            InterfaceId: null,
            CollectionInfo: null,
            Confidence: HardwareIdentityConfidence.Low);

        return new ObservedHardwareDevice(
            Identity: identity,
            Name: name,
            Manufacturer: manufacturer,
            Kind: "HID",
            Classification: HardwareClassification.IrrelevantHid,
            ClassificationReason: "draft",
            IsMfdCandidate: false,
            IsPresent: true,
            ConnectionStatus: HardwareConnectionStatus.Present,
            Capabilities: HardwareCapabilities.Unknown,
            Status: "draft",
            ReadError: null,
            FirstObservedUtc: stamp,
            LastObservedUtc: stamp);
    }
}
