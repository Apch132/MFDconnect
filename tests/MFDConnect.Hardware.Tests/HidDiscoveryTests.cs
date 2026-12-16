using MFDConnect.Core.Hardware;
using MFDConnect.Hardware;
using MFDConnect.Hardware.Discovery;
using MFDConnect.Shared.Models.Hardware;

namespace MFDConnect.Hardware.Tests;

public sealed class HidDiscoveryTests
{
    private readonly HardwareDeviceClassifier _classifier = new();

    [Fact]
    public void Provider_Empty_WhenNoDevices()
    {
        using var provider = CreateProvider([]);
        Assert.Empty(provider.GetDevices());
        Assert.Equal(0, provider.DeviceCount);
        Assert.Equal(0, provider.MfdCandidateCount);
    }

    [Fact]
    public void Provider_ProjectsRealDevice_WithVidPid()
    {
        var raw = FakeRaw(
            path: @"\\?\HID#VID_1234&PID_5678#1",
            vid: 0x1234,
            pid: 0x5678,
            serial: "SN42",
            product: "Test Pad");

        using var provider = CreateProvider([raw]);
        var device = Assert.Single(provider.GetDevices());

        Assert.Equal((ushort)0x1234, device.Identity.VendorId);
        Assert.Equal((ushort)0x5678, device.Identity.ProductId);
        Assert.Equal("SN42", device.Identity.SerialNumber);
        Assert.Equal("Test Pad", device.Name);
        Assert.True(device.IsPresent);
        Assert.Contains("hid:", device.Identity.LogicalId, StringComparison.Ordinal);
    }

    [Fact]
    public void Provider_AllowsMissingVidPid()
    {
        var raw = FakeRaw(path: @"\\?\HID#UNKNOWN#1", vid: null, pid: null, serial: null, product: "Anon");
        using var provider = CreateProvider([raw]);
        var device = Assert.Single(provider.GetDevices());

        Assert.Null(device.Identity.VendorId);
        Assert.Null(device.Identity.ProductId);
        Assert.StartsWith("path:", device.Identity.PersistenceKey, StringComparison.Ordinal);
    }

    [Fact]
    public void Provider_SerialPresent_AndAbsent()
    {
        var withSerial = FakeRaw(@"\\?\HID#A", serial: "AAA", product: "A");
        var without = FakeRaw(@"\\?\HID#B", serial: null, product: "B", vid: 0x1111, pid: 0x2222);

        using var provider = CreateProvider([withSerial, without]);
        var devices = provider.GetDevices();

        Assert.Contains(devices, d => d.Identity.SerialNumber == "AAA");
        Assert.Contains(devices, d => d.Identity.SerialNumber is null && d.Name == "B");
        Assert.StartsWith("vidpid-serial:", devices.Single(d => d.Name == "A").Identity.PersistenceKey, StringComparison.Ordinal);
        Assert.StartsWith("path:", devices.Single(d => d.Name == "B").Identity.PersistenceKey, StringComparison.Ordinal);
    }

