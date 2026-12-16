using MFDConnect.Shared.Models.Hardware;

namespace MFDConnect.Shared.Contracts;

/// <summary>
/// Pure diff of successive <see cref="CarrierAceState"/> snapshots into hardware input events.
/// </summary>
public interface ICarrierAceStateDiffer
{
    IReadOnlyList<HardwareInputEvent> Diff(
        string deviceId,
        CarrierAceState? previous,
        CarrierAceState current,
        DateTimeOffset timestampUtc,
        long? sequenceNumber = null,
        string source = "carrierace");
}
