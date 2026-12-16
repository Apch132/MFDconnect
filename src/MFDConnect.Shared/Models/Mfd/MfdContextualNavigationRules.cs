namespace MFDConnect.Shared.Models.Mfd;

/// <summary>
/// Frozen contextual navigation rules (009.4 / 016.4).
/// Global HOME function returns to the root page (HOME); BACK pops the stack; pages never know HID numbers.
/// </summary>
public static class MfdContextualNavigationRules
{
    /// <summary>Root page for GoHome — HOME navigation launcher (016.4).</summary>
    public static MfdPageKey GlobalHomePage { get; } = MfdPageKey.Home;

    /// <summary>Global HOME function id — visible and active on every page (returns to HOME root).</summary>
    public static string GlobalHomeFunctionId { get; } = MfdNavigationFunctionIds.Home;

    /// <summary>Global BACK function id — pops stack; empty stack → HOME root.</summary>
    public static string GlobalBackFunctionId { get; } = MfdNavigationFunctionIds.Back;

    public static bool IsGlobalNavigationFunction(string functionId) =>
        string.Equals(functionId, GlobalHomeFunctionId, StringComparison.OrdinalIgnoreCase)
        || string.Equals(functionId, GlobalBackFunctionId, StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// Pages and action surfaces must not depend on physical button identifiers.
    /// </summary>
    public static bool LooksLikePhysicalButtonId(string value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return false;
        }

        return value.Contains("carrierace.button.", StringComparison.OrdinalIgnoreCase)
            || value.StartsWith("hid.", StringComparison.OrdinalIgnoreCase)
            || value.Contains("osb.", StringComparison.OrdinalIgnoreCase);
    }
}
