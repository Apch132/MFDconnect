namespace MFDConnect.Shared.Models.Mfd;

/// <summary>
/// Kind of contextual MFD page action (009.4).
/// Pages expose domain actions — never physical HID button numbers.
/// </summary>
public enum MfdPageActionKind
{
    /// <summary>Immediate page-local command (toggle, cycle, apply).</summary>
    Direct = 0,

    /// <summary>Opens an option / mode chooser owned by the page.</summary>
    Option = 1,

    /// <summary>Pushes a sub-page onto the navigation stack.</summary>
    OpenSubPage = 2,

    /// <summary>Navigates to a peer operational page (catalogue route).</summary>
    NavigatePage = 3,
}
