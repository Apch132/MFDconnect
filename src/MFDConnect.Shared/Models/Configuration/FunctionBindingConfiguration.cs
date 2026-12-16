namespace MFDConnect.Shared.Models.Configuration;

/// <summary>
/// Mapping rule: function → physical command. Empty catalogue allowed in 004.2.
/// </summary>
public sealed record FunctionBindingConfiguration(
    FunctionBindingId Id,
    string FunctionId,
    string PhysicalCommandId);
