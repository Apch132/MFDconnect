using MFDConnect.Shared.Contracts;

namespace MFDConnect.Core.Hardware;

/// <summary>
/// Thread-safe registry of per-window MFD navigation endpoints.
/// </summary>
public sealed class MfdNavigationEndpointRegistry : IMfdNavigationEndpointRegistry
{
    private readonly object _gate = new();
    private readonly Dictionary<string, IMfdNavigationService> _endpoints =
        new(StringComparer.OrdinalIgnoreCase);

    public IReadOnlyList<string> RegisteredInstanceIds
    {
        get
        {
            lock (_gate)
            {
                return _endpoints.Keys.ToList();
            }
        }
    }

    public void Register(string instanceId, IMfdNavigationService navigation)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(instanceId);
        ArgumentNullException.ThrowIfNull(navigation);

        lock (_gate)
        {
            _endpoints[instanceId.Trim()] = navigation;
        }
    }

    public void Unregister(string instanceId, IMfdNavigationService navigation)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(instanceId);
        ArgumentNullException.ThrowIfNull(navigation);

        lock (_gate)
        {
            if (_endpoints.TryGetValue(instanceId.Trim(), out var current)
                && ReferenceEquals(current, navigation))
            {
                _endpoints.Remove(instanceId.Trim());
            }
        }
    }

    public bool TryGet(string instanceId, out IMfdNavigationService navigation)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(instanceId);

        lock (_gate)
        {
            return _endpoints.TryGetValue(instanceId.Trim(), out navigation!);
        }
    }
}
