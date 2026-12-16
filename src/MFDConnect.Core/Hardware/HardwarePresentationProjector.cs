using MFDConnect.Shared.Models.Hardware;

namespace MFDConnect.Core.Hardware;

/// <summary>
/// Filters and collapses observed HID rows for the Hardware page (008.6C).
/// Classification stays in the classifier; this only projects for presentation.
/// </summary>
public static class HardwarePresentationProjector
{
    public sealed record Projection(
        IReadOnlyList<ObservedHardwareDevice> PhysicalMfds,
        IReadOnlyList<ObservedHardwareDevice> SimulationPeripherals,
        int IgnoredHidCount,
        int RawInterfaceCount,
        string IgnoredSummary);

    public static Projection Project(IReadOnlyList<ObservedHardwareDevice> observed)
    {
        ArgumentNullException.ThrowIfNull(observed);

        var present = observed.Where(d => d.IsPresent).ToList();
        var physical = CollapseUnits(present.Where(d =>
            d.Classification is HardwareClassification.Confirmed or HardwareClassification.PhysicalMfd
            || d.IsMfdCandidate));
        var simulation = CollapseUnits(present.Where(d =>
            d.Classification == HardwareClassification.SimulationPeripheral));
        var ignored = present.Count(d =>
            d.Classification is HardwareClassification.IrrelevantHid or HardwareClassification.Unsupported);

        return new Projection(
            PhysicalMfds: physical,
            SimulationPeripherals: simulation,
            IgnoredHidCount: ignored,
            RawInterfaceCount: present.Count,
            IgnoredSummary: ignored == 0
                ? string.Empty
                : $"{ignored} périphérique(s) HID non pertinent(s) masqué(s)");
    }

    private static IReadOnlyList<ObservedHardwareDevice> CollapseUnits(
        IEnumerable<ObservedHardwareDevice> devices)
    {
        return devices
            .GroupBy(HardwareAutoAssociationSelector.PhysicalUnitKey, StringComparer.OrdinalIgnoreCase)
            .Select(g => PreferRepresentative(g.ToList()))
            .OrderBy(d => d.Identity.VendorId ?? ushort.MaxValue)
            .ThenBy(d => d.Identity.ProductId ?? ushort.MaxValue)
            .ThenBy(d => d.Name, StringComparer.OrdinalIgnoreCase)
            .ThenBy(d => d.Identity.LogicalId, StringComparer.Ordinal)
            .ToArray();
    }

    private static ObservedHardwareDevice PreferRepresentative(IReadOnlyList<ObservedHardwareDevice> unit)
    {
        if (unit.Count == 1)
        {
            return unit[0];
        }

        return HardwareAutoAssociationSelector.PreferAssociationInterface(unit);
    }
}
