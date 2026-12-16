using MFDConnect.Shared.Models.Builder;

namespace MFDConnect.Shared.Contracts;

/// <summary>
/// Resolves declarative Builder navigation from the projected Runtime catalogue.
/// No UI · no HID · works only on <see cref="IBuilderRuntimeCatalog"/>.
/// </summary>
public interface IBuilderNavigationService
{
    BuilderNavigationLocation Current { get; }

    int HistoryDepth { get; }

    /// <summary>Maximum retained BACK history entries (bounded).</summary>
    int HistoryCapacity { get; }

    /// <summary>
    /// Raised after <see cref="Current"/> changes (Apply · SynchronizeLocation · ResetToRoot).
    /// UI reprojects OSB from <see cref="IBuilderRuntimeCatalog"/> on this signal.
    /// </summary>
    event EventHandler? LocationChanged;

    /// <summary>
    /// Resolve an OSB-bound action for the current (or explicit) location.
    /// Does not mutate history until <see cref="Apply"/> is called.
    /// </summary>
    BuilderNavigationResult ResolveOsbAction(
        string actionId,
        BuilderNavigationLocation? from = null);

    /// <summary>Resolve a named action id against a location.</summary>
    BuilderNavigationResult ResolveAction(
        string actionId,
        BuilderNavigationLocation? from = null);

    /// <summary>
    /// Resolve by applicative function id (e.g. mfd.page.hud) when present on the catalogue.
    /// </summary>
    bool TryResolveFunction(
        string functionId,
        out BuilderNavigationResult result,
        BuilderNavigationLocation? from = null);

    /// <summary>
    /// Apply a resolved result: updates <see cref="Current"/> and maintains BACK history.
    /// </summary>
    BuilderNavigationLocation Apply(BuilderNavigationResult result);

    /// <summary>
    /// Align Builder location with an external Runtime page without mutating BACK history.
    /// </summary>
    void SynchronizeLocation(BuilderNavigationLocation location);

    /// <summary>Reset location to the catalogue root and clear history.</summary>
    void ResetToRoot();
}
