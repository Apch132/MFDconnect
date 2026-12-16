using System.Diagnostics;
using MFDConnect.Hardware.Discovery;
using MFDConnect.Shared.Contracts;
using MFDConnect.Shared.Models.Hardware;

namespace MFDConnect.Hardware;

/// <summary>
/// Real HID discovery provider (005.1). Enumerates / identifies / classifies devices.
/// Does not read input reports, parse buttons/axis/switch, or resolve bindings.
/// </summary>
public sealed class HidHardwareProvider : IHardwareProvider, IHardwareDiscoveryDiagnostics, IDisposable
{
    public const string ProviderName = "HidSharp";
    public const string HidSharpPackageVersion = "2.6.4";

    private readonly IHidEnumerationSource _source;
    private readonly IHardwareDeviceClassifier _classifier;
    private readonly object _gate = new();
    private readonly Dictionary<string, DateTimeOffset> _firstSeenByLogicalId = new(StringComparer.Ordinal);
    private IReadOnlyList<ObservedHardwareDevice> _devices = [];
    private bool _hasPendingHardwareChange;
    private bool _disposed;
    private bool _refreshInProgress;
    private string? _lastGlobalError;
    private DateTimeOffset? _lastRefreshUtc;
    private TimeSpan _lastEnumerationDuration;
    private int _lastErrorCount;
    private int _lastChangeCount;

    public HidHardwareProvider(IHidEnumerationSource source, IHardwareDeviceClassifier classifier)
    {
        _source = source ?? throw new ArgumentNullException(nameof(source));
        _classifier = classifier ?? throw new ArgumentNullException(nameof(classifier));
        _source.TopologyChanged += OnTopologyChanged;
        Refresh();
    }

    public event EventHandler? DevicesChanged;

    public string LibraryName => ProviderName;

    public string LibraryVersion => HidSharpPackageVersion;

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

    public string? LastGlobalError
    {
        get
        {
            lock (_gate)
            {
                return _lastGlobalError;
            }
        }
    }

    public DateTimeOffset? LastRefreshUtc
    {
        get
        {
            lock (_gate)
            {
                return _lastRefreshUtc;
            }
        }
    }

    public TimeSpan LastEnumerationDuration
    {
        get
        {
            lock (_gate)
            {
                return _lastEnumerationDuration;
            }
        }
    }

    public int LastErrorCount
    {
        get
        {
            lock (_gate)
            {
                return _lastErrorCount;
            }
        }
    }

    public int LastChangeCount
    {
        get
        {
            lock (_gate)
            {
                return _lastChangeCount;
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

    public void Refresh() => TryRefresh(markPending: false);

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _source.TopologyChanged -= OnTopologyChanged;
        _source.Dispose();
    }

    private void OnTopologyChanged(object? sender, EventArgs e)
    {
        if (_disposed)
        {
            return;
        }

        TryRefresh(markPending: true);
    }

    private void TryRefresh(bool markPending)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);

        lock (_gate)
        {
            if (_refreshInProgress)
            {
                // Coalesce concurrent refresh (manual + hot-plug).
                return;
            }

            _refreshInProgress = true;
        }

        try
        {
            RefreshCore(markPending);
        }
        finally
        {
            lock (_gate)
            {
                _refreshInProgress = false;
            }
        }
    }

    private void RefreshCore(bool markPending)
    {
        var sw = Stopwatch.StartNew();
        string? globalError = null;
        IReadOnlyList<RawHidDeviceObservation> raw;
        try
        {
            raw = _source.Enumerate();
        }
        catch (Exception ex)
        {
            globalError = $"{ex.GetType().Name}: {ex.Message}";
            raw = [];
        }

        sw.Stop();
        var now = DateTimeOffset.UtcNow;
        var built = BuildObserved(raw, now, out var errorCount);
        var changed = false;
        var raise = false;

        lock (_gate)
        {
            changed = !SnapshotsEqual(_devices, built);
            if (changed)
            {
                _devices = built;
                _lastChangeCount++;
            }

            if (markPending && changed)
            {
                _hasPendingHardwareChange = true;
            }
            else if (!markPending)
            {
                _hasPendingHardwareChange = false;
            }

            _lastGlobalError = globalError;
            _lastRefreshUtc = now;
            _lastEnumerationDuration = sw.Elapsed;
            _lastErrorCount = errorCount + (globalError is null ? 0 : 1);

            // Manual refresh always notifies (status / timestamps). Hot-plug only on real change.
            raise = changed || !markPending;
        }

        if (raise)
        {
            DevicesChanged?.Invoke(this, EventArgs.Empty);
        }
    }

