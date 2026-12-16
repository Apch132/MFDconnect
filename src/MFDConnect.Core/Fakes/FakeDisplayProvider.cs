using MFDConnect.Shared;
using MFDConnect.Shared.Contracts;
using MFDConnect.Shared.Models.Display;

namespace MFDConnect.Core.Fakes;

/// <summary>
/// Simulated display enumeration for unit tests — no real monitor detection.
/// Includes a primary generic display and a portrait 768×1024 probable D1.
/// </summary>
public sealed class FakeDisplayProvider : IDisplayProvider
{
    private IReadOnlyList<DisplayInfo> _displays;
    private readonly object _gate = new();

    public FakeDisplayProvider()
    {
        _displays = BuildDefault();
    }

    /// <summary>Test hook to replace the observed set.</summary>
    public void SetDisplays(IReadOnlyList<DisplayInfo> displays)
    {
        ArgumentNullException.ThrowIfNull(displays);
        lock (_gate)
        {
            _displays = displays.ToList();
            HasPendingDisplayChange = false;
        }

        DisplaysChanged?.Invoke(this, EventArgs.Empty);
    }

    public IReadOnlyList<DisplayInfo> GetDisplays()
    {
        lock (_gate)
        {
            return _displays;
        }
    }

    public void Refresh()
    {
        lock (_gate)
        {
            HasPendingDisplayChange = false;
        }

        DisplaysChanged?.Invoke(this, EventArgs.Empty);
    }

    public event EventHandler? DisplaysChanged;

    public bool HasPendingDisplayChange { get; private set; }

    public void SignalTopologyChange()
    {
        HasPendingDisplayChange = true;
        DisplaysChanged?.Invoke(this, EventArgs.Empty);
    }

    public int DisplayCount => GetDisplays().Count;

    public int MfdCandidateCount => GetDisplays().Count(d => d.IsMfdCandidate);

    public static IReadOnlyList<DisplayInfo> BuildDefault() =>
    [
        Create(
            id: "display-primary",
            name: "Primary Display",
            deviceName: @"\\.\DISPLAY1",
            number: 1,
            x: 0,
            y: 0,
            width: 1920,
            height: 1080,
            isPrimary: true,
            classification: D1Classification.Generic,
            reason: "Generic display — manual association allowed.",
            isMfdCandidate: false),
        Create(
            id: "display-d1-sim",
            name: "D1 Simulated",
            deviceName: @"\\.\DISPLAY2",
            number: 2,
            x: 1920,
            y: 0,
            width: D1Geometry.PhysicalWidth,
            height: D1Geometry.PhysicalHeight,
            isPrimary: false,
            classification: D1Classification.Probable,
            reason: "Resolution 768×1024 alone — probable only (not absolute certainty).",
            isMfdCandidate: true),
    ];

    public static DisplayInfo Create(
        string id,
        string name,
        string deviceName,
        int number,
        int x,
        int y,
        int width,
        int height,
        bool isPrimary,
        D1Classification classification,
        string reason,
        bool isMfdCandidate,
        double dpiScale = 1.0,
        bool isAvailable = true)
    {
        var orientation = height >= width ? "Portrait" : "Landscape";
        return new DisplayInfo(
            Id: id,
            Name: name,
            DeviceName: deviceName,
            FriendlyName: name,
            WindowsDisplayNumber: number,
            BoundsX: x,
            BoundsY: y,
            BoundsWidth: width,
            BoundsHeight: height,
            WorkAreaX: x,
            WorkAreaY: y,
            WorkAreaWidth: width,
            WorkAreaHeight: height,
            DpiScaleX: dpiScale,
            DpiScaleY: dpiScale,
            IsPrimary: isPrimary,
            IsAvailable: isAvailable,
            Orientation: orientation,
            Classification: classification,
            ClassificationReason: reason,
            IsMfdCandidate: isMfdCandidate,
            Status: isAvailable ? "Available" : "Disconnected");
    }
}
