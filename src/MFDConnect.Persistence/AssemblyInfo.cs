using MFDConnect.Shared;

namespace MFDConnect.Persistence;

/// <summary>
/// Persistence adapter assembly — launcher configuration file store (004.3).
/// </summary>
public static class AssemblyMarker
{
    internal static string ProductName => ProductInfo.Name;
}
