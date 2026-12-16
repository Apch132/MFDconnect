namespace MFDConnect.Hardware.Discovery;

/// <summary>
/// Abstracts HID enumeration + topology change notification for testability.
/// Real implementation uses HidSharp; tests inject fakes — no physical MFD required.
/// </summary>
public interface IHidEnumerationSource : IDisposable
{
    IReadOnlyList<RawHidDeviceObservation> Enumerate();

    /// <summary>Raised when the host signals a HID topology change.</summary>
    event EventHandler? TopologyChanged;
}
