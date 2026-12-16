using MFDConnect.Shared.Contracts;
using MFDConnect.Shared.Models.Builder;

namespace MFDConnect.Core.Builder;

/// <summary>
/// Declarative Builder navigation resolver. Catalogue-only · no UI · no HID.
/// Maintains a bounded BACK history.
/// </summary>
public sealed class BuilderNavigationService : IBuilderNavigationService
{
    public const int DefaultHistoryCapacity = 32;

    private readonly IBuilderRuntimeCatalog _catalog;
    private readonly object _gate = new();
    private readonly int _historyCapacity;
    private readonly List<BuilderNavigationLocation> _history = [];
    private BuilderNavigationLocation _current;

    public BuilderNavigationService(
        IBuilderRuntimeCatalog catalog,
        int historyCapacity = DefaultHistoryCapacity)
    {
        _catalog = catalog ?? throw new ArgumentNullException(nameof(catalog));
        if (historyCapacity < 1)
        {
            throw new ArgumentOutOfRangeException(nameof(historyCapacity));
        }

        _historyCapacity = historyCapacity;
        _current = BuilderNavigationLocation.Root(_catalog.RootPageId);
    }

    public BuilderNavigationLocation Current
    {
        get
        {
            lock (_gate)
            {
                return _current;
            }
        }
    }

    public int HistoryDepth
    {
        get
        {
            lock (_gate)
            {
                return _history.Count;
            }
        }
    }

    public int HistoryCapacity => _historyCapacity;

    public event EventHandler? LocationChanged;

    public BuilderNavigationResult ResolveOsbAction(
        string actionId,
        BuilderNavigationLocation? from = null) =>
        ResolveAction(actionId, from);

    public BuilderNavigationResult ResolveAction(
        string actionId,
        BuilderNavigationLocation? from = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(actionId);
        var location = from ?? Current;

        if (!_catalog.TryGetAction(actionId, out var action))
        {
            return BuilderNavigationResult.Invalid($"Unknown action '{actionId}'.", actionId);
        }

        return ResolveKnownAction(action, location);
    }

    public bool TryResolveFunction(
        string functionId,
        out BuilderNavigationResult result,
        BuilderNavigationLocation? from = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(functionId);
        var location = from ?? Current;

        if (!_catalog.TryGetActionByFunctionId(functionId, out var action))
        {
            result = BuilderNavigationResult.Invalid($"Unknown function '{functionId}'.");
            return false;
        }

        result = ResolveKnownAction(action, location);
        return result.Kind is not BuilderNavigationResultKind.Invalid;
    }

    public BuilderNavigationLocation Apply(BuilderNavigationResult result)
    {
        ArgumentNullException.ThrowIfNull(result);

        BuilderNavigationLocation next;
        var changed = false;
        lock (_gate)
        {
            var before = _current;
            next = ApplyCore(result);
            changed = !before.EqualsLocation(next);
        }

        if (changed)
        {
            LocationChanged?.Invoke(this, EventArgs.Empty);
        }

        return next;
    }

    private BuilderNavigationLocation ApplyCore(BuilderNavigationResult result)
    {
        switch (result.Kind)
        {
            case BuilderNavigationResultKind.Stay:
            case BuilderNavigationResultKind.Unavailable:
            case BuilderNavigationResultKind.Invalid:
                return _current;

            case BuilderNavigationResultKind.Back:
                if (_history.Count > 0)
                {
                    var index = _history.Count - 1;
                    _current = _history[index];
                    _history.RemoveAt(index);
                }
                else
                {
                    _current = BuilderNavigationLocation.Root(_catalog.RootPageId);
                }

                return _current;

            case BuilderNavigationResultKind.Home:
            {
                var home = BuilderNavigationLocation.Root(result.PageId ?? _catalog.RootPageId);
                PushHistoryIfChanged(home);
                _current = home;
                return _current;
            }

            case BuilderNavigationResultKind.NavigateToPage:
            {
                if (string.IsNullOrWhiteSpace(result.PageId))
                {
                    return _current;
                }

                var next = new BuilderNavigationLocation(result.PageId, SubPageId: null);
                PushHistoryIfChanged(next);
                _current = next;
                return _current;
            }

            case BuilderNavigationResultKind.NavigateToSubPage:
            {
                if (string.IsNullOrWhiteSpace(result.PageId) || string.IsNullOrWhiteSpace(result.SubPageId))
                {
                    return _current;
                }

                var next = new BuilderNavigationLocation(result.PageId, result.SubPageId);
                PushHistoryIfChanged(next);
                _current = next;
                return _current;
            }

            default:
                return _current;
        }
    }

