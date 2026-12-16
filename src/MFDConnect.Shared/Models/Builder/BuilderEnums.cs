namespace MFDConnect.Shared.Models.Builder;

/// <summary>Bezel edge hosting an OSB softkey title/action (not a HID button id).</summary>
public enum BuilderOsbEdge
{
    Left = 0,
    Right = 1,
    Top = 2,
    Bottom = 3,
}

/// <summary>Kind of Builder action — mirrors domain intents, never physical HID ids.</summary>
public enum BuilderActionKind
{
    /// <summary>Local page action with no navigation.</summary>
    Direct = 0,

    /// <summary>Local option / mode toggle with no navigation.</summary>
    Option = 1,

    /// <summary>Open a sub-page under a target page.</summary>
    OpenSubPage = 2,

    /// <summary>Navigate to another page.</summary>
    NavigatePage = 3,

    /// <summary>Pop navigation history (BACK).</summary>
    GoBack = 4,

    /// <summary>Navigate to the Builder root / home page.</summary>
    GoHome = 5,

    /// <summary>Return from a sub-page to its parent page.</summary>
    GoParent = 6,

    /// <summary>Next sibling page or sub-page by Order.</summary>
    Next = 7,

    /// <summary>Previous sibling page or sub-page by Order.</summary>
    Previous = 8,
}

/// <summary>Deterministic Runtime result of resolving a Builder navigation action.</summary>
public enum BuilderNavigationResultKind
{
    Stay = 0,
    NavigateToPage = 1,
    NavigateToSubPage = 2,
    Back = 3,
    Home = 4,
    Unavailable = 5,
    Invalid = 6,
}

/// <summary>Where a loaded Builder catalogue came from.</summary>
public enum BuilderDefinitionSourceKind
{
    /// <summary>Validated document loaded from the persistence store.</summary>
    Persisted = 0,

    /// <summary>Embedded default catalogue used after missing / invalid / corrupted store.</summary>
    EmbeddedFallback = 1,
}

/// <summary>Outcome of loading a persisted Builder definition document.</summary>
public enum BuilderDefinitionStoreLoadStatus
{
    Loaded = 0,
    NotFound = 1,
    Corrupted = 2,
    UnknownVersion = 3,
    Invalid = 4,
}

/// <summary>Logical content zone on a page / sub-page surface.</summary>
public enum BuilderContentZoneKind
{
    Main = 0,
    Header = 1,
    Footer = 2,
    Side = 3,
    Overlay = 4,
}

/// <summary>Widget type token for composition (extensible string catalogue later).</summary>
public enum BuilderWidgetKind
{
    Unknown = 0,
    StatusStrip = 1,
    TelemetryPanel = 2,
    SystemsPanel = 3,
    ChecklistPanel = 4,
    MapHost = 5,
    SettingsMenu = 6,
    HardwareObserve = 7,
    NavigationChrome = 8,
    Placeholder = 9,
}

/// <summary>Visibility predicate kind for pages, zones, widgets, and OSB slots.</summary>
public enum BuilderVisibilityKind
{
    Always = 0,
    Never = 1,
    FeatureEnabled = 2,
    ProfileFlag = 3,
    PageActive = 4,
    And = 5,
    Or = 6,
}
