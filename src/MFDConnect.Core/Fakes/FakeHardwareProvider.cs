using MFDConnect.Shared.Contracts;
using MFDConnect.Shared.Models.Hardware;

namespace MFDConnect.Core.Fakes;

/// <summary>
/// Simulated hardware enumeration — no HID / vendor SDK.
/// Simulated MFD uses CarrierAce profile signals (name tokens) without inventing live VID/PID by default.
/// </summary>
public sealed class FakeHardwareProvider : IHardwareProvider
{
    private readonly object _gate = new();
    private IReadOnlyList<ObservedHardwareDevice> _devices;
    private bool _hasPendingHardwareChange;

    public FakeHardwareProvider()
    {
        _devices = BuildDefault();
    }

    public event EventHandler? DevicesChanged;

    public bool HasPendingHardwareChange
    {
        get
        {
            lock (_gate)
            {
                return _hasPendingHardwareChange;
            }
        }
    }

    public int DeviceCount
    {
        get
        {
            lock (_gate)
            {
                return _devices.Count;
            }
        }
    }

    public int MfdCandidateCount
    {
        get
        {
            lock (_gate)
            {
                return _devices.Count(d => d.IsMfdCandidate);
            }
        }
    }

    public IReadOnlyList<ObservedHardwareDevice> GetDevices()
    {
        lock (_gate)
        {
            return _devices;
        }
    }

    public void Refresh()
    {
        lock (_gate)
        {
            _devices = BuildDefault();
            _hasPendingHardwareChange = false;
        }

        DevicesChanged?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>Test helper: signal a topology change without inventing HID.</summary>
    public void SimulateTopologyChange(IReadOnlyList<ObservedHardwareDevice> devices)
    {
        ArgumentNullException.ThrowIfNull(devices);

        lock (_gate)
        {
            _devices = devices;
            _hasPendingHardwareChange = true;
        }

        DevicesChanged?.Invoke(this, EventArgs.Empty);
    }

    public static IReadOnlyList<ObservedHardwareDevice> BuildDefault()
    {
        var now = DateTimeOffset.UtcNow;
        return
        [
            CreateSimulatedMfd(
                logicalId: "mfd-sim-1",
                name: "WINCTRL CarrierAce MFD C (simulated)",
                serial: null,
                now),
        ];
    }

    public static ObservedHardwareDevice CreateSimulatedMfd(
        string logicalId,
        string name,
        string? serial,
        DateTimeOffset? utc = null)
    {
        var stamp = utc ?? DateTimeOffset.UtcNow;
        var identity = new HardwareDeviceIdentity(
            LogicalId: logicalId,
            SystemPath: $"sim://hardware/{logicalId}",
            VendorId: null,
            ProductId: null,
            SerialNumber: serial,
            ProductName: name,
            Manufacturer: "Simulated",
            InterfaceId: null,
            CollectionInfo: null,
            Confidence: serial is null ? HardwareIdentityConfidence.Medium : HardwareIdentityConfidence.High);

        return new ObservedHardwareDevice(
            Identity: identity,
            Name: name,
            Manufacturer: "Simulated",
            Kind: "MFD",
            Classification: HardwareClassification.PhysicalMfd,
            ClassificationReason: "Simulated CarrierAce MFD profile — PhysicalMfd only (no Confirmed without measured proof).",
            IsMfdCandidate: true,
            IsPresent: true,
            ConnectionStatus: HardwareConnectionStatus.Present,
            Capabilities: HardwareCapabilities.TargetProfile,
            Status: "Detected (simulated)",
            ReadError: null,
            FirstObservedUtc: stamp,
            LastObservedUtc: stamp);
    }

    public static ObservedHardwareDevice CreateCarrierAce(
        string logicalId,
        ushort productId = 0xBEE0,
        string? interfaceId = "MI_00",
        int inputLen = 14,
        DateTimeOffset? utc = null)
    {
        var stamp = utc ?? DateTimeOffset.UtcNow;
        var identity = new HardwareDeviceIdentity(
            LogicalId: logicalId,
            SystemPath: $@"\\?\HID#VID_4098&PID_{productId:X4}&{interfaceId}#{logicalId}",
            VendorId: 0x4098,
            ProductId: productId,
            SerialNumber: null,
            ProductName: "WINCTRL CarrierAce MFD C",
            Manufacturer: "Winwing",
            InterfaceId: interfaceId,
            CollectionInfo: null,
            Confidence: HardwareIdentityConfidence.Medium,
            UsagePage: 0x0001,
            Usage: 0x0004,
            InputReportLength: inputLen,
            OutputReportLength: 14);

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
            Capabilities: HardwareCapabilities.TargetProfile,
            Status: "Present · Physical MFD",
            ReadError: null,
            FirstObservedUtc: stamp,
            LastObservedUtc: stamp);
    }

    public static ObservedHardwareDevice CreateSimulationPeripheral(
        string logicalId,
        string name,
        ushort productId,
        string? interfaceId = "MI_00",
        DateTimeOffset? utc = null)
    {
        var stamp = utc ?? DateTimeOffset.UtcNow;
        var identity = new HardwareDeviceIdentity(
            LogicalId: logicalId,
            SystemPath: $@"\\?\HID#VID_4098&PID_{productId:X4}&{interfaceId}#{logicalId}",
            VendorId: 0x4098,
            ProductId: productId,
            SerialNumber: null,
            ProductName: name,
            Manufacturer: "Winwing",
            InterfaceId: interfaceId,
            CollectionInfo: null,
            Confidence: HardwareIdentityConfidence.Medium);

        return new ObservedHardwareDevice(
            Identity: identity,
            Name: name,
            Manufacturer: "Winwing",
            Kind: "Simulation",
            Classification: HardwareClassification.SimulationPeripheral,
            ClassificationReason: "Simulation peripheral — not an MFD candidate.",
            IsMfdCandidate: false,
            IsPresent: true,
            ConnectionStatus: HardwareConnectionStatus.Present,
            Capabilities: HardwareCapabilities.Unknown,
            Status: "Present · Simulation peripheral",
            ReadError: null,
            FirstObservedUtc: stamp,
            LastObservedUtc: stamp);
    }

    public static ObservedHardwareDevice CreateGenericHid(string logicalId, string name)
    {
        var stamp = DateTimeOffset.UtcNow;
        var identity = new HardwareDeviceIdentity(
            LogicalId: logicalId,
            SystemPath: $"sim://hardware/{logicalId}",
            VendorId: null,
            ProductId: null,
            SerialNumber: null,
            ProductName: name,
            Manufacturer: "Generic",
            InterfaceId: null,
            CollectionInfo: null,
            Confidence: HardwareIdentityConfidence.Low);

        return new ObservedHardwareDevice(
            Identity: identity,
            Name: name,
            Manufacturer: "Generic",
            Kind: "HID",
            Classification: HardwareClassification.IrrelevantHid,
            ClassificationReason: "HID unrelated to flight-sim hardware.",
            IsMfdCandidate: false,
            IsPresent: true,
            ConnectionStatus: HardwareConnectionStatus.Present,
            Capabilities: HardwareCapabilities.Unknown,
            Status: "Present (simulated)",
            ReadError: null,
            FirstObservedUtc: stamp,
            LastObservedUtc: stamp);
    }
}
