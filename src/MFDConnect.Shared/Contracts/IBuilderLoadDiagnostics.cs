using MFDConnect.Shared.Models.Builder;

namespace MFDConnect.Shared.Contracts;

/// <summary>Exposes Builder load-pipeline diagnostics for the existing Diagnostics surface.</summary>
public interface IBuilderLoadDiagnostics
{
    BuilderLoadDiagnostics Current { get; }
}
