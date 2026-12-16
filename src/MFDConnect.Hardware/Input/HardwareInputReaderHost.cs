using MFDConnect.Hardware.Parsing;
using MFDConnect.Shared.Contracts;
using MFDConnect.Shared.Models.Hardware;

namespace MFDConnect.Hardware.Input;

/// <summary>
/// Discovers CarrierAce MFD units, runs one <see cref="IHardwareInputReader"/> per device,
/// and publishes all transitions to <see cref="IHardwareInputBus"/> (009.2).
/// </summary>
public sealed class HardwareInputReaderHost : IHardwareInputReaderHost
{
    private readonly IHardwareProvider _hardware;
    private readonly CarrierAceParser _parser;
    private readonly ICarrierAceStateDiffer _differ;
    private readonly IHidReportStreamFactory _streamFactory;
    private readonly IHardwareInputBus _bus;
    private readonly object _gate = new();

    private readonly Dictionary<string, ReaderEntry> _readers = new(StringComparer.OrdinalIgnoreCase);
    private bool _running;
    private bool _disposed;

    public HardwareInputReaderHost(
        IHardwareProvider hardware,
        CarrierAceParser parser,
        ICarrierAceStateDiffer differ,
        IHidReportStreamFactory streamFactory,
        IHardwareInputBus bus)
    {
        _hardware = hardware ?? throw new ArgumentNullException(nameof(hardware));
        _parser = parser ?? throw new ArgumentNullException(nameof(parser));
        _differ = differ ?? throw new ArgumentNullException(nameof(differ));
        _streamFactory = streamFactory ?? throw new ArgumentNullException(nameof(streamFactory));
        _bus = bus ?? throw new ArgumentNullException(nameof(bus));
    }

    public IReadOnlyList<IHardwareInputReader> ActiveReaders
    {
        get
        {
            lock (_gate)
            {
                return _readers.Values.Select(e => e.Reader).ToArray();
            }
        }
    }

    public bool IsRunning
    {
        get
        {
            lock (_gate)
            {
                return _running;
            }
        }
    }

    public async Task StartAsync(CancellationToken cancellationToken = default)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        cancellationToken.ThrowIfCancellationRequested();

        lock (_gate)
        {
            if (_running)
            {
                return;
            }

            _running = true;
            _hardware.DevicesChanged += OnDevicesChanged;
        }

