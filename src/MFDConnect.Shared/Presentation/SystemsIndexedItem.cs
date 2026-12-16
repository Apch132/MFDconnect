namespace MFDConnect.Shared.Presentation;

/// <summary>
/// Dynamic indexed systems item (tank, bus, hydraulic circuit, gear leg, …).
/// Count adapts to what the airframe exposes.
/// </summary>
public sealed record SystemsIndexedItem(
    string Id,
    string Label,
    IReadOnlyList<SystemsDisplayRow> Rows,
    bool IsAvailable,
    double? BarNormalized = null);
