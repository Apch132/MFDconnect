using MFDConnect.Shared.Models.Configuration;
using MFDConnect.Shared.Models.Mfd;
using MFDConnect.Shared.Presentation;

namespace MFDConnect.Core.Settings;

/// <summary>
/// Pure projection of SETTINGS menu rows (010.3). No I/O — ViewModel supplies live values.
/// </summary>
public static class SettingsPresentationProjector
{
    public const string NotImplementedLabel = "NOT IMPLEMENTED";
    public const string UnavailableLabel = "UNAVAILABLE";
    public const string PhysicalCommandHint = "Physical MFD command — not a software setting";

    public static string SectionLabel(SettingsMenuSection section) =>
        section switch
        {
            SettingsMenuSection.Root => "SETTINGS",
            SettingsMenuSection.Display => "DISPLAY",
            SettingsMenuSection.Hud => "HUD",
            SettingsMenuSection.Map => "MAP",
            SettingsMenuSection.Units => "UNITS",
            SettingsMenuSection.Aircraft => "AIRCRAFT",
            SettingsMenuSection.Diagnostics => "DIAGNOSTICS",
            SettingsMenuSection.About => "ABOUT",
            SettingsMenuSection.EditDayNight => "DAY / NGT",
            _ => "SETTINGS",
        };

    public static IReadOnlyList<SettingsMenuRow> ProjectRoot(int selectedIndex) =>
        Select(
            selectedIndex,
            [
                Row("root.display", "DISPLAY", ">", SettingsItemCapability.Submenu),
                Row("root.hud", "HUD", ">", SettingsItemCapability.Submenu),
                Row("root.map", "MAP", NotImplementedLabel, SettingsItemCapability.Submenu),
                Row("root.units", "UNITS", NotImplementedLabel, SettingsItemCapability.Submenu),
                Row("root.aircraft", "AIRCRAFT", ">", SettingsItemCapability.Submenu),
                Row("root.diagnostics", "DIAGNOSTICS", ">", SettingsItemCapability.Submenu),
                Row("root.about", "ABOUT", ">", SettingsItemCapability.Submenu),
            ]);

    public static IReadOnlyList<SettingsMenuRow> ProjectDisplay(
        int selectedIndex,
        UxBrightnessMode brightnessMode) =>
        Select(
            selectedIndex,
            [
                Row(
                    "display.day-night",
                    "DAY / NGT",
                    FormatBrightness(brightnessMode),
                    SettingsItemCapability.Editable,
                    "UxProfile · LauncherConfiguration"),
                Row(
                    "display.brightness",
                    "BRIGHTNESS",
                    NotImplementedLabel,
                    SettingsItemCapability.NotImplemented,
                    PhysicalCommandHint + " (BRT)"),
                Row(
                    "display.contrast",
                    "CONTRAST",
                    NotImplementedLabel,
                    SettingsItemCapability.NotImplemented,
                    PhysicalCommandHint + " (CONT)"),
                Row(
                    "display.symbol",
                    "SYMBOL BRT",
                    NotImplementedLabel,
                    SettingsItemCapability.NotImplemented,
                    PhysicalCommandHint + " (SYM)"),
                Row(
                    "display.gain",
                    "GAIN",
                    NotImplementedLabel,
                    SettingsItemCapability.NotImplemented,
                    PhysicalCommandHint + " (GAIN)"),
            ]);

    public static IReadOnlyList<SettingsMenuRow> ProjectHud(int selectedIndex) =>
        Select(
            selectedIndex,
            [
                Row(
                    "hud.layout",
                    "HUD LAYOUT",
                    NotImplementedLabel,
                    SettingsItemCapability.NotImplemented,
                    "No HUD display preference contract yet"),
                Row(
                    "hud.declutter",
                    "DECLUTTER",
                    NotImplementedLabel,
                    SettingsItemCapability.NotImplemented),
            ]);

    public static IReadOnlyList<SettingsMenuRow> ProjectMap(int selectedIndex) =>
        Select(
            selectedIndex,
            [
                Row(
                    "map.settings",
                    "MAP SETTINGS",
                    NotImplementedLabel,
                    SettingsItemCapability.NotImplemented,
                    "Deferred to module 011"),
            ]);

