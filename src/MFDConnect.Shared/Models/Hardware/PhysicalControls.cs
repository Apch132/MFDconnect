namespace MFDConnect.Shared.Models.Hardware;

/// <summary>Physical button independent of application function.</summary>
public sealed record PhysicalButton(
    string ControlId,
    string DeviceId,
    int? RawHidIndex,
    PhysicalButtonGroup Group,
    string? LogicalName,
    bool IsPressed);

/// <summary>Physical axis independent of application function.</summary>
public sealed record PhysicalAxis(
    string ControlId,
    string DeviceId,
    int? RawHidIndex,
    double RawValue,
    double? RawMinimum,
    double? RawMaximum,
    double NormalizedValue,
    bool IsInverted,
    double DeadZone);

/// <summary>Physical multi-position switch collapsed to one logical position.</summary>
public sealed record PhysicalSwitch(
    string ControlId,
    string DeviceId,
    int? RawHidIndex,
    SwitchLogicalPosition Position,
    string? RawRepresentation);
