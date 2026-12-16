namespace MFDConnect.Shared.Models.Configuration;

/// <summary>Single validation finding against a launcher configuration.</summary>
public sealed record ConfigurationValidationIssue(
    ValidationSeverity Severity,
    string Code,
    string Message,
    string? TargetId = null);

/// <summary>
/// Structured validation result.
/// Editable configurations may be non-launchable when incomplete.
/// </summary>
public sealed record ConfigurationValidationResult(
    bool IsEditableValid,
    bool IsLaunchable,
    IReadOnlyList<ConfigurationValidationIssue> Issues)
{
    public int ErrorCount => Issues.Count(i => i.Severity == ValidationSeverity.Error);

    public int WarningCount => Issues.Count(i => i.Severity == ValidationSeverity.Warning);

    public static ConfigurationValidationResult EmptyValid { get; } = new(
        IsEditableValid: true,
        IsLaunchable: false,
        Issues: Array.Empty<ConfigurationValidationIssue>());
}
