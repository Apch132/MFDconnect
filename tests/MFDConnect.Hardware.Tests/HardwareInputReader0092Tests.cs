using System.Threading.Channels;
using MFDConnect.Core.Hardware;
using MFDConnect.Hardware.DependencyInjection;
using MFDConnect.Hardware.Input;
using MFDConnect.Hardware.Parsing;
using MFDConnect.Shared;
using MFDConnect.Shared.Contracts;
using MFDConnect.Shared.Models.Hardware;
using Microsoft.Extensions.DependencyInjection;

namespace MFDConnect.Hardware.Tests;

public sealed class HardwareInputReader0092Tests
{
    [Fact]
    public void ProductInfo_Is_0_9_2()
    {
        Assert.Equal("2.0.0", ProductInfo.Version);
    }

    [Fact]
    public void AddMfdHardwareInputReading_RegistersHostAndParser()
    {
        var services = new ServiceCollection();
        services.AddSingleton<IHardwareProvider>(new StaticHardwareProvider([]));
        services.AddSingleton<IHardwareInputBus, HardwareInputBus>();
        services.AddSingleton<ICarrierAceStateDiffer, CarrierAceStateDiffer>();
        services.AddMfdHardwareInputReading();

        Assert.Contains(services, d => d.ServiceType == typeof(IHardwareInputReaderHost));
        Assert.Contains(services, d => d.ServiceType == typeof(CarrierAceParser));
        Assert.Contains(services, d => d.ServiceType == typeof(IHidReportStreamFactory));
    }

    [Fact]
    public async Task Reader_Connect_Then_Disconnect_OnStop()
    {
        await using var harness = await ReaderHarness.CreateAsync(IdleReport());
        var connected = await harness.WaitForAsync(e => e is DeviceConnectedEvent, TimeSpan.FromSeconds(2));
        Assert.IsType<DeviceConnectedEvent>(connected);
        Assert.Equal(HardwareRuntimeState.Ready, harness.Reader.State);

        await harness.Reader.StopAsync(CancellationToken.None);
        Assert.Contains(harness.Events, e => e is DeviceDisconnectedEvent);
        Assert.Equal(HardwareRuntimeState.Stopped, harness.Reader.State);
    }

    [Fact]
    public async Task Reader_Press_And_Release_EmitsTransitions()
    {
        await using var harness = await ReaderHarness.CreateAsync(IdleReport());
        await harness.WaitForAsync(e => e is DeviceConnectedEvent, TimeSpan.FromSeconds(2));
        harness.Events.Clear();

        var pressed = IdleReport();
        SetHidButton(pressed, hidButton: 1, pressed: true);
        await harness.PushReportAsync(pressed);

        var press = await harness.WaitForAsync(e => e is ButtonPressedEvent, TimeSpan.FromSeconds(2));
        Assert.Equal(CarrierAceControlIds.Button(CarrierAceButton.Left1), ((ButtonPressedEvent)press).ControlId);

        await harness.PushReportAsync(IdleReport());
        var release = await harness.WaitForAsync(e => e is ButtonReleasedEvent, TimeSpan.FromSeconds(2));
        Assert.Equal(CarrierAceControlIds.Button(CarrierAceButton.Left1), ((ButtonReleasedEvent)release).ControlId);
    }

    [Fact]
    public async Task Reader_AntiRepeat_HeldButton_DoesNotRetrigger()
    {
        await using var harness = await ReaderHarness.CreateAsync(IdleReport());
        await harness.WaitForAsync(e => e is DeviceConnectedEvent, TimeSpan.FromSeconds(2));
        harness.Events.Clear();

        var pressed = IdleReport();
        SetHidButton(pressed, hidButton: 1, pressed: true);
        await harness.PushReportAsync(pressed);
        await harness.WaitForAsync(e => e is ButtonPressedEvent, TimeSpan.FromSeconds(2));
        harness.Events.Clear();

        await harness.PushReportAsync(pressed);
        await harness.PushReportAsync(pressed);
        await Task.Delay(150);

        Assert.DoesNotContain(harness.Events, e => e is ButtonPressedEvent);
    }

    [Fact]
    public async Task Reader_Axis_Publishes_OnSliderChange()
    {
        await using var harness = await ReaderHarness.CreateAsync(IdleReport());
        await harness.WaitForAsync(e => e is DeviceConnectedEvent, TimeSpan.FromSeconds(2));
        harness.Events.Clear();

        var report = IdleReport();
        report[8] = 0xFF;
        report[9] = 0xFF;
        await harness.PushReportAsync(report);

        var axis = Assert.IsType<AxisChangedEvent>(
            await harness.WaitForAsync(e => e is AxisChangedEvent, TimeSpan.FromSeconds(2)));
        Assert.Equal(CarrierAceControlIds.UnknownSliderField, axis.ControlId);
        Assert.Equal(1.0, axis.NormalizedValue, precision: 12);
    }

