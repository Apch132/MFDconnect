using System.Runtime.InteropServices;
using MFDConnect.Shared.Contracts;
using MFDConnect.Shared.Models.Display;

namespace MFDConnect.Launcher.Display;

/// <summary>
/// Real Windows display enumeration via EnumDisplayMonitors / GetMonitorInfo / GetDpiForMonitor.
/// <para>
/// Windows display numbers are derived from device names <c>\\.\DISPLAYn</c> when present.
/// This approximates the Settings UI order but is not a guaranteed 1:1 mapping across all drivers.
/// Stable identity prefers device name + bounds signature; handles are never persisted.
/// </para>
/// Coordinates are physical pixels in the virtual desktop (negative X/Y supported).
/// </summary>
public sealed class WindowsDisplayProvider : IDisplayProvider, IDisposable
{
    private readonly ID1DisplayClassifier _classifier;
    private readonly object _gate = new();
    private IReadOnlyList<DisplayInfo> _displays = [];
    private bool _disposed;

    public WindowsDisplayProvider(ID1DisplayClassifier classifier)
    {
        _classifier = classifier ?? throw new ArgumentNullException(nameof(classifier));
        Refresh();
    }

    public event EventHandler? DisplaysChanged;

    public bool HasPendingDisplayChange { get; private set; }

    public int DisplayCount => GetDisplays().Count;

    public int MfdCandidateCount => GetDisplays().Count(d => d.IsMfdCandidate);

    public IReadOnlyList<DisplayInfo> GetDisplays()
    {
        lock (_gate)
        {
            return _displays;
        }
    }

    public void Refresh()
    {
        var enumerated = EnumerateMonitors();
        lock (_gate)
        {
            _displays = enumerated;
            HasPendingDisplayChange = false;
        }

        DisplaysChanged?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>Marks a topology change without immediately relocating open windows.</summary>
    public void NotifyTopologyChanged()
    {
        HasPendingDisplayChange = true;
        Refresh();
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
    }

    private IReadOnlyList<DisplayInfo> EnumerateMonitors()
    {
        var collected = new List<NativeMonitor>();
        EnumDisplayMonitors(
            IntPtr.Zero,
            IntPtr.Zero,
            (hMonitor, _, _, _) =>
            {
                var info = new MONITORINFOEX
                {
                    cbSize = Marshal.SizeOf<MONITORINFOEX>(),
                };

                if (!GetMonitorInfo(hMonitor, ref info))
                {
                    return true;
                }

                var dpi = 96u;
                try
                {
                    _ = GetDpiForMonitor(hMonitor, MonitorDpiType.MDT_EFFECTIVE_DPI, out dpi, out _);
                }
                catch
                {
                    dpi = 96;
                }

                collected.Add(new NativeMonitor(hMonitor, info, dpi));
                return true;
            },
            IntPtr.Zero);

        // Prefer primary first, then Windows display number / device name.
        var ordered = collected
            .OrderByDescending(m => (m.Info.dwFlags & MONITORINFOF_PRIMARY) != 0)
            .ThenBy(m => ExtractDisplayNumber(m.Info.szDevice))
            .ThenBy(m => m.Info.szDevice, StringComparer.OrdinalIgnoreCase)
            .ToList();

        var result = new List<DisplayInfo>(ordered.Count);
        var fallbackNumber = 1;
        foreach (var monitor in ordered)
        {
            var deviceName = monitor.Info.szDevice?.TrimEnd('\0') ?? $"MONITOR-{fallbackNumber}";
            var number = ExtractDisplayNumber(deviceName);
            if (number <= 0)
            {
                number = fallbackNumber;
            }

            fallbackNumber = Math.Max(fallbackNumber, number) + 1;

            var bounds = monitor.Info.rcMonitor;
            var work = monitor.Info.rcWork;
            var width = bounds.Right - bounds.Left;
            var height = bounds.Bottom - bounds.Top;
            var scale = monitor.Dpi / 96.0;
            var isPrimary = (monitor.Info.dwFlags & MONITORINFOF_PRIMARY) != 0;
            var orientation = height >= width ? "Portrait" : "Landscape";
            var id = BuildStableId(deviceName, bounds);

            var provisional = new DisplayInfo(
                Id: id,
                Name: $"Display {number}",
                DeviceName: deviceName,
                FriendlyName: null,
                WindowsDisplayNumber: number,
                BoundsX: bounds.Left,
                BoundsY: bounds.Top,
                BoundsWidth: width,
                BoundsHeight: height,
                WorkAreaX: work.Left,
                WorkAreaY: work.Top,
                WorkAreaWidth: work.Right - work.Left,
                WorkAreaHeight: work.Bottom - work.Top,
                DpiScaleX: scale,
                DpiScaleY: scale,
                IsPrimary: isPrimary,
                IsAvailable: true,
                Orientation: orientation,
                Classification: D1Classification.Generic,
                ClassificationReason: string.Empty,
                IsMfdCandidate: false,
                Status: isPrimary ? "Primary" : "Available");

            var classified = _classifier.Classify(provisional);
            result.Add(provisional with
            {
                Classification = classified.Classification,
                ClassificationReason = classified.Reason,
                IsMfdCandidate = classified.IsMfdCandidate,
                Status = classified.Classification switch
                {
                    D1Classification.Confirmed => "D1 confirmed",
                    D1Classification.Probable => "D1 probable",
                    D1Classification.Unsupported => "Unsupported",
                    _ => isPrimary ? "Primary" : "Available",
                },
            });
        }

        return result;
    }

    private static string BuildStableId(string deviceName, RECT bounds) =>
        string.IsNullOrWhiteSpace(deviceName) ? $"monitor-{bounds.Left}x{bounds.Top}" : deviceName;

    private static int ExtractDisplayNumber(string? deviceName)
    {
        if (string.IsNullOrWhiteSpace(deviceName))
        {
            return 0;
        }

        // \\.\DISPLAY2 → 2
        var idx = deviceName.LastIndexOf("DISPLAY", StringComparison.OrdinalIgnoreCase);
        if (idx < 0)
        {
            return 0;
        }

        var digits = deviceName[(idx + "DISPLAY".Length)..].Trim('\0', ' ', '\\', '.');
        return int.TryParse(digits, out var n) ? n : 0;
    }

    private readonly record struct NativeMonitor(IntPtr Handle, MONITORINFOEX Info, uint Dpi);

    private const uint MONITORINFOF_PRIMARY = 1;

    private delegate bool MonitorEnumProc(IntPtr hMonitor, IntPtr hdcMonitor, IntPtr lprcMonitor, IntPtr dwData);

    [DllImport("user32.dll")]
    private static extern bool EnumDisplayMonitors(IntPtr hdc, IntPtr lprcClip, MonitorEnumProc lpfnEnum, IntPtr dwData);

    [DllImport("user32.dll", CharSet = CharSet.Auto)]
    private static extern bool GetMonitorInfo(IntPtr hMonitor, ref MONITORINFOEX lpmi);

    [DllImport("Shcore.dll")]
    private static extern int GetDpiForMonitor(IntPtr hmonitor, MonitorDpiType dpiType, out uint dpiX, out uint dpiY);

    private enum MonitorDpiType
    {
        MDT_EFFECTIVE_DPI = 0,
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct RECT
    {
        public int Left;
        public int Top;
        public int Right;
        public int Bottom;
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Auto)]
    private struct MONITORINFOEX
    {
        public int cbSize;
        public RECT rcMonitor;
        public RECT rcWork;
        public uint dwFlags;

        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)]
        public string szDevice;
    }
}
