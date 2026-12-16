namespace MFDConnect.Shared.Models.Builder;

/// <summary>
/// Declarative visibility predicate. Evaluated by Runtime against session/profile context —
/// never invents telemetry or page state.
/// </summary>
public sealed record BuilderVisibilityCondition(
    BuilderVisibilityKind Kind,
    string? ReferenceId = null,
    string? ExpectedValue = null,
    IReadOnlyList<BuilderVisibilityCondition>? Children = null)
{
    public static BuilderVisibilityCondition Always { get; } =
        new(BuilderVisibilityKind.Always);

    public static BuilderVisibilityCondition Never { get; } =
        new(BuilderVisibilityKind.Never);

    public static BuilderVisibilityCondition Feature(string featureId) =>
        new(BuilderVisibilityKind.FeatureEnabled, ReferenceId: featureId);

    public static BuilderVisibilityCondition ProfileFlag(string flagId, string? expected = "true") =>
        new(BuilderVisibilityKind.ProfileFlag, ReferenceId: flagId, ExpectedValue: expected);

    public static BuilderVisibilityCondition PageActive(string pageId) =>
        new(BuilderVisibilityKind.PageActive, ReferenceId: pageId);

    public static BuilderVisibilityCondition All(params BuilderVisibilityCondition[] children) =>
        new(BuilderVisibilityKind.And, Children: children);

    public static BuilderVisibilityCondition Any(params BuilderVisibilityCondition[] children) =>
        new(BuilderVisibilityKind.Or, Children: children);
}
