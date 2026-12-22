using MFDConnect.Core.Navigation;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using MFDConnect.Shared.Contracts;
using MFDConnect.Shared.Models.Mfd;

namespace MFDConnect.UI.Navigation;

/// <summary>
/// MFD routing with HOME as sole module launcher (016.4 / 016.4A).
/// Depth is HOME → MODULE → HOME. BACK leaves ENGINE SYS for MAIN before returning HOME.
/// Does not own OSB hardware mapping — callers invoke Navigate / GoHome / GoBack.
/// One instance per MFD workspace (Transient).
/// </summary>
public sealed class MfdNavigationService : IMfdNavigationService, IMfdDisplayControlEndpoint, ICivilEndpoint
{
    private readonly IMfdPageFactory _pageFactory;
    private readonly Dictionary<(MfdPageKey, bool), FrameworkElement> _pageCache = new();
    private readonly MfdContextualActionEngine _contextualActions = new();
    private Frame? _frame;
    private readonly CivilModeState _mode = new();
    public bool Civil => _mode.Active;
    public event Action? ModeChanged;
    private readonly Stack<MfdPageKey> _parents = new();

    public void SelectPosition(MFDConnect.Shared.Models.Hardware.SwitchLogicalPosition position)
    {
        if (_mode.Select(position)) ModeChanged?.Invoke();
    }

    public MfdNavigationService(IMfdPageFactory pageFactory)
    {
        _pageFactory = pageFactory ?? throw new ArgumentNullException(nameof(pageFactory));
        _contextualActions.Bind(this);
    }

    public MfdPageKey CurrentPage { get; private set; } = MfdContextualNavigationRules.GlobalHomePage;

    public MfdPageFamily CurrentFamily { get; private set; } = MfdPageFamily.Action;

    public bool CanGoBack => CurrentPage != MfdContextualNavigationRules.GlobalHomePage;

    public IReadOnlyList<MfdPageDescriptor> Catalog => MfdPageCatalog.Phase1;

    public IMfdContextualActionEngine ContextualActions => _contextualActions;

    public MfdDisplayState DisplayState { get; private set; } = new();
    public event EventHandler? DisplayStateChanged;

    public bool TryInvokeDisplayControl(string functionId)
    {
        // Dedicated GAIN buttons target the active radar page, not the global display reducer.
        if (functionId is MfdNavigationFunctionIds.GainUp or MfdNavigationFunctionIds.GainDown)
            return CurrentPage == MfdPageKey.Radar && _contextualActions.TryInvoke(functionId);
        if (!MfdDisplayControls.TryApply(DisplayState, functionId, out var next)) return false;
        if (next != DisplayState)
        {
            DisplayState = next;
            DisplayStateChanged?.Invoke(this, EventArgs.Empty);
        }
        return true;
    }

    public event EventHandler? Navigated;

    public event EventHandler<string>? PageActionInvoked;

    public void AttachWorkspace(object workspaceHost)
    {
        ArgumentNullException.ThrowIfNull(workspaceHost);

        if (workspaceHost is not Frame frame)
        {
            throw new ArgumentException("Workspace host must be a WinUI Frame.", nameof(workspaceHost));
        }

        _frame = frame;
        Show(CurrentPage);
    }

    public bool Navigate(MfdPageKey page)
    {
        var descriptor = MfdPageCatalog.Find(page);
        if (descriptor is null || !descriptor.IsAvailable)
        {
            return false;
        }

        if (page == CurrentPage && _frame?.Content is not null)
        {
            return true;
        }

        if (Civil && page != MfdPageKey.Home)
        {
            if (!MfdOsbRoutes.CivilChoices(CurrentPage).Any(x => x.Target == page)) return false;
            if (_parents.Contains(page))
            {
                while (_parents.Pop() != page) { }
            }
            else _parents.Push(CurrentPage);
            Show(page);
            return true;
        }
        if (!Civil && (int)page > (int)MfdPageKey.Radar) return false;

        // 016.4A — only HOME may open another module.
        if (page != MfdContextualNavigationRules.GlobalHomePage
            && CurrentPage != MfdContextualNavigationRules.GlobalHomePage)
        {
            return false;
        }

        if (page == MfdContextualNavigationRules.GlobalHomePage)
        {
            GoHome();
            return true;
        }

        Show(page);
        return true;
    }

    public void GoHome()
    {
        _parents.Clear();
        Show(MfdContextualNavigationRules.GlobalHomePage);
    }

    public bool GoBack()
    {
        if (CurrentPage == MfdPageKey.Engine && _contextualActions.TryInvoke("engine.return-main")) return true;
        if (Civil && _parents.TryPop(out var previous)) { Show(previous); return true; }
        if (CurrentPage == MfdContextualNavigationRules.GlobalHomePage)
        {
            return false;
        }

        GoHome();
        return true;
    }

    public bool InvokePageAction(string actionId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(actionId);
        // 016.5 — active page callbacks first; unbound / other-page → no-op inside engine.
        _ = _contextualActions.TryInvoke(actionId);
        PageActionInvoked?.Invoke(this, actionId);
        return true;
    }

    private void Show(MfdPageKey page)
    {
        var descriptor = MfdPageCatalog.Find(page)
            ?? throw new InvalidOperationException($"Unknown MFD page '{page}'.");


        CurrentPage = page;
        CurrentFamily = descriptor.Family;

        if (_frame is not null)
        {
            var cacheKey = (page, Civil && page is not (MfdPageKey.Map or MfdPageKey.Radar or MfdPageKey.Engine or MfdPageKey.Checklist));
            if (!_pageCache.TryGetValue(cacheKey, out var element))
            {
                element = _pageFactory.Create(page, this);
                _pageCache[cacheKey] = element;
            }

            _frame.Content = element;
        }

        Navigated?.Invoke(this, EventArgs.Empty);
    }
}
