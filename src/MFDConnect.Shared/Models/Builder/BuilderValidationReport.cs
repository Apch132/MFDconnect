using MFDConnect.Shared.Models.Configuration;

namespace MFDConnect.Shared.Models.Builder;

/// <summary>Overall outcome of advanced Builder validation (errors block Runtime; warnings do not).</summary>
public enum BuilderValidationStatus
{
    /// <summary>No errors and no warnings.</summary>
    Valid = 0,

    /// <summary>No blocking errors; warnings remain consultable via diagnostics.</summary>
    ValidWithWarnings = 1,

    /// <summary>One or more blocking errors — Runtime must refuse the definition.</summary>
    Invalid = 2,
}

/// <summary>Aggregate counters for a Builder validation pass.</summary>
public sealed record BuilderValidationStatistics(
    int PageCount,
    int ActionCount,
    int SubPageCount,
    int WidgetCount,
    int OsbSlotCount,
    int ReachablePageCount,
    int UnreachablePageCount,
    int OrphanSubPageCount,
    int HybridPageCount,
    int OrphanFunctionIdCount,
    int UnreachableActionCount,
    int UnusedWidgetCount,
    int ErrorCount,
    int WarningCount);

/// <summary>
/// Structured advanced validation report: blocking errors · warnings · stats · ignored · recommendations.
/// </summary>
public sealed record BuilderValidationReport(
    BuilderValidationStatus Status,
    IReadOnlyList<BuilderValidationIssue> Errors,
    IReadOnlyList<BuilderValidationIssue> Warnings,
    BuilderValidationStatistics Statistics,
    IReadOnlyList<string> IgnoredElements,
    IReadOnlyList<string> Recommendations,
    IReadOnlyList<string> UnreachablePages,
    IReadOnlyList<string> OrphanSubPages,
    IReadOnlyList<string> HybridPages,
    IReadOnlyList<string> OrphanFunctionIds)
{
    public static BuilderValidationReport Empty { get; } = new(
        Status: BuilderValidationStatus.Valid,
        Errors: Array.Empty<BuilderValidationIssue>(),
        Warnings: Array.Empty<BuilderValidationIssue>(),
        Statistics: new BuilderValidationStatistics(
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
        IgnoredElements: Array.Empty<string>(),
        Recommendations: Array.Empty<string>(),
        UnreachablePages: Array.Empty<string>(),
        OrphanSubPages: Array.Empty<string>(),
        HybridPages: Array.Empty<string>(),
        OrphanFunctionIds: Array.Empty<string>());

    public static BuilderValidationReport FromIssues(
        IReadOnlyList<BuilderValidationIssue> issues,
        BuilderValidationStatistics statistics,
        IReadOnlyList<string> ignoredElements,
        IReadOnlyList<string> recommendations,
        IReadOnlyList<string> unreachablePages,
        IReadOnlyList<string> orphanSubPages,
        IReadOnlyList<string> hybridPages,
        IReadOnlyList<string> orphanFunctionIds)
    {
        ArgumentNullException.ThrowIfNull(issues);
        var errors = issues.Where(i => i.Severity == ValidationSeverity.Error).ToArray();
        var warnings = issues.Where(i => i.Severity == ValidationSeverity.Warning).ToArray();
        var status = errors.Length > 0
            ? BuilderValidationStatus.Invalid
            : warnings.Length > 0
                ? BuilderValidationStatus.ValidWithWarnings
                : BuilderValidationStatus.Valid;

        var stats = statistics with
        {
            ErrorCount = errors.Length,
            WarningCount = warnings.Length,
        };

        return new BuilderValidationReport(
            Status: status,
            Errors: errors,
            Warnings: warnings,
            Statistics: stats,
            IgnoredElements: ignoredElements,
            Recommendations: recommendations,
            UnreachablePages: unreachablePages,
            OrphanSubPages: orphanSubPages,
            HybridPages: hybridPages,
            OrphanFunctionIds: orphanFunctionIds);
    }
}
