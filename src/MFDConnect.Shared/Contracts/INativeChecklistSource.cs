namespace MFDConnect.Shared.Contracts;

/// <summary>Optional simulator checklist bridge; observed state is authoritative.</summary>
public interface INativeChecklistSource
{
    string Status { get; }
    void Request(object requester);
    void Release(object requester);
    bool SetCurrentStepChecked(bool? value = null);
}