    private IReadOnlyList<ObservedHardwareDevice> BuildObserved(
        IReadOnlyList<RawHidDeviceObservation> raw,
        DateTimeOffset now,
        out int errorCount)
    {
        errorCount = 0;
        var list = new List<ObservedHardwareDevice>(raw.Count);
        var seenKeys = new HashSet<string>(StringComparer.Ordinal);

        foreach (var observation in raw)
        {
            if (!string.IsNullOrWhiteSpace(observation.AccessError))
            {
                errorCount++;
            }

            var identity = HardwareIdentityFactory.FromObservation(observation);
            if (!seenKeys.Add(identity.LogicalId))
            {
                // Duplicate enumeration row — keep first, do not invent a merge.
                continue;
            }

            if (!_firstSeenByLogicalId.TryGetValue(identity.LogicalId, out var firstSeen))
            {
                firstSeen = now;
                _firstSeenByLogicalId[identity.LogicalId] = firstSeen;
            }

            var capabilities = BuildCapabilities(observation);
            var draft = new ObservedHardwareDevice(
                Identity: identity,
                Name: identity.ProductName ?? identity.LogicalId,
                Manufacturer: identity.Manufacturer,
                Kind: "HID",
                Classification: HardwareClassification.IrrelevantHid,
                ClassificationReason: "Pending classification",
                IsMfdCandidate: false,
                IsPresent: true,
                ConnectionStatus: observation.IsAccessible
                    ? HardwareConnectionStatus.Present
                    : HardwareConnectionStatus.Faulted,
                Capabilities: capabilities,
                Status: observation.IsAccessible ? "Present" : "Present (property errors)",
                ReadError: observation.AccessError,
                FirstObservedUtc: firstSeen,
                LastObservedUtc: now);

            var classification = _classifier.Classify(draft);
            list.Add(draft with
            {
                Classification = classification.Classification,
                ClassificationReason = classification.Reason,
                IsMfdCandidate = classification.IsMfdCandidate,
                Kind = KindFor(classification.Classification),
                Status = BuildStatus(classification, observation),
            });
        }

        // Prune first-seen for devices that disappeared (identity may return with new path).
        var presentIds = list.Select(d => d.Identity.LogicalId).ToHashSet(StringComparer.Ordinal);
        foreach (var key in _firstSeenByLogicalId.Keys.Where(k => !presentIds.Contains(k)).ToArray())
        {
            _firstSeenByLogicalId.Remove(key);
        }

        return list
            .OrderBy(d => d.Identity.VendorId ?? ushort.MaxValue)
            .ThenBy(d => d.Identity.ProductId ?? ushort.MaxValue)
            .ThenBy(d => d.Name, StringComparer.OrdinalIgnoreCase)
            .ThenBy(d => d.Identity.LogicalId, StringComparer.Ordinal)
            .ToArray();
    }

    private static HardwareCapabilities BuildCapabilities(RawHidDeviceObservation observation)
    {
        var notes = new List<string> { "observed-from-hid-enumeration" };
        if (observation.InputReportLength is not null)
        {
            notes.Add($"input-report-length:{observation.InputReportLength}");
        }

        if (observation.OutputReportLength is not null)
        {
            notes.Add($"output-report-length:{observation.OutputReportLength}");
        }

        if (observation.FeatureReportLength is not null)
        {
            notes.Add($"feature-report-length:{observation.FeatureReportLength}");
        }

        // Never invent Buttons=44 / Axes=1 / Switch=1 from product intent alone.
        return new HardwareCapabilities(
            ButtonCount: null,
            AxisCount: null,
            ThreePositionSwitchCount: null,
            SupportsInputReports: observation.InputReportLength is > 0,
            SupportsOutputReports: observation.OutputReportLength is > 0,
            Knowledge: HardwareCapabilityKnowledge.Partial,
            Notes: notes);
    }

    private static string BuildStatus(
        HardwareClassificationResult classification,
        RawHidDeviceObservation observation)
    {
        if (!observation.IsAccessible)
        {
            return "Present · property errors";
        }

        return classification.Classification switch
        {
            HardwareClassification.Confirmed => "Present · Confirmed MFD",
            HardwareClassification.PhysicalMfd => "Present · Physical MFD",
            HardwareClassification.SimulationPeripheral => "Present · Simulation peripheral",
            HardwareClassification.Unsupported => "Unsupported",
            _ => "Present · Irrelevant HID",
        };
    }

    private static string KindFor(HardwareClassification classification) =>
        classification switch
        {
            HardwareClassification.Confirmed or HardwareClassification.PhysicalMfd => "MFD",
            HardwareClassification.SimulationPeripheral => "Simulation",
            _ => "HID",
        };

    private static bool SnapshotsEqual(
        IReadOnlyList<ObservedHardwareDevice> left,
        IReadOnlyList<ObservedHardwareDevice> right)
    {
        if (left.Count != right.Count)
        {
            return false;
        }

        for (var i = 0; i < left.Count; i++)
        {
            if (!DeviceSignature(left[i]).Equals(DeviceSignature(right[i]), StringComparison.Ordinal))
            {
                return false;
            }
        }

        return true;
    }

    private static string DeviceSignature(ObservedHardwareDevice device) =>
        string.Join('|',
            device.Identity.LogicalId,
            device.Identity.SystemPath,
            device.Identity.VendorId?.ToString("X4"),
            device.Identity.ProductId?.ToString("X4"),
            device.Identity.SerialNumber,
            device.Identity.UsagePage?.ToString("X4"),
            device.Identity.Usage?.ToString("X4"),
            device.Identity.InputReportLength,
            device.Identity.OutputReportLength,
            device.Identity.FeatureReportLength,
            device.Classification,
            device.IsPresent,
            device.ConnectionStatus,
            device.ReadError,
            device.IsMfdCandidate);
}