        await ReconcileReadersAsync(cancellationToken).ConfigureAwait(false);
    }

    public async Task StopAsync(CancellationToken cancellationToken = default)
    {
        List<ReaderEntry> entries;
        lock (_gate)
        {
            if (!_running && _readers.Count == 0)
            {
                return;
            }

            _running = false;
            _hardware.DevicesChanged -= OnDevicesChanged;
            entries = _readers.Values.ToList();
            _readers.Clear();
        }

        foreach (var entry in entries)
        {
            entry.Reader.InputReceived -= entry.Handler;
            try
            {
                await entry.Reader.StopAsync(cancellationToken).ConfigureAwait(false);
            }
            catch
            {
                // Best-effort stop.
            }

            try
            {
                await entry.Reader.DisposeAsync().ConfigureAwait(false);
            }
            catch
            {
                // Best-effort dispose.
            }
        }
    }

    public async ValueTask DisposeAsync()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        await StopAsync(CancellationToken.None).ConfigureAwait(false);
    }

    private void OnDevicesChanged(object? sender, EventArgs e)
    {
        if (_disposed)
        {
            return;
        }

        bool running;
        lock (_gate)
        {
            running = _running;
        }

        if (!running)
        {
            return;
        }

        _ = Task.Run(async () =>
        {
            try
            {
                await ReconcileReadersAsync(CancellationToken.None).ConfigureAwait(false);
            }
            catch
            {
                // Topology reconcile must never crash the process.
            }
        });
    }

    private async Task ReconcileReadersAsync(CancellationToken cancellationToken)
    {
        var targets = SelectCarrierAceDevices(_hardware.GetDevices());

        List<ReaderEntry> toStop;
        List<(string DeviceId, string Path)> toStart;

        lock (_gate)
        {
            if (!_running)
            {
                return;
            }

            var desired = targets.ToDictionary(t => t.DeviceId, t => t.Path, StringComparer.OrdinalIgnoreCase);
            toStop = _readers
                .Where(kv => !desired.ContainsKey(kv.Key))
                .Select(kv => kv.Value)
                .ToList();

            foreach (var entry in toStop)
            {
                _readers.Remove(entry.Reader.DeviceId);
            }

            toStart = desired
                .Where(kv => !_readers.ContainsKey(kv.Key))
                .Select(kv => (kv.Key, kv.Value))
                .ToList();
        }

        foreach (var entry in toStop)
        {
            entry.Reader.InputReceived -= entry.Handler;
            try
            {
                await entry.Reader.StopAsync(cancellationToken).ConfigureAwait(false);
                await entry.Reader.DisposeAsync().ConfigureAwait(false);
            }
            catch
            {
                // Best-effort.
            }
        }

        foreach (var (deviceId, path) in toStart)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var reader = new CarrierAceHardwareInputReader(
                deviceId,
                path,
                _parser,
                _differ,
                _streamFactory);

            EventHandler<HardwareInputEvent> handler = (_, evt) => _bus.Publish(evt);
            reader.InputReceived += handler;

            lock (_gate)
            {
                if (!_running || _readers.ContainsKey(deviceId))
                {
                    reader.InputReceived -= handler;
                    _ = reader.DisposeAsync();
                    continue;
                }

                _readers[deviceId] = new ReaderEntry(reader, handler);
            }

            try
            {
                await reader.StartAsync(cancellationToken).ConfigureAwait(false);
            }
            catch (Exception ex)
            {
                _bus.Publish(new DeviceFaultedEvent(
                    deviceId,
                    DateTimeOffset.UtcNow,
                    SequenceNumber: null,
                    Source: CarrierAceHardwareInputReader.EventSource,
                    Error: $"{ex.GetType().Name}: {ex.Message}"));

                lock (_gate)
                {
                    _readers.Remove(deviceId);
                }

                reader.InputReceived -= handler;
                try
                {
                    await reader.DisposeAsync().ConfigureAwait(false);
                }
                catch
                {
                    // ignore
                }
            }
        }
    }

    /// <summary>
    /// Selects openable physical MFD units (PhysicalMfd / Confirmed with a system path).
    /// Prefers the measured CarrierAce input report length when multiple interfaces appear.
    /// </summary>
    public static IReadOnlyList<(string DeviceId, string Path)> SelectCarrierAceDevices(
        IReadOnlyList<ObservedHardwareDevice> devices)
    {
        var candidates = devices
            .Where(d => d.IsPresent)
            .Where(d =>
                d.Classification is HardwareClassification.PhysicalMfd or HardwareClassification.Confirmed)
            .Where(d => !string.IsNullOrWhiteSpace(d.Identity.SystemPath))
            .ToList();

        return candidates
            .GroupBy(d => d.Identity.LogicalId, StringComparer.OrdinalIgnoreCase)
            .Select(g =>
            {
                var best = g
                    .OrderByDescending(d => d.Identity.InputReportLength == CarrierAceParser.ReportLength)
                    .ThenBy(d => d.Identity.SystemPath, StringComparer.OrdinalIgnoreCase)
                    .First();
                return (best.Identity.LogicalId, best.Identity.SystemPath!);
            })
            .OrderBy(t => t.Item1, StringComparer.OrdinalIgnoreCase)
            .ToArray();
    }

    private sealed record ReaderEntry(
        CarrierAceHardwareInputReader Reader,
        EventHandler<HardwareInputEvent> Handler);
}
