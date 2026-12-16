using MFDConnect.Shared.Contracts;
using MFDConnect.Shared.Models.Mfd;

namespace MFDConnect.UI.Navigation;

/// <summary>
/// Active-page contextual action registry (016.5). One instance per <see cref="MfdNavigationService"/>.
/// </summary>
public sealed class MfdContextualActionEngine : IMfdContextualActionEngine
{
    private readonly Dictionary<MfdPageKey, IMfdContextualActionProvider> _providers = new();
    private IMfdNavigationService? _navigation;
    private IMfdContextualActionProvider? _active;
    private IReadOnlyList<MfdContextualPageAction> _activeActions = Array.Empty<MfdContextualPageAction>();

    public string? OsbContextId => _active?.OsbContextId;

    public MfdPageKey? ActivePage => _active?.Page;

    public IReadOnlyList<MfdContextualPageAction> ActiveActions => _activeActions;

    public event EventHandler? ActiveActionsChanged;

    public void Bind(IMfdNavigationService navigation)
    {
        ArgumentNullException.ThrowIfNull(navigation);

        if (_navigation is not null)
        {
            _navigation.Navigated -= OnNavigated;
        }

        _navigation = navigation;
        _navigation.Navigated += OnNavigated;
        RefreshActive();
    }

    public void Register(IMfdContextualActionProvider provider)
    {
        ArgumentNullException.ThrowIfNull(provider);

        foreach (var action in provider.GetActions())
        {
            action.EnsureHardwareFree();
        }

        _providers[provider.Page] = provider;
        if (_navigation?.CurrentPage == provider.Page)
        {
            RefreshActive();
        }
    }

    public void Unregister(IMfdContextualActionProvider provider)
    {
        ArgumentNullException.ThrowIfNull(provider);

        if (_providers.TryGetValue(provider.Page, out var current)
            && ReferenceEquals(current, provider))
        {
            _providers.Remove(provider.Page);
        }

        if (ReferenceEquals(_active, provider))
        {
            RefreshActive();
        }
    }

    public bool TryInvoke(string actionId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(actionId);

        if (_active is null)
        {
            return false;
        }

        if (_navigation is not null && _active.Page != _navigation.CurrentPage)
        {
            return false;
        }

        return _active.TryInvoke(actionId);
    }

    public void RefreshActiveActions()
    {
        if (_active is null)
        {
            return;
        }

        _activeActions = _active.GetActions();
        ActiveActionsChanged?.Invoke(this, EventArgs.Empty);
    }

    private void OnNavigated(object? sender, EventArgs e) => RefreshActive();

    private void RefreshActive()
    {
        IMfdContextualActionProvider? next = null;
        if (_navigation is not null
            && _providers.TryGetValue(_navigation.CurrentPage, out var provider))
        {
            next = provider;
        }

        _active = next;
        _activeActions = next?.GetActions() ?? Array.Empty<MfdContextualPageAction>();
        ActiveActionsChanged?.Invoke(this, EventArgs.Empty);
    }
}
