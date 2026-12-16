namespace MFDConnect.SimConnect.Acquisition;

internal sealed class RequestRegistry<T> where T : class
{
    private readonly Dictionary<uint,T> _routes = [];
    private readonly Dictionary<uint,(uint Request, string Operation)> _sends = [];
    private readonly Queue<uint> _history = new();
    private uint _request = 20000, _definition = 10000;
    internal (uint Request, uint Definition) Reserve(T route)
    {
        checked { _request++; _definition++; }
        _routes.Add(_request, route);
        return (_request, _definition);
    }
    internal void Record(uint send, uint request, string operation)
    {
        if (!_sends.TryAdd(send, (request, operation))) throw new InvalidDataException("Duplicate live SendID");
        _history.Enqueue(send);
        if (_history.Count > 4096) _sends.Remove(_history.Dequeue());
    }
    internal T? Resolve(uint request) => _routes.GetValueOrDefault(request);
    internal uint? RequestOf(uint send) => _sends.TryGetValue(send, out var entry) ? entry.Request : null;
    internal bool IsRetired(uint id) => id > 20000 && id <= _request && !_routes.ContainsKey(id);
    internal T? ResolveError(uint send, out string? operation)
    {
        operation = null;
        if (!_sends.TryGetValue(send, out var entry)) return null;
        operation = entry.Operation;
        return Resolve(entry.Request);
    }
    internal void Retire(uint request) => _routes.Remove(request);
    internal void Reset()
    {
        _routes.Clear();
        // Keep bounded SendID history for diagnostics only. Retired IDs cannot route data.
        // Keep IDs increasing across aircraft changes on the same connection.
    }
}
