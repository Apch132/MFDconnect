namespace MFDConnect.Shared.Models.Keymap;

/// <summary>
/// Physical input kinds for Keymap V1 (WinWing / WCTRL + D1).
/// Axis and 3-position switch are not treated as simple buttons.
/// </summary>
public enum PhysicalInputKind
{
    OsbTop = 0,
    OsbBottom = 1,
    OsbLeft = 2,
    OsbRight = 3,
    MainButton = 4,
    IntermediateButton = 5,
    Axis = 6,
    Switch3Position = 7,
}

/// <summary>Where a binding came from in the merge / load pipeline.</summary>
public enum KeymapBindingOrigin
{
    Default = 0,
    UserProfile = 1,
    Migration = 2,
    Fallback = 3,
}

/// <summary>Where a loaded Keymap catalogue came from.</summary>
public enum KeymapDefinitionSourceKind
{
    /// <summary>Valid document from the user AppData store.</summary>
    Persisted = 0,
    /// <summary>Official embedded default (file absent or store not registered).</summary>
    EmbeddedFallback = 1,
    /// <summary>Embedded default after corruption / recovery archival.</summary>
    Recovery = 2,
}

/// <summary>Outcome of loading a persisted Keymap definition document.</summary>
public enum KeymapDefinitionStoreLoadStatus
{
    Loaded = 0,
    NotFound = 1,
    Corrupted = 2,
    UnknownVersion = 3,
    Invalid = 4,
}

/// <summary>Outcome of persisting a Keymap definition document.</summary>
public enum KeymapDefinitionStoreSaveStatus
{
    NotAttempted = 0,
    Succeeded = 1,
    RejectedInvalid = 2,
    Failed = 3,
}

/// <summary>Outcome of resetting the Keymap store to the embedded default.</summary>
public enum KeymapDefinitionStoreResetStatus
{
    NotAttempted = 0,
    Succeeded = 1,
    Failed = 2,
}

/// <summary>Aggregate validation status for Keymap diagnostics.</summary>
public enum KeymapValidationStatus
{
    Valid = 0,
    ValidWithWarnings = 1,
    Invalid = 2,
}

/// <summary>Outcome of resolving a physical input through the Keymap.</summary>
public enum KeymapResolutionStatus
{
    Resolved = 0,
    Unbound = 1,
    Disabled = 2,
    Conflict = 3,
    Invalid = 4,
    Fallback = 5,
}

/// <summary>Outcome of a Runtime profile activate / replace / reload operation.</summary>
public enum KeymapProfileActivationStatus
{
    Succeeded = 0,
    RejectedAbsent = 1,
    RejectedInvalid = 2,
    RejectedIncompatible = 3,
    RejectedUnsupportedSchema = 4,
    ReloadFailed = 5,
    RolledBack = 6,
    Shutdown = 7,
}

/// <summary>State of the Runtime Keymap binding cache / projection.</summary>
public enum KeymapProfileCacheState
{
    Empty = 0,
    Ready = 1,
    Rebuilding = 2,
    Invalidated = 3,
    Shutdown = 4,
}

/// <summary>Lifecycle event kinds raised by the Runtime Profile Manager.</summary>
public enum KeymapProfileLifecycleKind
{
    ProfileChanged = 0,
    ProfileReloaded = 1,
    ReloadFailed = 2,
    FallbackActivated = 3,
}
