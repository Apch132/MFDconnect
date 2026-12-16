namespace MFDConnect.Shared.Models.Keymap;

/// <summary>
/// Page / sub-page context for a binding.
/// Global bindings apply regardless of the active Runtime page.
/// Contextual bindings apply only when the active page (and optional sub-page) match.
/// </summary>
public sealed record KeymapBindingContext(
    string? PageId = null,
    string? SubPageId = null)
{
    public static KeymapBindingContext Global { get; } = new();

    public bool IsGlobal =>
        string.IsNullOrWhiteSpace(PageId) && string.IsNullOrWhiteSpace(SubPageId);

    /// <summary>
    /// True when this context applies to the given Runtime page / sub-page.
    /// Global always matches; contextual requires page equality and optional sub-page equality.
    /// </summary>
    public bool Matches(string? activePageId, string? activeSubPageId)
    {
        if (IsGlobal)
        {
            return true;
        }

        if (!string.Equals(PageId, activePageId, StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        if (string.IsNullOrWhiteSpace(SubPageId))
        {
            return true;
        }

        return string.Equals(SubPageId, activeSubPageId, StringComparison.OrdinalIgnoreCase);
    }

    public string StableKey
    {
        get
        {
            if (IsGlobal)
            {
                return "global";
            }

            return string.IsNullOrWhiteSpace(SubPageId)
                ? $"page:{PageId}"
                : $"page:{PageId}/sub:{SubPageId}";
        }
    }
}