    [Fact]
    public async Task Reader_Switch_Publishes_OnPositionChange()
    {
        await using var harness = await ReaderHarness.CreateAsync(IdleReport());
        await harness.WaitForAsync(e => e is DeviceConnectedEvent, TimeSpan.FromSeconds(2));
        harness.Events.Clear();

        var report = IdleReport();
        SetHidButton(report, hidButton: 46, pressed: false); // mid off
        SetHidButton(report, hidButton: 47, pressed: true);  // up
        await harness.PushReportAsync(report);

        var sw = Assert.IsType<SwitchPositionChangedEvent>(
            await harness.WaitForAsync(e => e is SwitchPositionChangedEvent, TimeSpan.FromSeconds(2)));
        Assert.Equal(SwitchLogicalPosition.Position3, sw.Position);
        Assert.Equal(CarrierAceControlIds.SideSwitch, sw.ControlId);
    }

    [Fact]
    public async Task Reader_OpenFailure_PublishesFault()
    {
        var factory = new ScriptedStreamFactory(openSucceeds: false, openError: "access denied");
        var reader = new CarrierAceHardwareInputReader(
            "dev-fault",
            @"\\?\hid#fault",
            new CarrierAceParser(),
            new CarrierAceStateDiffer(),
            factory);

        var events = new List<HardwareInputEvent>();
        reader.InputReceived += (_, e) => events.Add(e);

        await reader.StartAsync(CancellationToken.None);
        await WaitUntilAsync(() => events.Any(e => e is DeviceFaultedEvent), TimeSpan.FromSeconds(2));

        var fault = Assert.IsType<DeviceFaultedEvent>(Assert.Single(events.OfType<DeviceFaultedEvent>()));
        Assert.Contains("access denied", fault.Error, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(HardwareRuntimeState.Faulted, reader.State);

        await reader.DisposeAsync();
    }

    [Fact]
    public async Task Host_Publishes_ToBus_And_SupportsMultipleReaders()
    {
        var factory = new ScriptedStreamFactory(openPaths:
        [
            @"\\?\hid#a",
            @"\\?\hid#b",
        ]);

        var provider = new StaticHardwareProvider(
        [
            CreateMfd("hid:dev-a", @"\\?\hid#a"),
            CreateMfd("hid:dev-b", @"\\?\hid#b"),
        ]);

        var bus = new HardwareInputBus();
        var busEvents = new System.Collections.Concurrent.ConcurrentBag<HardwareInputEvent>();
        bus.InputReceived += (_, e) => busEvents.Add(e);

        await using var host = new HardwareInputReaderHost(
            provider,
            new CarrierAceParser(),
            new CarrierAceStateDiffer(),
            factory,
            bus);

        await host.StartAsync();
        Assert.True(host.IsRunning);
        Assert.Equal(2, host.ActiveReaders.Count);

        await WaitUntilAsync(
            () => factory.TryGet(@"\\?\hid#a") is not null && factory.TryGet(@"\\?\hid#b") is not null,
            TimeSpan.FromSeconds(2));

        // Ensure reader loops are in ReadAsync before enqueueing reports.
        await Task.Delay(50);
        await factory.GetRequired(@"\\?\hid#a").WriteAsync(IdleReport());
        await factory.GetRequired(@"\\?\hid#b").WriteAsync(IdleReport());
        await WaitUntilAsync(
            () => busEvents.Count(e => e is DeviceConnectedEvent) >= 2,
            TimeSpan.FromSeconds(3));

        await host.StopAsync();
        Assert.False(host.IsRunning);
        Assert.Empty(host.ActiveReaders);

        // Second Start/Stop cycle — no leftover readers.
        while (!busEvents.IsEmpty)
        {
            busEvents.TryTake(out _);
        }

        await host.StartAsync();
        Assert.Equal(2, host.ActiveReaders.Count);
        await host.StopAsync();
        Assert.Empty(host.ActiveReaders);
    }

    [Fact]
    public void SelectCarrierAceDevices_PrefersReportLength14_And_IgnoresNonMfd()
    {
        var devices = new[]
        {
            CreateMfd("hid:unit", @"\\?\hid#short", inputLen: 8),
            CreateMfd("hid:unit", @"\\?\hid#full", inputLen: 14),
            CreateObserved(
                "hid:stick",
                @"\\?\hid#stick",
                HardwareClassification.SimulationPeripheral,
                isMfd: false),
        };

        var selected = HardwareInputReaderHost.SelectCarrierAceDevices(devices);
        var only = Assert.Single(selected);
        Assert.Equal("hid:unit", only.DeviceId);
        Assert.Equal(@"\\?\hid#full", only.Path);
    }

    [Fact]
    public async Task Host_DoesNotLeak_AcrossRepeatedStartStop()
    {
        var factory = new ScriptedStreamFactory(openPaths: [@"\\?\hid#loop"]);
        var provider = new StaticHardwareProvider([CreateMfd("hid:loop", @"\\?\hid#loop")]);
        var bus = new HardwareInputBus();

        await using var host = new HardwareInputReaderHost(
            provider,
            new CarrierAceParser(),
            new CarrierAceStateDiffer(),
            factory,
            bus);

        for (var i = 0; i < 5; i++)
        {
            await host.StartAsync();
            Assert.Single(host.ActiveReaders);
            await host.StopAsync();
            Assert.Empty(host.ActiveReaders);
        }
    }

    private static ObservedHardwareDevice CreateMfd(string logicalId, string path, int inputLen = 14) =>
        CreateObserved(logicalId, path, HardwareClassification.PhysicalMfd, isMfd: true, inputLen);

    private static ObservedHardwareDevice CreateObserved(
        string logicalId,
        string path,
        HardwareClassification classification,
        bool isMfd,
        int inputLen = 14)
    {
        var identity = new HardwareDeviceIdentity(
            LogicalId: logicalId,
            SystemPath: path,
            VendorId: 0x4098,
            ProductId: 0xBEE0,
            SerialNumber: "SN",
            ProductName: "WINCTRL CarrierAce MFD C",
            Manufacturer: "Winwing",
            InterfaceId: "0",
            CollectionInfo: null,
            Confidence: HardwareIdentityConfidence.High,
            InputReportLength: inputLen);

        return new ObservedHardwareDevice(
            Identity: identity,
            Name: identity.ProductName!,
            Manufacturer: identity.Manufacturer,
            Kind: "MFD",
            Classification: classification,
            ClassificationReason: "test",
            IsMfdCandidate: isMfd,
            IsPresent: true,
            ConnectionStatus: HardwareConnectionStatus.Present,
            Capabilities: HardwareCapabilities.Unknown,
            Status: "Present",
            ReadError: null,
            FirstObservedUtc: DateTimeOffset.UtcNow,
            LastObservedUtc: DateTimeOffset.UtcNow);
    }

    private static byte[] IdleReport() =>
    [
        0x01, 0x00, 0x00, 0x00, 0x00, 0x00, 0x20, 0x00,
        0x00, 0x80, 0x00, 0x00, 0x00, 0x00
    ];

    private static void SetHidButton(byte[] report, int hidButton, bool pressed)
    {
        var bitIndex = hidButton - 1;
        var byteIndex = 1 + (bitIndex / 8);
        var mask = (byte)(1 << (bitIndex % 8));
        if (pressed)
        {
            report[byteIndex] |= mask;
        }
        else
        {
            report[byteIndex] = (byte)(report[byteIndex] & ~mask);
        }
    }

    private static async Task WaitUntilAsync(Func<bool> condition, TimeSpan timeout)
    {
        var start = DateTime.UtcNow;
        while (!condition())
        {
            if (DateTime.UtcNow - start > timeout)
            {
                throw new TimeoutException("Condition not met in time.");
            }

            await Task.Delay(20);
        }
    }

    private sealed class ReaderHarness : IAsyncDisposable
    {
        private ReaderHarness(
            CarrierAceHardwareInputReader reader,
            ScriptedHidReportStream stream,
            List<HardwareInputEvent> events)
        {
            Reader = reader;
            Stream = stream;
            Events = events;
        }

        public CarrierAceHardwareInputReader Reader { get; }

        public ScriptedHidReportStream Stream { get; }

        public List<HardwareInputEvent> Events { get; }

        public static async Task<ReaderHarness> CreateAsync(byte[] initialReport)
        {
            var stream = new ScriptedHidReportStream();
            var factory = new ScriptedStreamFactory(stream);
            var reader = new CarrierAceHardwareInputReader(
                "hid:test",
                @"\\?\hid#test",
                new CarrierAceParser(),
                new CarrierAceStateDiffer(),
                factory);

            var events = new List<HardwareInputEvent>();
            reader.InputReceived += (_, e) =>
            {
                lock (events)
                {
                    events.Add(e);
                }
            };

            await reader.StartAsync(CancellationToken.None);
            await stream.WriteAsync(initialReport);
            return new ReaderHarness(reader, stream, events);
        }

        public Task PushReportAsync(byte[] report) => Stream.WriteAsync(report);

        public async Task<HardwareInputEvent> WaitForAsync(
            Func<HardwareInputEvent, bool> predicate,
            TimeSpan timeout)
        {
            var start = DateTime.UtcNow;
            while (DateTime.UtcNow - start <= timeout)
            {
                lock (Events)
                {
                    var match = Events.FirstOrDefault(predicate);
                    if (match is not null)
                    {
                        return match;
                    }
                }

                await Task.Delay(20);
            }

            throw new TimeoutException("Expected hardware event not observed.");
        }

        public async ValueTask DisposeAsync() => await Reader.DisposeAsync();
    }

    private sealed class ScriptedHidReportStream : IHidReportStream
    {
        private readonly Channel<byte[]> _channel = Channel.CreateUnbounded<byte[]>(
            new UnboundedChannelOptions { SingleReader = true, SingleWriter = false });

        private bool _disposed;

        public async Task WriteAsync(byte[] report)
        {
            var copy = report.ToArray();
            await _channel.Writer.WriteAsync(copy);
        }

        public async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken)
        {
            ObjectDisposedException.ThrowIf(_disposed, this);

            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            timeout.CancelAfter(50);
            try
            {
                var report = await _channel.Reader.ReadAsync(timeout.Token).ConfigureAwait(false);
                var count = Math.Min(buffer.Length, report.Length);
                report.AsSpan(0, count).CopyTo(buffer.Span);
                return count;
            }
            catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
            {
                return 0;
            }
        }

        public ValueTask DisposeAsync()
        {
            _disposed = true;
            _channel.Writer.TryComplete();
            return ValueTask.CompletedTask;
        }
    }

