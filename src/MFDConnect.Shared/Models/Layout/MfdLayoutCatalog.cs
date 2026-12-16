using MFDConnect.Shared.Models.Mfd;

namespace MFDConnect.Shared.Models.Layout;

/// <summary>Catalogue entry for a function allowed on a page / sub-page.</summary>
public sealed record MfdLayoutFunctionCatalogEntry(
    string FunctionId,
    string DisplayName,
    string? SubPageId = null,
    bool IsEnabled = true);

/// <summary>Catalogue entry for a sub-page under a main page.</summary>
public sealed record MfdLayoutSubPageCatalogEntry(
    string SubPageId,
    string DisplayName,
    IReadOnlyList<MfdLayoutFunctionCatalogEntry> Functions,
    int Order = 0,
    bool IsEnabled = true)
{
    public IReadOnlyList<MfdLayoutFunctionCatalogEntry> EffectiveFunctions =>
        Functions ?? Array.Empty<MfdLayoutFunctionCatalogEntry>();
}

/// <summary>
/// Official page catalogue entry: page → sub-pages → allowed functions.
/// Functions must never be proposed outside their owning page.
/// </summary>
public sealed record MfdLayoutPageCatalogEntry(
    string PageId,
    string DisplayName,
    string ShortLabel,
    string PageFunctionId,
    MfdPageKey? RuntimePageKey,
    IReadOnlyList<MfdLayoutFunctionCatalogEntry> Functions,
    IReadOnlyList<MfdLayoutSubPageCatalogEntry>? SubPages = null,
    int Order = 0,
    bool IsEnabled = true,
    bool IsAssignableAsMainPage = true)
{
    public IReadOnlyList<MfdLayoutFunctionCatalogEntry> EffectiveFunctions =>
        Functions ?? Array.Empty<MfdLayoutFunctionCatalogEntry>();

    public IReadOnlyList<MfdLayoutSubPageCatalogEntry> EffectiveSubPages =>
        SubPages ?? Array.Empty<MfdLayoutSubPageCatalogEntry>();

    /// <summary>All functions on the page including sub-page functions.</summary>
    public IEnumerable<MfdLayoutFunctionCatalogEntry> AllFunctions()
    {
        foreach (var function in EffectiveFunctions)
        {
            yield return function;
        }

        foreach (var sub in EffectiveSubPages)
        {
            foreach (var function in sub.EffectiveFunctions)
            {
                yield return function;
            }
        }
    }
}

/// <summary>Immutable page / function catalogue snapshot.</summary>
public sealed record MfdLayoutPageCatalog(
    IReadOnlyList<MfdLayoutPageCatalogEntry> Pages,
    IReadOnlyList<string> NavigationFunctionIds)
{
    public IReadOnlyList<MfdLayoutPageCatalogEntry> EffectivePages =>
        Pages ?? Array.Empty<MfdLayoutPageCatalogEntry>();

    public IReadOnlyList<string> EffectiveNavigationFunctionIds =>
        NavigationFunctionIds ?? Array.Empty<string>();

    public bool TryGetPage(string pageId, out MfdLayoutPageCatalogEntry page)
    {
        foreach (var candidate in EffectivePages)
        {
            if (string.Equals(candidate.PageId, pageId, StringComparison.OrdinalIgnoreCase))
            {
                page = candidate;
                return true;
            }
        }

        page = null!;
        return false;
    }

    public bool TryGetPageByFunctionId(string pageFunctionId, out MfdLayoutPageCatalogEntry page)
    {
        foreach (var candidate in EffectivePages)
        {
            if (string.Equals(candidate.PageFunctionId, pageFunctionId, StringComparison.OrdinalIgnoreCase))
            {
                page = candidate;
                return true;
            }
        }

        page = null!;
        return false;
    }

    public bool IsNavigationFunction(string functionId) =>
        EffectiveNavigationFunctionIds.Any(id =>
            string.Equals(id, functionId, StringComparison.OrdinalIgnoreCase));

    public bool IsPageFunctionAllowed(string pageId, string functionId, string? subPageId = null)
    {
        if (!TryGetPage(pageId, out var page))
        {
            return false;
        }

        foreach (var function in page.EffectiveFunctions)
        {
            if (string.Equals(function.FunctionId, functionId, StringComparison.OrdinalIgnoreCase)
                && (string.IsNullOrWhiteSpace(subPageId)
                    || string.Equals(function.SubPageId, subPageId, StringComparison.OrdinalIgnoreCase)))
            {
                return function.IsEnabled;
            }
        }

        foreach (var sub in page.EffectiveSubPages)
        {
            if (!string.IsNullOrWhiteSpace(subPageId)
                && !string.Equals(sub.SubPageId, subPageId, StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            foreach (var function in sub.EffectiveFunctions)
            {
                if (string.Equals(function.FunctionId, functionId, StringComparison.OrdinalIgnoreCase))
                {
                    return function.IsEnabled && sub.IsEnabled;
                }
            }
        }

        return false;
    }

    public bool TryGetPageOwningFunction(string functionId, out MfdLayoutPageCatalogEntry page)
    {
        foreach (var candidate in EffectivePages)
        {
            foreach (var function in candidate.AllFunctions())
            {
                if (string.Equals(function.FunctionId, functionId, StringComparison.OrdinalIgnoreCase))
                {
                    page = candidate;
                    return true;
                }
            }
        }

        page = null!;
        return false;
    }
}
