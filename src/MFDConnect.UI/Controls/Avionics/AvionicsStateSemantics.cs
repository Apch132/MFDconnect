using MFDConnect.UI.Themes;

namespace MFDConnect.UI.Controls.Avionics;

/// <summary>
/// Pure visual-state → label / brush-key / opacity maps for avionics components.
/// No WinUI host required for tests.
/// </summary>
public static class AvionicsStateSemantics
{
    public static string ToDisplayLabel(AvionicsVisualState state) => state switch
    {
        AvionicsVisualState.Normal => "NORMAL",
        AvionicsVisualState.Active => "ACTIVE",
        AvionicsVisualState.Selected => "SELECTED",
        AvionicsVisualState.Focus => "FOCUS",
        AvionicsVisualState.Disabled => "DISABLED",
        AvionicsVisualState.Unavailable => "UNAVAILABLE",
        AvionicsVisualState.Caution => "CAUTION",
        AvionicsVisualState.Warning => "WARNING",
        AvionicsVisualState.Fault => "FAULT",
        AvionicsVisualState.Offline => "OFFLINE",
        _ => "UNAVAILABLE",
    };

    public static string ToForegroundBrushKey(AvionicsVisualState state) => state switch
    {
        AvionicsVisualState.Normal => AvionicsTokenKeys.InkBrush,
        AvionicsVisualState.Active => AvionicsTokenKeys.NormalBrush,
        AvionicsVisualState.Selected => AvionicsTokenKeys.SelectedBrush,
        AvionicsVisualState.Focus => AvionicsTokenKeys.FocusBrush,
        AvionicsVisualState.Disabled => AvionicsTokenKeys.DisabledBrush,
        AvionicsVisualState.Unavailable => AvionicsTokenKeys.DisabledBrush,
        AvionicsVisualState.Caution => AvionicsTokenKeys.CautionBrush,
        AvionicsVisualState.Warning => AvionicsTokenKeys.WarningBrush,
        AvionicsVisualState.Fault => AvionicsTokenKeys.FaultBrush,
        AvionicsVisualState.Offline => AvionicsTokenKeys.OfflineBrush,
        _ => AvionicsTokenKeys.DisabledBrush,
    };

    public static string ToAccentBrushKey(AvionicsVisualState state) => state switch
    {
        AvionicsVisualState.Normal => AvionicsTokenKeys.NormalBrush,
        AvionicsVisualState.Active => AvionicsTokenKeys.NormalBrush,
        AvionicsVisualState.Selected => AvionicsTokenKeys.SelectedBrush,
        AvionicsVisualState.Focus => AvionicsTokenKeys.FocusBrush,
        AvionicsVisualState.Disabled => AvionicsTokenKeys.DisabledBrush,
        AvionicsVisualState.Unavailable => AvionicsTokenKeys.DisabledBrush,
        AvionicsVisualState.Caution => AvionicsTokenKeys.CautionBrush,
        AvionicsVisualState.Warning => AvionicsTokenKeys.WarningBrush,
        AvionicsVisualState.Fault => AvionicsTokenKeys.FaultBrush,
        AvionicsVisualState.Offline => AvionicsTokenKeys.OfflineBrush,
        _ => AvionicsTokenKeys.DisabledBrush,
    };

    public static string ToFillBrushKey(AvionicsVisualState state) => state switch
    {
        AvionicsVisualState.Active => AvionicsTokenKeys.ActiveFillBrush,
        AvionicsVisualState.Selected => AvionicsTokenKeys.SelectedFillBrush,
        AvionicsVisualState.Focus => AvionicsTokenKeys.SelectedFillBrush,
        AvionicsVisualState.Caution => AvionicsTokenKeys.CautionFillBrush,
        AvionicsVisualState.Warning => AvionicsTokenKeys.WarningFillBrush,
        AvionicsVisualState.Fault => AvionicsTokenKeys.WarningFillBrush,
        _ => AvionicsTokenKeys.SurfaceBrush,
    };

    public static double ToOpacity(AvionicsVisualState state) => state switch
    {
        AvionicsVisualState.Disabled => 0.42,
        AvionicsVisualState.Unavailable => 0.42,
        AvionicsVisualState.Offline => 0.28,
        _ => 1.0,
    };

    public static string ToGlyph(AvionicsVisualState state) => state switch
    {
        AvionicsVisualState.Normal => "●",
        AvionicsVisualState.Active => "●",
        AvionicsVisualState.Selected => "◆",
        AvionicsVisualState.Focus => "◇",
        AvionicsVisualState.Disabled => "○",
        AvionicsVisualState.Unavailable => "○",
        AvionicsVisualState.Caution => "▲",
        AvionicsVisualState.Warning => "■",
        AvionicsVisualState.Fault => "✕",
        AvionicsVisualState.Offline => "–",
        _ => "○",
    };

    public static bool IsDegraded(AvionicsVisualState state) =>
        state is AvionicsVisualState.Caution
            or AvionicsVisualState.Warning
            or AvionicsVisualState.Fault
            or AvionicsVisualState.Unavailable
            or AvionicsVisualState.Offline
            or AvionicsVisualState.Disabled;
}
