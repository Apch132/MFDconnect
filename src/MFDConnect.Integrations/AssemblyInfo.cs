using MFDConnect.Shared;

namespace MFDConnect.Integrations;

/// <summary>
/// Integrations adapter shell — MAP/providers deferred to later modules.
/// </summary>
public static class AssemblyMarker
{
    // Keeps the Shared project reference materialised in the assembly metadata.
    internal static string ProductName => ProductInfo.Name;
}
