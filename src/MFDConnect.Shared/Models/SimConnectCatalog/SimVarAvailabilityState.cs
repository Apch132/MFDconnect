namespace MFDConnect.Shared.Models.SimConnectCatalog;

/// <summary>
/// Immutable observation for one catalogue SimVar (business id + wire name + status).
/// Faults always carry both the domain id and the real SimVar name.
/// </summary>
public sealed record SimVarAvailabilityState(
    string Id,
    string SimVarName,
    SimVarAvailabilityStatus Status,
    DateTimeOffset? LastChangedUtc = null,
    string? FaultDetail = null,
    int? ChannelIndex = null)
{
    public bool HasLiveSample =>
        Status is SimVarAvailabilityStatus.Available or SimVarAvailabilityStatus.Stale;

    public static SimVarAvailabilityState NeverReceived(SimVarDefinition definition, int? channelIndex = null) =>
        new(
            definition.Id,
            definition.ResolveSimVarName(channelIndex),
            SimVarAvailabilityStatus.NeverReceived,
            ChannelIndex: channelIndex);

    public static string FormatNamedTimeout(string id, string simVarName, string? unit = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(id);
        ArgumentException.ThrowIfNullOrWhiteSpace(simVarName);
        var label = string.IsNullOrWhiteSpace(unit)
            ? simVarName.Trim()
            : $"{simVarName.Trim()} ({unit.Trim()})";
        return $"id={id} · SimVar '{label}' timed out";
    }
}