    public void SynchronizeLocation(BuilderNavigationLocation location)
    {
        ArgumentNullException.ThrowIfNull(location);
        var changed = false;
        lock (_gate)
        {
            if (!_current.EqualsLocation(location))
            {
                _current = location;
                changed = true;
            }
        }

        if (changed)
        {
            LocationChanged?.Invoke(this, EventArgs.Empty);
        }
    }

    public void ResetToRoot()
    {
        var changed = false;
        lock (_gate)
        {
            var root = BuilderNavigationLocation.Root(_catalog.RootPageId);
            changed = _history.Count > 0 || !_current.EqualsLocation(root);
            _history.Clear();
            _current = root;
        }

        if (changed)
        {
            LocationChanged?.Invoke(this, EventArgs.Empty);
        }
    }

    private BuilderNavigationResult ResolveKnownAction(
        BuilderRuntimeActionView action,
        BuilderNavigationLocation location)
    {
        if (!action.IsEnabled)
        {
            return BuilderNavigationResult.Unavailable(
                $"Action '{action.ActionId}' is disabled.",
                action.ActionId);
        }

        if (!_catalog.TryGetPage(location.PageId, out var currentPage) || !currentPage.IsEnabled)
        {
            return BuilderNavigationResult.Unavailable(
                $"Current page '{location.PageId}' is unavailable.",
                action.ActionId);
        }

        if (!string.IsNullOrWhiteSpace(location.SubPageId))
        {
            var sub = currentPage.SubPages.FirstOrDefault(s =>
                string.Equals(s.SubPageId, location.SubPageId, StringComparison.Ordinal));
            if (sub is null || !sub.IsEnabled)
            {
                return BuilderNavigationResult.Unavailable(
                    $"Current sub-page '{location.SubPageId}' is unavailable.",
                    action.ActionId);
            }
        }

        return action.Kind switch
        {
            BuilderActionKind.Direct or BuilderActionKind.Option =>
                BuilderNavigationResult.Stay(action.ActionId, action.FunctionId, action.PageActionId),

            BuilderActionKind.GoHome =>
                BuilderNavigationResult.Home(_catalog.RootPageId, action.ActionId, action.FunctionId),

            BuilderActionKind.GoBack =>
                BuilderNavigationResult.Back(action.ActionId, action.FunctionId),

            BuilderActionKind.GoParent => ResolveParent(action, location, currentPage),

            BuilderActionKind.NavigatePage => ResolveNavigatePage(action),

            BuilderActionKind.OpenSubPage => ResolveOpenSubPage(action),

            BuilderActionKind.Next => ResolveSibling(action, location, currentPage, forward: true),

            BuilderActionKind.Previous => ResolveSibling(action, location, currentPage, forward: false),

            _ => BuilderNavigationResult.Invalid(
                $"Unsupported action kind '{action.Kind}'.",
                action.ActionId),
        };
    }

    private BuilderNavigationResult ResolveNavigatePage(BuilderRuntimeActionView action)
    {
        if (string.IsNullOrWhiteSpace(action.TargetPageId))
        {
            return BuilderNavigationResult.Invalid(
                "NavigatePage action requires TargetPageId.",
                action.ActionId);
        }

        if (!_catalog.TryGetPage(action.TargetPageId, out var page))
        {
            return BuilderNavigationResult.Invalid(
                $"Unknown target page '{action.TargetPageId}'.",
                action.ActionId);
        }

        if (!page.IsEnabled)
        {
            return BuilderNavigationResult.Unavailable(
                $"Target page '{page.PageId}' is unavailable.",
                action.ActionId);
        }

        return BuilderNavigationResult.NavigateToPage(page.PageId, action.ActionId, action.FunctionId);
    }

