using MFDConnect.Shared.Models.Configuration;

namespace MFDConnect.Shared.Models.Builder;

/// <summary>Single validation finding against a Builder definition.</summary>
public sealed record BuilderValidationIssue(
    ValidationSeverity Severity,
    string Code,
    string Message,
    string? TargetId = null);

/// <summary>Structured validation result for a Builder definition.</summary>
public sealed record BuilderValidationResult(
    bool IsValid,
    IReadOnlyList<BuilderValidationIssue> Issues,
    BuilderValidationReport Report)
{
    public int ErrorCount => Issues.Count(i => i.Severity == ValidationSeverity.Error);

    public int WarningCount => Issues.Count(i => i.Severity == ValidationSeverity.Warning);

    public BuilderValidationStatus Status => Report.Status;

    public static BuilderValidationResult Valid { get; } = new(
        IsValid: true,
        Issues: Array.Empty<BuilderValidationIssue>(),
        Report: BuilderValidationReport.Empty);

    public static BuilderValidationResult FromIssues(
        IReadOnlyList<BuilderValidationIssue> issues,
        BuilderValidationReport? report = null)
    {
        ArgumentNullException.ThrowIfNull(issues);
        var hasErrors = issues.Any(i => i.Severity == ValidationSeverity.Error);
        var resolved = report ?? BuilderValidationReport.FromIssues(
            issues,
            statistics: new BuilderValidationStatistics(
                PageCount: 0,
                ActionCount: 0,
                SubPageCount: 0,
                WidgetCount: 0,
                OsbSlotCount: 0,
                ReachablePageCount: 0,
                UnreachablePageCount: 0,
                OrphanSubPageCount: 0,
                HybridPageCount: 0,
                OrphanFunctionIdCount: 0,
                UnreachableActionCount: 0,
                UnusedWidgetCount: 0,
                ErrorCount: 0,
                WarningCount: 0),
            ignoredElements: Array.Empty<string>(),
            recommendations: Array.Empty<string>(),
            unreachablePages: Array.Empty<string>(),
            orphanSubPages: Array.Empty<string>(),
            hybridPages: Array.Empty<string>(),
            orphanFunctionIds: Array.Empty<string>());

        return new BuilderValidationResult(!hasErrors, issues, resolved);
    }
}