    public static IReadOnlyList<SettingsMenuRow> ProjectUnits(int selectedIndex) =>
        Select(
            selectedIndex,
            [
                Row(
                    "units.system",
                    "UNIT SYSTEM",
                    NotImplementedLabel,
                    SettingsItemCapability.NotImplemented,
                    "No units preference contract yet"),
            ]);

    public static IReadOnlyList<SettingsMenuRow> ProjectAircraft(
        int selectedIndex,
        string aircraftTitle,
        string atcId,
        bool identityAvailable) =>
        Select(
            selectedIndex,
            [
                Row(
                    "aircraft.title",
                    "AIRCRAFT",
                    identityAvailable ? aircraftTitle : UnavailableLabel,
                    identityAvailable ? SettingsItemCapability.ReadOnly : SettingsItemCapability.Unavailable),
                Row(
                    "aircraft.atc",
                    "ATC ID",
                    identityAvailable ? atcId : UnavailableLabel,
                    identityAvailable ? SettingsItemCapability.ReadOnly : SettingsItemCapability.Unavailable),
                Row(
                    "aircraft.prefs",
                    "DISPLAY PREFS",
                    NotImplementedLabel,
                    SettingsItemCapability.NotImplemented,
                    "No aircraft display preference contract yet"),
            ]);

    public static IReadOnlyList<SettingsMenuRow> ProjectDiagnostics(
        int selectedIndex,
        string simConnectStatus,
        string hardwareStatus,
        string d1Status,
        string version) =>
        Select(
            selectedIndex,
            [
                Row("diag.simconnect", "SIMCONNECT", simConnectStatus, SettingsItemCapability.ReadOnly),
                Row("diag.hardware", "HARDWARE", hardwareStatus, SettingsItemCapability.ReadOnly),
                Row("diag.d1", "D1", d1Status, SettingsItemCapability.ReadOnly),
                Row("diag.version", "VERSION", version, SettingsItemCapability.ReadOnly),
            ]);

    public static IReadOnlyList<SettingsMenuRow> ProjectAbout(
        int selectedIndex,
        string name,
        string version,
        string license,
        string repository) =>
        Select(
            selectedIndex,
            [
                Row("about.name", "NAME", name, SettingsItemCapability.ReadOnly),
                Row("about.version", "VERSION", version, SettingsItemCapability.ReadOnly),
                Row("about.license", "LICENCE", license, SettingsItemCapability.ReadOnly),
                Row("about.repo", "REPOSITORY", repository, SettingsItemCapability.ReadOnly),
            ]);

    public static IReadOnlyList<SettingsMenuRow> ProjectEditDayNight(
        UxBrightnessMode draft,
        UxBrightnessMode committed) =>
        [
            Row(
                "edit.day-night",
                "DAY / NGT",
                FormatBrightness(draft),
                SettingsItemCapability.Editable,
                draft == committed ? "INC/DEC · VALIDATE · CANCEL" : "EDITING · VALIDATE to save · CANCEL to restore"),
        ];

    public static UxBrightnessMode CycleBrightness(UxBrightnessMode current, int delta)
    {
        var values = new[] { UxBrightnessMode.Day, UxBrightnessMode.Night, UxBrightnessMode.Auto };
        var index = Array.IndexOf(values, current);
        if (index < 0)
        {
            index = 0;
        }

        var next = (index + delta) % values.Length;
        if (next < 0)
        {
            next += values.Length;
        }

        return values[next];
    }

    public static string FormatBrightness(UxBrightnessMode mode) =>
        mode switch
        {
            UxBrightnessMode.Day => "DAY",
            UxBrightnessMode.Night => "NGT",
            UxBrightnessMode.Auto => "AUTO",
            _ => UnavailableLabel,
        };

    public static int ClampIndex(int index, int count)
    {
        if (count <= 0)
        {
            return 0;
        }

        if (index < 0)
        {
            return 0;
        }

        return index >= count ? count - 1 : index;
    }

    private static IReadOnlyList<SettingsMenuRow> Select(
        int selectedIndex,
        IReadOnlyList<SettingsMenuRow> rows)
    {
        var index = ClampIndex(selectedIndex, rows.Count);
        return rows
            .Select((row, i) => row with { IsSelected = i == index })
            .ToList();
    }

    private static SettingsMenuRow Row(
        string id,
        string label,
        string value,
        SettingsItemCapability capability,
        string hint = "") =>
        new(id, label, value, capability, IsSelected: false, hint);
}
