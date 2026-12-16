using MFDConnect.Shared.Models.Configuration;

namespace MFDConnect.Shared.Models.Session;

/// <summary>
/// Structured launch decision before any runtime side effect.
/// Distinct from configuration editability.
/// </summary>
public sealed record SessionStartValidationResult(
    bool IsAllowed,
    IReadOnlyList<ConfigurationValidationIssue> BlockingErrors,
    IReadOnlyList<ConfigurationValidationIssue> Warnings,
    IReadOnlyList<MfdInstanceId> LaunchableInstanceIds,
    IReadOnlyList<MfdInstanceId> IgnoredOrDisabledInstanceIds,
    string? DenialReason)
{
    public static SessionStartValidationResult Denied(string reason, IReadOnlyList<ConfigurationValidationIssue>? errors = null) =>
        new(
            IsAllowed: false,
            BlockingErrors: errors ?? [],
            Warnings: [],
            LaunchableInstanceIds: [],
            IgnoredOrDisabledInstanceIds: [],
            DenialReason: reason);
}