    private sealed class ScriptedStreamFactory : IHidReportStreamFactory
    {
        private readonly HashSet<string> _allowedPaths;
        private readonly Dictionary<string, ScriptedHidReportStream> _open = new(StringComparer.OrdinalIgnoreCase);
        private readonly bool _openSucceeds;
        private readonly string? _openError;
        private readonly ScriptedHidReportStream? _single;

        public ScriptedStreamFactory(ScriptedHidReportStream single)
        {
            _single = single;
            _allowedPaths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            _openSucceeds = true;
        }

        public ScriptedStreamFactory(IEnumerable<string> openPaths)
        {
            _allowedPaths = new HashSet<string>(openPaths, StringComparer.OrdinalIgnoreCase);
            _openSucceeds = true;
        }

        public ScriptedStreamFactory(bool openSucceeds, string? openError)
        {
            _allowedPaths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            _openSucceeds = openSucceeds;
            _openError = openError;
        }

        public ScriptedHidReportStream? TryGet(string devicePath) =>
            _open.TryGetValue(devicePath, out var stream) ? stream : null;

        public ScriptedHidReportStream GetRequired(string devicePath) =>
            TryGet(devicePath) ?? throw new InvalidOperationException($"Stream not open: {devicePath}");

        public bool TryOpen(string devicePath, out IHidReportStream? stream, out string? error)
        {
            if (!_openSucceeds)
            {
                stream = null;
                error = _openError ?? "open failed";
                return false;
            }

            if (_single is not null)
            {
                stream = _single;
                error = null;
                return true;
            }

            if (!_allowedPaths.Contains(devicePath))
            {
                stream = null;
                error = "path not scripted";
                return false;
            }

            var created = new ScriptedHidReportStream();
            _open[devicePath] = created;
            stream = created;
            error = null;
            return true;
        }
    }

    private sealed class StaticHardwareProvider : IHardwareProvider
    {
        private IReadOnlyList<ObservedHardwareDevice> _devices;

        public StaticHardwareProvider(IReadOnlyList<ObservedHardwareDevice> devices)
        {
            _devices = devices;
        }

        public event EventHandler? DevicesChanged;

        public bool HasPendingHardwareChange => false;

        public int DeviceCount => _devices.Count;

        public int MfdCandidateCount => _devices.Count(d => d.IsMfdCandidate);

        public IReadOnlyList<ObservedHardwareDevice> GetDevices() => _devices;

        public void Refresh()
        {
        }

        public void Replace(IReadOnlyList<ObservedHardwareDevice> devices)
        {
            _devices = devices;
            DevicesChanged?.Invoke(this, EventArgs.Empty);
        }
    }
}
