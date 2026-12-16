namespace MFDConnect.Shared.Models.Keymap;

/// <summary>Outcome of the HID → Keymap → Builder Runtime dispatch chain.</summary>
public enum KeymapDispatchStatus
{
    NotAttempted = 0,
    Dispatched = 1,
    SkippedRelease = 2,
    SkippedNoSession = 3,
    SkippedUnknownPhysical = 4,
    Unresolved = 5,
    Disabled = 6,
    Conflict = 7,
    UnknownFunction = 8,
    DispatcherUnavailable = 9,
    DeviceDisconnected = 10,
    Failed = 11,
    ObservedOnly = 12,
}
