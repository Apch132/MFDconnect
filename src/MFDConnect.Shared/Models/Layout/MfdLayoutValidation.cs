using MFDConnect.Shared.Models.Configuration;

namespace MFDConnect.Shared.Models.Layout;

/// <summary>Single validation finding against an MFD layout definition.</summary>
public sealed record MfdLayoutValidationIssue(
    ValidationSeverity Severity,
    string Code,
    string Message,
    string? TargetId = null);

/// <summary>Structured validation result for an MFD layout definition.</summary>
public sealed record MfdLayoutValidationResult(
    bool IsValid,
    IReadOnlyList<MfdLayoutValidationIssue> Issues,
    MfdLayoutValidationStatus Status)
{
    public int ErrorCount => Issues.Count(i => i.Severity == ValidationSeverity.Error);

    public int WarningCount => Issues.Count(i => i.Severity == ValidationSeverity.Warning);

    public static MfdLayoutValidationResult Valid { get; } = new(
        IsValid: true,
        Issues: Array.Empty<MfdLayoutValidationIssue>(),
        Status: MfdLayoutValidationStatus.Valid);

    public static MfdLayoutValidationResult FromIssues(IReadOnlyList<MfdLayoutValidationIssue> issues)
    {
        ArgumentNullException.ThrowIfNull(issues);
        var errorCount = issues.Count(i => i.Severity == ValidationSeverity.Error);
        var warningCount = issues.Count(i => i.Severity == ValidationSeverity.Warning);
        var status = errorCount > 0
            ? MfdLayoutValidationStatus.Invalid
            : warningCount > 0
                ? MfdLayoutValidationStatus.ValidWithWarnings
                : MfdLayoutValidationStatus.Valid;

        return new MfdLayoutValidationResult(errorCount == 0, issues, status);
    }
}
