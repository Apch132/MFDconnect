namespace MFDConnect.Core.Layout;

/// <summary>
/// Explicit temporary gateways still outside full Layout ownership (frozen 013.6).
/// Each entry must remain documented until removed (UI Launcher / residual cleanup).
/// </summary>
public static class LayoutTemporaryGateways
{
    /// <summary>
    /// 013.4 Keymap assignment engine — retained for migration tests / internal Keymap edits.
    /// Launcher product surfaces must use <see cref="Shared.Contracts.IMfdLayoutService"/> only.
    /// </summary>
    public const string KeymapAssignmentEngineInternal =
        "IKeymapAssignmentService — internal Keymap editor residual; not the user source of truth.";

    public const string UnboundOsbDefaultFallback =
        "MfdOsbNavigationBridge merges MfdDefaultOsbBindings when Keymap resolution is Unbound.";

    public const string LauncherFunctionBindingsConfig =
        "LauncherConfiguration.FunctionBindings — pre-Keymap config residual reachable from OSB bridge.";

    /// <summary>Active temporary gateways (removed entries are not counted).</summary>
    public static IReadOnlyList<string> All { get; } =
    [
        KeymapAssignmentEngineInternal,
        UnboundOsbDefaultFallback,
        LauncherFunctionBindingsConfig,
    ];

    public static IReadOnlyList<string> Removed { get; } =
        Array.Empty<string>();

    public static int Count => All.Count;
}
