namespace MFDConnect.Shared.Models.Mfd;

/// <summary>In-page SETTINGS sections (010.3) — not separate catalogue routes.</summary>
public enum SettingsMenuSection
{
    Root = 0,
    Display = 1,
    Hud = 2,
    Map = 3,
    Units = 4,
    Aircraft = 5,
    Diagnostics = 6,
    About = 7,
    EditDayNight = 8,
}

/// <summary>Capability honesty for a SETTINGS row.</summary>
public enum SettingsItemCapability
{
    /// <summary>Navigates into a submenu.</summary>
    Submenu = 0,

    /// <summary>Editable via INC/DEC + VALIDATE/CANCEL.</summary>
    Editable = 1,

    /// <summary>Read-only observation of an existing runtime value.</summary>
    ReadOnly = 2,

    /// <summary>Contract not implemented yet — must not look functional.</summary>
    NotImplemented = 3,

    /// <summary>Capability absent from the current runtime.</summary>
    Unavailable = 4,
}

/// <summary>Stable domain action ids for SETTINGS (never HID button numbers).</summary>
public static class SettingsActionIds
{
    public const string Open = "settings.open";
    public const string Up = "settings.up";
    public const string Down = "settings.down";
    public const string Select = "settings.select";
    public const string Back = "settings.back";
    public const string Increment = "settings.inc";
    public const string Decrement = "settings.dec";
    public const string Validate = "settings.validate";
    public const string Cancel = "settings.cancel";
    public const string Root = "settings.root";
    public const string Display = "settings.display";
    public const string Hud = "settings.hud";
    public const string Map = "settings.map";
    public const string Units = "settings.units";
    public const string Aircraft = "settings.aircraft";
    public const string Diagnostics = "settings.diagnostics";
    public const string About = "settings.about";
}

/// <summary>Presentation row for the SETTINGS menu (never raw DTOs in XAML).</summary>
public sealed record SettingsMenuRow(
    string Id,
    string Label,
    string ValueText,
    SettingsItemCapability Capability,
    bool IsSelected,
    string Hint = "")
{
    public string SelectionGlyph => IsSelected ? "▶" : "·";
}