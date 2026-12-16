using MFDConnect.Shared.Models.Keymap;
using MFDConnect.Shared.Models.Layout;
using MFDConnect.Shared.Models.LayoutBuilder;
using MFDConnect.UI.Themes;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Media;

namespace MFDConnect.UI.Views.Launcher.LayoutBuilder;

/// <summary>
/// Presentation-only helpers for the Virtual MFD (x:Bind function targets).
/// Maps <see cref="MfdLayoutInputVisualState"/> / assignment kind / OSB edge to theme brushes and
/// geometry. No Core / layout mutation — pure projection of the CarrierAce visual language.
/// </summary>
public static class MfdLayoutVisuals
{
    /// <summary>Border/outline brush of an OSB button by state + assignment kind.</summary>
    public static Brush SlotBorderBrush(MfdLayoutInputVisualState state, MfdLayoutAssignmentKind? kind) => state switch
    {
        MfdLayoutInputVisualState.Selected => Brush(ThemeTokenKeys.CyanBrush),
        MfdLayoutInputVisualState.Conflict => Brush(ThemeTokenKeys.ErrorBrush),
        MfdLayoutInputVisualState.Listening => Brush(ThemeTokenKeys.CautionBrush),
        MfdLayoutInputVisualState.Assigned => AssignmentBrush(kind),
        // Idle drop targets: phosphor-dim edge so empty slots stay readable on the bezel.
        _ => Brush(ThemeTokenKeys.PhosphorDimBrush),
    };

    /// <summary>Small NVG-green center indicator bar brush (brighter when active).</summary>
    public static Brush SlotBarBrush(MfdLayoutInputVisualState state, MfdLayoutAssignmentKind? kind) => state switch
    {
        MfdLayoutInputVisualState.Selected => Brush(ThemeTokenKeys.PhosphorBrush),
        MfdLayoutInputVisualState.Conflict => Brush(ThemeTokenKeys.ErrorBrush),
        MfdLayoutInputVisualState.Listening => Brush(ThemeTokenKeys.CautionBrush),
        MfdLayoutInputVisualState.Assigned => Brush(ThemeTokenKeys.PhosphorBrush),
        _ => Brush(ThemeTokenKeys.PhosphorDimBrush),
    };

    /// <summary>Assigned-label text brush (cyan pages · green functions · violet nav).</summary>
    public static Brush SlotLabelBrush(MfdLayoutInputVisualState state, MfdLayoutAssignmentKind? kind) => state switch
    {
        MfdLayoutInputVisualState.Conflict => Brush(ThemeTokenKeys.ErrorBrush),
        MfdLayoutInputVisualState.Listening => Brush(ThemeTokenKeys.CautionBrush),
        _ => AssignmentBrush(kind),
    };

    /// <summary>On-screen NVG edge label brush facing each OSB.</summary>
    public static Brush EdgeLabelBrush(MfdLayoutAssignmentKind? kind) => AssignmentBrush(kind);

    /// <summary>Indicator bar width — vertical on top/bottom rows, horizontal on left/right columns.</summary>
    public static double BarWidth(PhysicalInputKind kind) => IsVerticalBar(kind) ? 4d : 16d;

    /// <summary>Indicator bar height — vertical on top/bottom rows, horizontal on left/right columns.</summary>
    public static double BarHeight(PhysicalInputKind kind) => IsVerticalBar(kind) ? 16d : 4d;

    /// <summary>Formats the raw HID report index for the small mono overlay.</summary>
    public static string HidText(int hidIndex) => hidIndex.ToString(System.Globalization.CultureInfo.InvariantCulture);

    /// <summary>Formats the special-control HID badge (e.g. "HID 48").</summary>
    public static string HidBadge(int hidIndex) =>
        string.Concat("HID ", hidIndex.ToString(System.Globalization.CultureInfo.InvariantCulture));

    private static bool IsVerticalBar(PhysicalInputKind kind) =>
        kind is PhysicalInputKind.OsbTop or PhysicalInputKind.OsbBottom;

    private static Brush AssignmentBrush(MfdLayoutAssignmentKind? kind) => kind switch
    {
        MfdLayoutAssignmentKind.Page => Brush(ThemeTokenKeys.CyanBrush),
        MfdLayoutAssignmentKind.Function => Brush(ThemeTokenKeys.PhosphorBrush),
        MfdLayoutAssignmentKind.Navigation => Brush("MfdVioletBrush"),
        _ => Brush(ThemeTokenKeys.InkMutedBrush),
    };

    private static Brush Brush(string key) =>
        Application.Current?.Resources.TryGetValue(key, out var value) == true && value is Brush brush
            ? brush
            : new SolidColorBrush(Microsoft.UI.Colors.Transparent);
}
