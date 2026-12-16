namespace MFDConnect.Shared.Models.SimConnectCatalog;

/// <summary>
/// Central caps for indexed SimVar expansion (009.5).
/// Prevents request storms on multi-engine / multi-tank / multi-station aircraft.
/// </summary>
public sealed record SimVarIndexLimits(
    int MaxEngines = 4,
    int MaxFuelTanks = 8,
    int MaxPayloadStations = 8,
    int MaxElectricalCircuits = 4,
    int MaxComRadios = 2,
    int MaxNavRadios = 2)
{
    public static SimVarIndexLimits Default { get; } = new();

    public void Validate()
    {
        if (MaxEngines is < 1 or > 8)
        {
            throw new ArgumentOutOfRangeException(nameof(MaxEngines), MaxEngines, "Expected 1–8.");
        }

        if (MaxFuelTanks is < 1 or > 16)
        {
            throw new ArgumentOutOfRangeException(nameof(MaxFuelTanks), MaxFuelTanks, "Expected 1–16.");
        }

        if (MaxPayloadStations is < 0 or > 20)
        {
            throw new ArgumentOutOfRangeException(nameof(MaxPayloadStations), MaxPayloadStations, "Expected 0–20.");
        }

        if (MaxElectricalCircuits is < 1 or > 16)
        {
            throw new ArgumentOutOfRangeException(
                nameof(MaxElectricalCircuits),
                MaxElectricalCircuits,
                "Expected 1–16.");
        }

        if (MaxComRadios is < 1 or > 4)
        {
            throw new ArgumentOutOfRangeException(nameof(MaxComRadios), MaxComRadios, "Expected 1–4.");
        }

        if (MaxNavRadios is < 1 or > 4)
        {
            throw new ArgumentOutOfRangeException(nameof(MaxNavRadios), MaxNavRadios, "Expected 1–4.");
        }
    }
}
