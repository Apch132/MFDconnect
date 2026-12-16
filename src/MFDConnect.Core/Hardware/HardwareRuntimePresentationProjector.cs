using MFDConnect.Shared.Models.Mfd;

namespace MFDConnect.Core.Hardware;

/// <summary>
/// Pure projection of HARDWARE runtime menu rows (010.4). No I/O — ViewModel supplies live values.
/// Observation only — never Launcher association / mapping / calibration.
/// Distinct from <see cref="HardwarePresentationProjector"/> (Launcher discovery lists).
/// </summary>
public static class HardwareRuntimePresentationProjector
{
    public const string NotImplementedLabel = "NOT IMPLEMENTED";
    public const string UnavailableLabel = "UNAVAILABLE";
    public const string ViewportReferenceLabel = "768×768 · y=256";

    public static string SectionLabel(HardwareRuntimeSection section) =>
        section switch
        {
            HardwareRuntimeSection.Root => "HARDWARE",
            HardwareRuntimeSection.Mfd => "MFD",
            HardwareRuntimeSection.Display => "D1 / DISPLAY",
            HardwareRuntimeSection.Inputs => "INPUTS",
            HardwareRuntimeSection.Diagnostics => "DIAGNOSTICS",
            _ => "HARDWARE",
        };

    public static IReadOnlyList<HardwareRuntimeMenuRow> ProjectRoot(int selectedIndex) =>
        Select(
            selectedIndex,
            [
                Row("root.mfd", "MFD", ">", HardwareRuntimeItemCapability.Submenu),
                Row("root.display", "D1 / DISPLAY", ">", HardwareRuntimeItemCapability.Submenu),
                Row("root.inputs", "INPUTS", ">", HardwareRuntimeItemCapability.Submenu),
                Row("root.diagnostics", "DIAGNOSTICS", ">", HardwareRuntimeItemCapability.Submenu),
                Row(
                    "root.refresh",
                    "REFRESH",
                    "RESCAN",
                    HardwareRuntimeItemCapability.Action,
                    "IHardwareProvider + IDisplayProvider · observation only"),
            ]);

    public static IReadOnlyList<HardwareRuntimeMenuRow> ProjectMfd(
        int selectedIndex,
        string connection,
        HardwareRuntimeItemCapability connectionCapability,
        string identity,
        HardwareRuntimeItemCapability identityCapability,
        string vidPid,
        HardwareRuntimeItemCapability vidPidCapability,
        string inputStream,
        HardwareRuntimeItemCapability inputStreamCapability,
        string lastActivity,
        HardwareRuntimeItemCapability lastActivityCapability,
        string status,
        HardwareRuntimeItemCapability statusCapability,
        string anomaly,
        HardwareRuntimeItemCapability anomalyCapability) =>
        Select(
            selectedIndex,
            [
                Row("mfd.connection", "CONNECTION", connection, connectionCapability),
                Row("mfd.identity", "IDENTITY", identity, identityCapability),
                Row("mfd.vid-pid", "VID / PID", vidPid, vidPidCapability),
                Row("mfd.input-stream", "INPUT STREAM", inputStream, inputStreamCapability),
                Row("mfd.last-activity", "LAST ACTIVITY", lastActivity, lastActivityCapability),
                Row("mfd.status", "STATUS", status, statusCapability),
                Row("mfd.anomaly", "ANOMALY", anomaly, anomalyCapability),
            ]);

    public static IReadOnlyList<HardwareRuntimeMenuRow> ProjectDisplay(
        int selectedIndex,
        string presence,
        HardwareRuntimeItemCapability presenceCapability,
        string resolution,
        HardwareRuntimeItemCapability resolutionCapability,
        string classification,
        HardwareRuntimeItemCapability classificationCapability) =>
        Select(
            selectedIndex,
            [
                Row("d1.presence", "D1", presence, presenceCapability),
                Row("d1.resolution", "RESOLUTION", resolution, resolutionCapability),
                Row(
                    "d1.viewport-ref",
                    "VIEWPORT REF",
                    ViewportReferenceLabel,
                    HardwareRuntimeItemCapability.ReadOnly,
                    "Doctrine reference · not a live window measurement"),
                Row("d1.classification", "CLASS", classification, classificationCapability),
                Row(
                    "d1.window",
                    "WINDOW STATE",
                    NotImplementedLabel,
                    HardwareRuntimeItemCapability.NotImplemented,
                    "No runtime window-state contract exposed to pages"),
            ]);

    public static IReadOnlyList<HardwareRuntimeMenuRow> ProjectInputs(
        int selectedIndex,
        string buttons,
        HardwareRuntimeItemCapability buttonsCapability,
        string axis,
        HardwareRuntimeItemCapability axisCapability,
        string threePos,
        HardwareRuntimeItemCapability threePosCapability,
        string lastEvent,
        HardwareRuntimeItemCapability lastEventCapability) =>
        Select(
            selectedIndex,
            [
                Row("inputs.buttons", "BUTTONS", buttons, buttonsCapability),
                Row("inputs.axis", "AXIS", axis, axisCapability),
                Row("inputs.switch", "3-POS SWITCH", threePos, threePosCapability),
                Row("inputs.last-event", "LAST EVENT", lastEvent, lastEventCapability),
                Row(
                    "inputs.calibrate",
                    "CALIBRATE",
                    NotImplementedLabel,
                    HardwareRuntimeItemCapability.NotImplemented,
                    "Launcher / future modules only"),
                Row(
                    "inputs.mapping",
                    "MAPPING",
                    NotImplementedLabel,
                    HardwareRuntimeItemCapability.NotImplemented,
                    "Keymap Builder / Launcher only"),
            ]);

    public static IReadOnlyList<HardwareRuntimeMenuRow> ProjectDiagnostics(
        int selectedIndex,
        string health,
        HardwareRuntimeItemCapability healthCapability,
        string message,
        HardwareRuntimeItemCapability messageCapability,
        string freshness,
        HardwareRuntimeItemCapability freshnessCapability,
        string pending,
        HardwareRuntimeItemCapability pendingCapability,
        string version) =>
        Select(
            selectedIndex,
            [
                Row("diag.health", "HEALTH", health, healthCapability),
                Row("diag.message", "MESSAGE", message, messageCapability),
                Row("diag.freshness", "FRESHNESS", freshness, freshnessCapability),
                Row("diag.pending", "PENDING CHANGE", pending, pendingCapability),
                Row("diag.version", "VERSION", version, HardwareRuntimeItemCapability.ReadOnly),
            ]);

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

    private static IReadOnlyList<HardwareRuntimeMenuRow> Select(
        int selectedIndex,
        IReadOnlyList<HardwareRuntimeMenuRow> rows)
    {
        var index = ClampIndex(selectedIndex, rows.Count);
        return rows
            .Select((row, i) => row with { IsSelected = i == index })
            .ToList();
    }

    private static HardwareRuntimeMenuRow Row(
        string id,
        string label,
        string value,
        HardwareRuntimeItemCapability capability,
        string hint = "") =>
        new(id, label, value, capability, IsSelected: false, hint);
}