    private BuilderNavigationResult ResolveOpenSubPage(BuilderRuntimeActionView action)
    {
        if (string.IsNullOrWhiteSpace(action.TargetPageId) || string.IsNullOrWhiteSpace(action.TargetSubPageId))
        {
            return BuilderNavigationResult.Invalid(
                "OpenSubPage action requires TargetPageId and TargetSubPageId.",
                action.ActionId);
        }

        if (!_catalog.TryGetPage(action.TargetPageId, out var page) || !page.IsEnabled)
        {
            return BuilderNavigationResult.Unavailable(
                $"Target page '{action.TargetPageId}' is unavailable.",
                action.ActionId);
        }

        var sub = page.SubPages.FirstOrDefault(s =>
            string.Equals(s.SubPageId, action.TargetSubPageId, StringComparison.Ordinal));
        if (sub is null)
        {
            return BuilderNavigationResult.Invalid(
                $"Unknown target sub-page '{action.TargetSubPageId}'.",
                action.ActionId);
        }

        if (!sub.IsEnabled)
        {
            return BuilderNavigationResult.Unavailable(
                $"Target sub-page '{sub.SubPageId}' is unavailable.",
                action.ActionId);
        }

        return BuilderNavigationResult.NavigateToSubPage(
            page.PageId,
            sub.SubPageId,
            action.ActionId,
            action.FunctionId);
    }

    private static BuilderNavigationResult ResolveParent(
        BuilderRuntimeActionView action,
        BuilderNavigationLocation location,
        BuilderRuntimePageView currentPage)
    {
        if (string.IsNullOrWhiteSpace(location.SubPageId))
        {
            return BuilderNavigationResult.Stay(action.ActionId, action.FunctionId);
        }

        var sub = currentPage.SubPages.FirstOrDefault(s =>
            string.Equals(s.SubPageId, location.SubPageId, StringComparison.Ordinal));
        if (sub is null)
        {
            return BuilderNavigationResult.Invalid(
                $"Current sub-page '{location.SubPageId}' is unknown.",
                action.ActionId);
        }

        return BuilderNavigationResult.NavigateToPage(
            sub.ParentPageId,
            action.ActionId,
            action.FunctionId);
    }

    private BuilderNavigationResult ResolveSibling(
        BuilderRuntimeActionView action,
        BuilderNavigationLocation location,
        BuilderRuntimePageView currentPage,
        bool forward)
    {
        if (!string.IsNullOrWhiteSpace(location.SubPageId))
        {
            var ordered = currentPage.SubPages
                .Where(s => s.IsEnabled)
                .OrderBy(s => s.Order)
                .ThenBy(s => s.SubPageId, StringComparer.Ordinal)
                .ToArray();

            var index = Array.FindIndex(
                ordered,
                s => string.Equals(s.SubPageId, location.SubPageId, StringComparison.Ordinal));
            if (index < 0)
            {
                return BuilderNavigationResult.Invalid(
                    $"Current sub-page '{location.SubPageId}' is unknown.",
                    action.ActionId);
            }

            var nextIndex = forward ? index + 1 : index - 1;
            if (nextIndex < 0 || nextIndex >= ordered.Length)
            {
                return BuilderNavigationResult.Unavailable(
                    forward ? "No next sub-page." : "No previous sub-page.",
                    action.ActionId);
            }

            return BuilderNavigationResult.NavigateToSubPage(
                currentPage.PageId,
                ordered[nextIndex].SubPageId,
                action.ActionId,
                action.FunctionId);
        }

        var pages = _catalog.Pages
            .Where(p => p.IsEnabled)
            .OrderBy(p => p.Order)
            .ThenBy(p => p.PageId, StringComparer.Ordinal)
            .ToArray();

        var pageIndex = Array.FindIndex(
            pages,
            p => string.Equals(p.PageId, location.PageId, StringComparison.Ordinal));
        if (pageIndex < 0)
        {
            return BuilderNavigationResult.Invalid(
                $"Current page '{location.PageId}' is unknown.",
                action.ActionId);
        }

        var siblingIndex = forward ? pageIndex + 1 : pageIndex - 1;
        if (siblingIndex < 0 || siblingIndex >= pages.Length)
        {
            return BuilderNavigationResult.Unavailable(
                forward ? "No next page." : "No previous page.",
                action.ActionId);
        }

        return BuilderNavigationResult.NavigateToPage(
            pages[siblingIndex].PageId,
            action.ActionId,
            action.FunctionId);
    }

    private void PushHistoryIfChanged(BuilderNavigationLocation next)
    {
        if (_current.EqualsLocation(next))
        {
            return;
        }

        _history.Add(_current);
        while (_history.Count > _historyCapacity)
        {
            _history.RemoveAt(0);
        }
    }
}
