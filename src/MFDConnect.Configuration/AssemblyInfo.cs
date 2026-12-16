using MFDConnect.Shared;

namespace MFDConnect.Configuration;

/// <summary>
/// Configuration project shell.
/// 004.2 choice: in-memory aggregate + validation live in Core; Shared holds DTOs.
/// This project remains the future home for settings composition / load hooks.
/// Disk I/O stays in MFDConnect.Persistence (004.3).
/// </summary>
public static class AssemblyMarker
{
    // Keeps the Shared project reference materialised in the assembly metadata.
    internal static string ProductName => ProductInfo.Name;

    internal static string RoleNote =>
        "004.3: defaults/schema in Core; file store in Persistence; Configuration reserved for future settings composition.";
}
