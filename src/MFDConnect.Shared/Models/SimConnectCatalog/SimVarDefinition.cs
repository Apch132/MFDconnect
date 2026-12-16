namespace MFDConnect.Shared.Models.SimConnectCatalog;

/// <summary>
/// Typed catalogue entry for one SimConnect variable (or indexed template).
/// Stable business <see cref="Id"/> is the primary key for diagnostics and pages.
/// </summary>
public sealed record SimVarDefinition(
    string Id,
    string SimVarName,
    string Unit,
    SimVarValueKind ValueKind,
    SimVarFunctionalGroup Group,
    SimVarCollectionCadence Cadence,
    bool IsOptional = true,
    int? Index = null,
    bool IsIndexed = false,
    string? IndexSlotName = null,
    SimVarFallbackStrategy Fallback = SimVarFallbackStrategy.None,
    string? AlternateSimVarName = null,
    string DiagnosticDescription = "")
{
    /// <summary>
    /// Resolves the wire SimVar name. Indexed templates use <c>{n}</c> (1-based channel).
    /// </summary>
    public string ResolveSimVarName(int? channelIndex = null)
    {
        if (!IsIndexed)
        {
            return SimVarName;
        }

        var n = channelIndex ?? Index
            ?? throw new ArgumentException(
                $"Indexed SimVar '{Id}' requires a channel index.",
                nameof(channelIndex));

        return SimVarName.Replace("{n}", n.ToString(System.Globalization.CultureInfo.InvariantCulture), StringComparison.Ordinal);
    }

    public string FormatDiagnosticLabel(int? channelIndex = null)
    {
        var name = ResolveSimVarName(channelIndex);
        var unit = string.IsNullOrWhiteSpace(Unit) ? string.Empty : $" ({Unit.Trim()})";
        return $"{Id} → {name}{unit}";
    }
}
