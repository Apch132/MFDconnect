using MFDConnect.Shared.Models.Configuration;

namespace MFDConnect.Shared.Models.Keymap;

/// <summary>Single validation finding against a Keymap definition.</summary>
public sealed record KeymapValidationIssue(
    ValidationSeverity Severity,
    string Code,
    string Message,
    string? TargetId = null);

/// <summary>Structured validation result for a Keymap definition.</summary>
public sealed record KeymapValidationResult(
    bool IsValid,
    IReadOnlyList<KeymapValidationIssue> Issues,
    KeymapValidationStatus Status)
{
    public int ErrorCount => Issues.Count(i => i.Severity == ValidationSeverity.Error);

    public int WarningCount => Issues.Count(i => i.Severity == ValidationSeverity.Warning);

    public static KeymapValidationResult Valid { get; } = new(
        IsValid: true,
        Issues: Array.Empty<KeymapValidationIssue>(),
        Status: KeymapValidationStatus.Valid);

    public static KeymapValidationResult FromIssues(IReadOnlyList<KeymapValidationIssue> issues)
    {
        ArgumentNullException.ThrowIfNull(issues);
        var errorCount = issues.Count(i => i.Severity == ValidationSeverity.Error);
        var warningCount = issues.Count(i => i.Severity == ValidationSeverity.Warning);
        var status = errorCount > 0
            ? KeymapValidationStatus.Invalid
            : warningCount > 0
                ? KeymapValidationStatus.ValidWithWarnings
                : KeymapValidationStatus.Valid;

        return new KeymapValidationResult(errorCount == 0, issues, status);
    }
}
