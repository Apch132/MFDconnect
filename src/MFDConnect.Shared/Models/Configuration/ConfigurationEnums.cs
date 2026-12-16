namespace MFDConnect.Shared.Models.Configuration;

/// <summary>How a configured target is associated to observed hardware or displays.</summary>
public enum AssociationMode
{
    Unresolved = 0,
    Automatic = 1,
    Manual = 2,
}

/// <summary>Whether D1 calibration uses doctrine nominal values or a custom viewport.</summary>
public enum CalibrationState
{
    Nominal = 0,
    Custom = 1,
}

/// <summary>Typed initial destination kinds (extensible function system).</summary>
public enum DestinationKind
{
    Page = 0,
    SubMenu = 1,
    Mode = 2,
    Layer = 3,
    Action = 4,
    Navigation = 5,
}

/// <summary>Validated DAY / NGT appearance mode for the global UX profile.</summary>
public enum UxBrightnessMode
{
    Day = 0,
    Night = 1,
    Auto = 2,
}

/// <summary>Severity of a configuration validation issue.</summary>
public enum ValidationSeverity
{
    Info = 0,
    Warning = 1,
    Error = 2,
}