    [Fact]
    public void Identity_UsesStablePathFingerprint_NotEnumerationIndex()
    {
        var path = @"\\?\HID#VID_AAAA&PID_BBBB&MI_00#9&stable";
        var id1 = HardwareIdentityFactory.FromObservation(FakeRaw(path, interfaceId: "MI_00"));
        var id2 = HardwareIdentityFactory.FromObservation(FakeRaw(path, interfaceId: "MI_00"));

        Assert.Equal(id1.LogicalId, id2.LogicalId);
        Assert.DoesNotContain("index", id1.LogicalId, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void TwoIdenticalDevices_DifferentSerials_RemainDistinct()
    {
        var a = FakeRaw(@"\\?\HID#1", serial: "S1", product: "WinWing MFD", manufacturer: "WinWing");
        var b = FakeRaw(@"\\?\HID#2", serial: "S2", product: "WinWing MFD", manufacturer: "WinWing");

        using var provider = CreateProvider([a, b]);
        var devices = provider.GetDevices();

        Assert.Equal(2, devices.Count);
        Assert.NotEqual(devices[0].Identity.LogicalId, devices[1].Identity.LogicalId);
    }

    [Fact]
    public void TwoIdenticalDevices_WithoutSerial_RemainDistinctByPath()
    {
        var a = FakeRaw(@"\\?\HID#path-a", serial: null, product: "WinWing MFD", manufacturer: "WinWing", interfaceId: "MI_00");
        var b = FakeRaw(@"\\?\HID#path-b", serial: null, product: "WinWing MFD", manufacturer: "WinWing", interfaceId: "MI_00");

        using var provider = CreateProvider([a, b]);
        Assert.Equal(2, provider.GetDevices().Count);
        Assert.NotEqual(provider.GetDevices()[0].Id, provider.GetDevices()[1].Id);
    }

    [Fact]
    public void MultipleInterfaces_AreNotMerged()
    {
        var i0 = FakeRaw(@"\\?\HID#VID_ABCD&PID_0001&MI_00#x", interfaceId: "MI_00", product: "WINCTRL MFD", manufacturer: "WinWing");
        var i1 = FakeRaw(@"\\?\HID#VID_ABCD&PID_0001&MI_01#y", interfaceId: "MI_01", product: "WINCTRL MFD", manufacturer: "WinWing", usage: 0x0005);

        using var provider = CreateProvider([i0, i1]);
        Assert.Equal(2, provider.DeviceCount);
    }

    [Fact]
    public void Capabilities_RemainPartial_NeverInvent44Buttons()
    {
        var raw = FakeRaw(@"\\?\HID#mfd", product: "WinWing MFD", manufacturer: "WinWing", inputLen: 64);
        using var provider = CreateProvider([raw]);
        var caps = Assert.Single(provider.GetDevices()).Capabilities;

        Assert.Null(caps.ButtonCount);
        Assert.Null(caps.AxisCount);
        Assert.Null(caps.ThreePositionSwitchCount);
        Assert.True(caps.SupportsInputReports);
        Assert.Equal(HardwareCapabilityKnowledge.Partial, caps.Knowledge);
        Assert.Contains(caps.Notes, n => n.Contains("input-report-length:64", StringComparison.Ordinal));
    }

    [Fact]
    public void ReportLengths_AreProjected()
    {
        var raw = FakeRaw(@"\\?\HID#r", inputLen: 32, outputLen: 8, featureLen: 4);
        using var provider = CreateProvider([raw]);
        var id = Assert.Single(provider.GetDevices()).Identity;

        Assert.Equal(32, id.InputReportLength);
        Assert.Equal(8, id.OutputReportLength);
        Assert.Equal(4, id.FeatureReportLength);
    }

    [Fact]
    public void Classification_Irrelevant_ForUnrelatedHid()
    {
        var raw = FakeRaw(@"\\?\HID#g", product: "Random Keyboard", manufacturer: "ACME");
        using var provider = CreateProvider([raw]);
        var device = Assert.Single(provider.GetDevices());

        Assert.Equal(HardwareClassification.IrrelevantHid, device.Classification);
        Assert.False(device.IsMfdCandidate);
    }

    [Fact]
    public void Classification_PhysicalMfd_ForCarrierAceVidPid_WithoutInventingConfirmed()
    {
        var raw = FakeRaw(
            @"\\?\HID#m",
            vid: 0x4098,
            pid: 0xBEE0,
            product: "WINCTRL CarrierAce MFD C",
            manufacturer: "Winwing",
            inputLen: 14);
        using var provider = CreateProvider([raw]);
        var device = Assert.Single(provider.GetDevices());

        Assert.Equal(HardwareClassification.PhysicalMfd, device.Classification);
        Assert.True(device.IsMfdCandidate);
        Assert.NotEqual(HardwareClassification.Confirmed, device.Classification);
        Assert.Contains("Physical", device.Status, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Classification_WinWingNameAlone_IsSimulationPeripheral()
    {
        var raw = FakeRaw(@"\\?\HID#m", product: "WinWing MFD", manufacturer: "WinWing");
        using var provider = CreateProvider([raw]);
        var device = Assert.Single(provider.GetDevices());

        Assert.Equal(HardwareClassification.SimulationPeripheral, device.Classification);
        Assert.False(device.IsMfdCandidate);
    }

    [Fact]
    public void Refresh_Manual_ClearsPendingAndUpdatesSnapshot()
    {
        var source = new MutableHidSource([]);
        using var provider = new HidHardwareProvider(source, _classifier);
        Assert.Empty(provider.GetDevices());

        source.Set([FakeRaw(@"\\?\HID#new", product: "Pad")]);
        provider.Refresh();

        Assert.Single(provider.GetDevices());
        Assert.False(provider.HasPendingHardwareChange);
        Assert.NotNull(provider.LastRefreshUtc);
    }

    [Fact]
    public void HotPlug_Connect_Disconnect_Reconnect_NoDuplicate()
    {
        var source = new MutableHidSource([]);
        using var provider = new HidHardwareProvider(source, _classifier);
        var changes = 0;
        provider.DevicesChanged += (_, _) => Interlocked.Increment(ref changes);

        var device = FakeRaw(@"\\?\HID#plug", serial: "PLUG1", product: "WinWing MFD", manufacturer: "WinWing");
        source.Set([device]);
        source.RaiseChanged();
        Assert.Single(provider.GetDevices());
        Assert.True(provider.HasPendingHardwareChange);

        source.Set([]);
        source.RaiseChanged();
        Assert.Empty(provider.GetDevices());

        source.Set([device]);
        source.RaiseChanged();
        Assert.Single(provider.GetDevices());
        Assert.Equal("PLUG1", provider.GetDevices()[0].Identity.SerialNumber);

        var before = changes;
        source.RaiseChanged(); // unchanged
        Assert.Equal(before, changes);
    }

    [Fact]
    public void Snapshot_IsAtomic_AndDedupesSameLogicalId()
    {
        var dup = FakeRaw(@"\\?\HID#same", serial: "ONE", product: "Dup");
        using var provider = CreateProvider([dup, dup]);
        Assert.Single(provider.GetDevices());
    }

    [Fact]
    public void PropertyError_IsIsolated_AndDoesNotDropDevice()
    {
        var raw = FakeRaw(@"\\?\HID#err", product: "Flaky", accessible: false, accessError: "report-length: IOException");
        using var provider = CreateProvider([raw]);
        var device = Assert.Single(provider.GetDevices());

        Assert.Equal("report-length: IOException", device.ReadError);
        Assert.Equal(HardwareConnectionStatus.Faulted, device.ConnectionStatus);
        Assert.Equal(1, provider.LastErrorCount);
    }

    [Fact]
    public void GlobalEnumerateError_YieldsEmpty_WithGlobalError()
    {
        var source = new MutableHidSource([]);
        source.FailWith(new InvalidOperationException("library unavailable"));
        using var provider = new HidHardwareProvider(source, _classifier);

        Assert.Empty(provider.GetDevices());
        Assert.Contains("library unavailable", provider.LastGlobalError, StringComparison.Ordinal);
    }

    [Fact]
    public void Dispose_UnsubscribesAndIsIdempotent()
    {
        var source = new MutableHidSource([FakeRaw(@"\\?\HID#d")]);
        var provider = new HidHardwareProvider(source, _classifier);
        provider.Dispose();
        provider.Dispose();
        Assert.Throws<ObjectDisposedException>(() => provider.Refresh());
    }

    [Fact]
    public void ConcurrentRefresh_DoesNotThrow()
    {
        var source = new MutableHidSource([FakeRaw(@"\\?\HID#c", product: "Concurrent")]);
        using var provider = new HidHardwareProvider(source, _classifier);

        Parallel.For(0, 32, _ => provider.Refresh());
        Assert.Single(provider.GetDevices());
    }

    [Fact]
    public void NoEventEmission_OrContinuousRead_OutsideParserAndInputBoundary()
    {
        // 005.3: Parsing/ may decode Report ID 0x01 into CarrierAceState.
        // 009.2: Input/ may emit HardwareInputEvent and ReadAsync continuously.
        // Discovery / provider / DI must still not emit hardware events or open a read loop.
        var repoRoot = FindRepoRoot();
        var hardwareDir = Path.Combine(repoRoot, "src", "MFDConnect.Hardware");
        var sources = Directory.GetFiles(hardwareDir, "*.cs", SearchOption.AllDirectories)
            .Where(p => !p.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}", StringComparison.OrdinalIgnoreCase)
                && !p.Contains($"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}", StringComparison.OrdinalIgnoreCase))
            .ToArray();

        foreach (var source in sources)
        {
            var text = File.ReadAllText(source);
            var relative = Path.GetRelativePath(hardwareDir, source);
            var isParser = relative.StartsWith($"Parsing{Path.DirectorySeparatorChar}", StringComparison.OrdinalIgnoreCase);
            var isInput = relative.StartsWith($"Input{Path.DirectorySeparatorChar}", StringComparison.OrdinalIgnoreCase);

            if (!isInput)
            {
                Assert.DoesNotContain("ButtonPressedEvent", text, StringComparison.Ordinal);
                Assert.DoesNotContain("AxisChangedEvent", text, StringComparison.Ordinal);
                Assert.DoesNotContain("SwitchPositionChangedEvent", text, StringComparison.Ordinal);
                Assert.DoesNotContain("EncoderSteppedEvent", text, StringComparison.Ordinal);
            }

            Assert.DoesNotContain("IFunctionBindingResolver", text, StringComparison.Ordinal);
            Assert.DoesNotContain("SimConnect", text, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("CreateFile", text, StringComparison.Ordinal);
            Assert.DoesNotContain("HidD_", text, StringComparison.Ordinal);
            Assert.DoesNotContain("HidDeviceInputReceiver", text, StringComparison.Ordinal);

            if (!isParser && !isInput)
            {
                Assert.DoesNotContain("ReadAsync", text, StringComparison.Ordinal);
            }
        }
    }

    [Fact]
    public void HardwareProject_ReferencesHidSharp_OnlySharedProject()
    {
        var repoRoot = FindRepoRoot();
        var csproj = Path.Combine(repoRoot, "src", "MFDConnect.Hardware", "MFDConnect.Hardware.csproj");
        var text = File.ReadAllText(csproj);

        Assert.Contains("HidSharp", text, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("2.6.4", text, StringComparison.Ordinal);
        Assert.Contains("MFDConnect.Shared", text, StringComparison.Ordinal);
        Assert.DoesNotContain("MFDConnect.UI", text, StringComparison.Ordinal);
        Assert.DoesNotContain("MFDConnect.SimConnect", text, StringComparison.Ordinal);
        Assert.DoesNotContain("MFDConnect.Core", text, StringComparison.Ordinal);
    }

    private HidHardwareProvider CreateProvider(IReadOnlyList<RawHidDeviceObservation> devices) =>
        new(new MutableHidSource(devices), _classifier);

    private static RawHidDeviceObservation FakeRaw(
        string path,
        ushort? vid = 0x1234,
        ushort? pid = 0x5678,
        string? serial = null,
        string? manufacturer = "Generic",
        string? product = "HID Device",
        string? interfaceId = null,
        ushort? usagePage = 0x0001,
        ushort? usage = 0x0004,
        int? inputLen = 64,
        int? outputLen = null,
        int? featureLen = null,
        bool accessible = true,
        string? accessError = null) =>
        new(
            DevicePath: path,
            VendorId: vid,
            ProductId: pid,
            ReleaseNumber: 0x0100,
            Manufacturer: manufacturer,
            ProductName: product,
            SerialNumber: serial,
            InterfaceId: interfaceId ?? HidDevicePathParser_Try(path),
            UsagePage: usagePage,
            Usage: usage,
            InputReportLength: inputLen,
            OutputReportLength: outputLen,
            FeatureReportLength: featureLen,
            IsAccessible: accessible,
            AccessError: accessError);

    private static string? HidDevicePathParser_Try(string path)
    {
        // Mirror MI extraction for tests that omit interfaceId.
        var idx = path.IndexOf("&MI_", StringComparison.OrdinalIgnoreCase);
        if (idx < 0)
        {
            return null;
        }

        return path.Substring(idx + 1, 5).ToUpperInvariant();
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

    private sealed class MutableHidSource : IHidEnumerationSource
    {
        private readonly object _gate = new();
        private IReadOnlyList<RawHidDeviceObservation> _devices;
        private Exception? _error;

        public MutableHidSource(IReadOnlyList<RawHidDeviceObservation> devices) => _devices = devices;

        public event EventHandler? TopologyChanged;

        public void Set(IReadOnlyList<RawHidDeviceObservation> devices)
        {
            lock (_gate)
            {
                _devices = devices;
                _error = null;
            }
        }

        public void FailWith(Exception error)
        {
            lock (_gate)
            {
                _error = error;
            }
        }

        public void RaiseChanged() => TopologyChanged?.Invoke(this, EventArgs.Empty);

        public IReadOnlyList<RawHidDeviceObservation> Enumerate()
        {
            lock (_gate)
            {
                if (_error is not null)
                {
                    throw _error;
                }

                return _devices;
            }
        }

        public void Dispose()
        {
        }
    }
}
