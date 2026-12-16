namespace MFDConnect.Shared.Models.Mfd;

/// <summary>In-page HARDWARE sections (010.4) — not separate catalogue routes.</summary>
public enum HardwareRuntimeSection
{
    Root = 0,
    Mfd = 1,
    Display = 2,
    Inputs = 3,
    Diagnostics = 4,
}

/// <summary>Capability honesty for a HARDWARE runtime row.</summary>
public enum HardwareRuntimeItemCapability
{
    /// <summary>Navigates into a submenu.</summary>
    Submenu = 0,

    /// <summary>Triggers a safe runtime action (e.g. REFRESH).</summary>
    Action = 1,

    /// <summary>Read-only observation of an existing runtime value.</summary>
    ReadOnly = 2,

    /// <summary>Contract not implemented yet — must not look functional.</summary>
    NotImplemented = 3,

    /// <summary>Capability absent from the current runtime.</summary>
    Unavailable = 4,
}

/// <summary>Stable domain action ids for HARDWARE runtime (never HID button numbers).</summary>
public static class HardwareRuntimeActionIds
{
    public const string Open = "hardware.open";
    public const string Up = "hardware.up";
    public const string Down = "hardware.down";
    public const string Select = "hardware.select";
    public const string Back = "hardware.back";
    public const string Root = "hardware.root";
    public const string Mfd = "hardware.mfd";
    public const string Display = "hardware.display";
    public const string Inputs = "hardware.inputs";
    public const string Diagnostics = "hardware.diagnostics";
    public const string Refresh = "hardware.refresh";
}

/// <summary>Presentation row for the HARDWARE runtime page (never raw DTOs in XAML).</summary>
public sealed record HardwareRuntimeMenuRow(
    string Id,
    string Label,
    string ValueText,
    HardwareRuntimeItemCapability Capability,
    bool IsSelected,
    string Hint = "")
{
    public string SelectionGlyph => IsSelected ? "▶" : "·";
}
