using MFDConnect.Shared;

namespace MFDConnect.SimConnect;

/// <summary>SimConnect adapter assembly marker — SDK wiring lives in this project only.</summary>
public static class AssemblyMarker
{
    internal static string ProductName => ProductInfo.Name;
}
