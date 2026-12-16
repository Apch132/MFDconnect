namespace MFDConnect.Shared.Models.Builder;

/// <summary>Current Builder navigation location (page + optional sub-page).</summary>
public sealed record BuilderNavigationLocation(
    string PageId,
    string? SubPageId = null)
{
    public static BuilderNavigationLocation Root(string rootPageId) =>
        new(rootPageId, SubPageId: null);

    public bool EqualsLocation(BuilderNavigationLocation other) =>
        string.Equals(PageId, other.PageId, StringComparison.Ordinal)
        && string.Equals(SubPageId, other.SubPageId, StringComparison.Ordinal);
}

/// <summary>
/// Deterministic result of resolving a Builder OSB / navigation action.
/// Consumed by Runtime navigation — never encodes HID or UI types.
/// </summary>
public sealed record BuilderNavigationResult(
    BuilderNavigationResultKind Kind,
    string? PageId = null,
    string? SubPageId = null,
    string? ActionId = null,
    string? FunctionId = null,
    string? Reason = null,
    string? PageActionId = null)
{
    public static BuilderNavigationResult Stay(
        string? actionId = null,
        string? functionId = null,
        string? pageActionId = null) =>
        new(
            BuilderNavigationResultKind.Stay,
            ActionId: actionId,
            FunctionId: functionId,
            PageActionId: pageActionId);

    public static BuilderNavigationResult NavigateToPage(
        string pageId,
        string? actionId = null,
        string? functionId = null) =>
        new(BuilderNavigationResultKind.NavigateToPage, PageId: pageId, ActionId: actionId, FunctionId: functionId);

    public static BuilderNavigationResult NavigateToSubPage(
        string pageId,
        string subPageId,
        string? actionId = null,
        string? functionId = null) =>
        new(
            BuilderNavigationResultKind.NavigateToSubPage,
            PageId: pageId,
            SubPageId: subPageId,
            ActionId: actionId,
            FunctionId: functionId);

    public static BuilderNavigationResult Back(string? actionId = null, string? functionId = null) =>
        new(BuilderNavigationResultKind.Back, ActionId: actionId, FunctionId: functionId);

    public static BuilderNavigationResult Home(
        string rootPageId,
        string? actionId = null,
        string? functionId = null) =>
        new(BuilderNavigationResultKind.Home, PageId: rootPageId, ActionId: actionId, FunctionId: functionId);

    public static BuilderNavigationResult Unavailable(string reason, string? actionId = null) =>
        new(BuilderNavigationResultKind.Unavailable, ActionId: actionId, Reason: reason);

    public static BuilderNavigationResult Invalid(string reason, string? actionId = null) =>
        new(BuilderNavigationResultKind.Invalid, ActionId: actionId, Reason: reason);
}
