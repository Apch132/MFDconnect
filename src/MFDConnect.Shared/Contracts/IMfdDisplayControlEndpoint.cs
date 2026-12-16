using MFDConnect.Shared.Models.Mfd;

namespace MFDConnect.Shared.Contracts;

/// <summary>Optional per-instance runtime endpoint for global display functions.</summary>
public interface IMfdDisplayControlEndpoint
{
    MfdDisplayState DisplayState { get; }
    event EventHandler? DisplayStateChanged;
    /// <summary>False when the requested function has no applicable real implementation.</summary>
    bool TryInvokeDisplayControl(string functionId);
}
