using MFDConnect.Shared.Models.Hardware;
using MFDConnect.Shared.Models.Keymap;

namespace MFDConnect.Shared.Contracts;

/// <summary>
/// Runtime chain: HID bus → PhysicalInputId → Keymap → Builder FunctionId → dispatcher.
/// Extends the OSB bridge without introducing a second navigation dispatcher.
/// </summary>
public interface IKeymapRuntimeInputBridge : IMfdOsbNavigationBridge
{
    /// <summary>True while the bridge accepts input for dispatch (Runtime session armed).</summary>
    bool IsArmed { get; }

    /// <summary>Arm the chain for a valid Runtime session.</summary>
    void Arm();

    /// <summary>Disarm the chain (session stop / teardown). Keeps bus subscription for HID diagnostics.</summary>
    void Disarm();

    /// <summary>Live diagnostics snapshot for Launcher / Diagnostics.</summary>
    KeymapRuntimeBridgeDiagnostics Diagnostics { get; }

    /// <summary>Raised when <see cref="Diagnostics"/> changes.</summary>
    event EventHandler? DiagnosticsChanged;
}
