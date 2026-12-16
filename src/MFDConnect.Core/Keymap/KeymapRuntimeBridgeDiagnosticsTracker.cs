using MFDConnect.Shared.Models.Keymap;

namespace MFDConnect.Core.Keymap;

/// <summary>Thread-safe mutable tracker for <see cref="KeymapRuntimeBridgeDiagnostics"/>.</summary>
public sealed class KeymapRuntimeBridgeDiagnosticsTracker
{
    private readonly object _gate = new();
    private KeymapRuntimeBridgeDiagnostics _current = KeymapRuntimeBridgeDiagnostics.Empty;

    public KeymapRuntimeBridgeDiagnostics Current
    {
        get
        {
            lock (_gate)
            {
                return _current;
            }
        }
    }

    public event EventHandler? Changed;

    public void SetArmed(bool armed)
    {
        lock (_gate)
        {
            _current = _current with { IsArmed = armed };
        }

        Changed?.Invoke(this, EventArgs.Empty);
    }

    public void SetActiveProfile(string? profileId)
    {
        lock (_gate)
        {
            _current = _current with { ActiveProfileId = profileId };
        }

        Changed?.Invoke(this, EventArgs.Empty);
    }

    public void SetHidConnected(bool connected, string? error = null)
    {
        lock (_gate)
        {
            _current = _current with
            {
                HidConnected = connected,
                LastHidError = error ?? (connected ? null : _current.LastHidError),
            };
        }

        Changed?.Invoke(this, EventArgs.Empty);
    }

    public void SetHidError(string error)
    {
        lock (_gate)
        {
            _current = _current with
            {
                HidConnected = false,
                LastHidError = error,
            };
        }

        Changed?.Invoke(this, EventArgs.Empty);
    }

    public void RecordInput(
        string physicalInputId,
        string inputKind,
        string? inputValue,
        DateTimeOffset timestampUtc)
    {
        lock (_gate)
        {
            _current = _current with
            {
                LastPhysicalInputId = physicalInputId,
                LastInputKind = inputKind,
                LastInputValue = inputValue,
                LastInputUtc = timestampUtc,
            };
        }

        Changed?.Invoke(this, EventArgs.Empty);
    }

    public void RecordDispatch(
        KeymapDispatchStatus status,
        string? functionId = null,
        string? error = null,
        bool incrementResolved = false,
        bool incrementUnresolved = false,
        bool incrementConflict = false,
        bool incrementDisabled = false,
        bool incrementFallback = false)
    {
        lock (_gate)
        {
            _current = _current with
            {
                LastDispatchStatus = status,
                LastResolvedFunctionId = functionId ?? _current.LastResolvedFunctionId,
                LastDispatchError = error,
                ResolvedCount = _current.ResolvedCount + (incrementResolved ? 1 : 0),
                UnresolvedCount = _current.UnresolvedCount + (incrementUnresolved ? 1 : 0),
                ConflictCount = _current.ConflictCount + (incrementConflict ? 1 : 0),
                DisabledBindingCount = _current.DisabledBindingCount + (incrementDisabled ? 1 : 0),
                FallbackCount = _current.FallbackCount + (incrementFallback ? 1 : 0),
            };
        }

        Changed?.Invoke(this, EventArgs.Empty);
    }

    public void ResetCounters()
    {
        lock (_gate)
        {
            _current = _current with
            {
                ResolvedCount = 0,
                UnresolvedCount = 0,
                ConflictCount = 0,
                DisabledBindingCount = 0,
                FallbackCount = 0,
                LastDispatchStatus = KeymapDispatchStatus.NotAttempted,
                LastDispatchError = null,
            };
        }

        Changed?.Invoke(this, EventArgs.Empty);
    }
}
